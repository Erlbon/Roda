// Roda addition (26 Dec 2026, cards 4342B-4349B). Licensed under the Apache License 2.0. What the deck does: its own
// player (Fruor) or, when that is not playing, whatever else plays in the Media room. One deck for the whole Roda, so it
// plays on when it is folded away or drawn again. Everything here runs on the UI thread.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Threading.Tasks;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common;

namespace Roda.FeatureDesktops.Deck
{
    public sealed class DeckController : IDisposable
    {
        public const string VlcPart = "vlc";
        private static readonly HttpClient Web = new HttpClient { Timeout = TimeSpan.FromSeconds(60), MaxResponseContentBufferSize = 150_000_000 };

        private readonly Dispatcher _ui;
        private readonly FruorClient _player = new FruorClient();
        private IReadOnlyList<DeckItem> _list = Array.Empty<DeckItem>();   // what the player was last given
        private DialBand _listBand;
        private List<DeckItem> _rawChannels = new List<DeckItem>();
        private List<DeckItem> _channels = new List<DeckItem>();
        private string _channelsRead;
        private List<XtreamCategory> _xtreamLiveCategories = new List<XtreamCategory>();
        private List<XtreamCategory> _xtreamMovieCategories = new List<XtreamCategory>();
        private bool _xtreamCategoriesLoaded;
        private List<DeckItem> _radioDirectory = new List<DeckItem>();
        private string _radioRead;
        private List<DeckItem> _radioCombined;
        private long _lastResumeSavedTick;
        private int _epgTicket;
        private MediaServerAccount _activeMediaServer;
        private string _activeServerItemId;
        private string _aiCaptionBadge;
        private string _lastAiCaptionMode = "no";
        private bool _generatingSrt;

        internal static HttpClient SharedWeb => Web;

        private static string Folder => Path.Combine(Roda.Places.RodaFolder.Root, "Deck");
        private static string MemoryFile => Path.Combine(Folder, "deck.json");

        public DeckController(Dispatcher ui)
        {
            _ui = ui;
            try { Memory = DeckMemory.Load(MemoryFile); }
            catch (Exception ex)
            {
                ShellLogger.Warning("Deck: what it remembered could not be read, so it starts empty: " + ex.Message);
                Memory = new DeckMemory();
            }
            if (!Memory.StationsSeeded && Memory.Stations.Count == 0)
            {
                Memory.Stations.AddRange(DeckRules.StarterStations);
                Memory.StationsSeeded = true;
            }
            string region = RegionInfo.CurrentRegion.TwoLetterISORegionName;
            if (Memory.RadioDirectory == null)
                Memory.RadioDirectory = DeckRules.DefaultRadioDirectory(region);
            if (string.IsNullOrWhiteSpace(Memory.Channels))
                Memory.Channels = DeckRules.DefaultTvDirectory(region);
            if (string.IsNullOrWhiteSpace(Memory.LastChannelDirectory))
                Memory.LastChannelDirectory = string.Equals(Memory.Channels, DeckRules.FavouritesSource, StringComparison.OrdinalIgnoreCase)
                    ? DeckRules.DefaultTvDirectory(region) : Memory.Channels;
            RebuildRadio();
            _player.State += state => _ui.BeginInvoke(new Action(() => OnState(state)));
            _player.Error += text => _ui.BeginInvoke(new Action(() => { Problem = text; Changed?.Invoke(); }));
            _player.FavToggleRequested += () => _ui.BeginInvoke(new Action(ToggleCurrentTvFavourite));
            _player.FavModeRequested += () => _ui.BeginInvoke(new Action(() => _ = ToggleFavouriteChannelMode()));
            _player.TvPrefsChanged += (glass, fill, glow, scan) => _ui.BeginInvoke(new Action(() => SaveTvPrefs(glass, fill, glow, scan)));
            _player.AiCaptionsRequested += mode => _ui.BeginInvoke(new Action(() => OnAiCaptionsRequested(mode)));
            _player.GenerateSrtRequested += mode => _ui.BeginInvoke(new Action(() => _ = OnGenerateSrtRequestedAsync(mode)));
            FeatureDesktopHost.SubscribeEmbeddedCaptions?.Invoke(text => _ui.BeginInvoke(new Action(() =>
            {
                if (_aiCaptionBadge != null) _player.LiveCaption(text, _aiCaptionBadge);
            })));
        }

        public bool LoadingChannels { get; private set; }
        public bool LoadingRadio { get; private set; }
        public int SleepMinutes { get; private set; }
        public bool HasXtream => Memory.Xtream is { HasCredentials: true };
        public IReadOnlyList<XtreamCategory> XtreamLiveCategories => _xtreamLiveCategories;
        public IReadOnlyList<XtreamCategory> XtreamMovieCategories => _xtreamMovieCategories;
        public IReadOnlyList<XtreamCategory> VisibleXtreamLiveCategories =>
            FilterCategories(_xtreamLiveCategories, XtreamClient.FilterScopeLive);
        public IReadOnlyList<XtreamCategory> VisibleXtreamMovieCategories =>
            FilterCategories(_xtreamMovieCategories, XtreamClient.FilterScopeMovies);
        public IReadOnlyList<DeckItem> RadioDirectoryStations => _radioDirectory;
        public DialBand? ActiveBand => State.Active ? _listBand : (Other != null ? DialBand.Tape : (DialBand?)null);
        public bool ActiveBandPlaying => State.Playing || (!State.Active && Other?.Playing == true);

        private void RebuildRadio() => _radioCombined = DeckRules.CombineStations(Memory.Stations, _radioDirectory);

        public DeckMemory Memory { get; }
        public FruorState State { get; private set; } = FruorState.Idle;

        /// <summary>The other player shown while the deck's own is not under way, if any.</summary>
        public MediaSession Other => Listen?.Invoke();

        public Func<MediaSession> Listen { get; set; }

        /// <summary>The last thing that went wrong, shown on the glass until something else is pressed.</summary>
        public string Problem { get; private set; }

        /// <summary>Something on the face is different now.</summary>
        public event Action Changed;

        /// <summary>The deck's own player started to play (2155A: the others on the screen are paused).</summary>
        public event Action Started;

        /// <summary>A film's picture came up: its window takes the room's large place.</summary>
        public event Action<int> PictureShown;

        /// <summary>A command for another player: its app id, what, and for winding, where.</summary>
        public Action<string, MediaCommand, double> Tell { get; set; }

        public DialBand Band => Memory.Band;

        /// <summary>The names on the dial for this band.</summary>
        public IReadOnlyList<DeckItem> Names => Band == DialBand.Radio ? _radioCombined : Band == DialBand.Tv ? _channels : _list;

        public int Tuned => Band == DialBand.Radio ? Memory.Station : Band == DialBand.Tv ? Memory.Channel : State.Index;

        /// <summary>The name of what the deck's own player has on.</summary>
        public string Playing =>
            !State.Active ? null
            : _listBand == DialBand.Tape ? Join(State.Artist, State.Title ?? Item(State.Index)?.Name)
            : Join(Item(State.Index)?.Name, State.Title != Item(State.Index)?.Source ? State.Title : null);

        private DeckItem Item(int index) => index >= 0 && index < _list.Count ? _list[index] : null;

        private static string Join(string first, string second) =>
            string.IsNullOrEmpty(first) ? second : string.IsNullOrEmpty(second) || second == first ? first : first + " - " + second;

        private static string VlcFolder
        {
            get
            {
                string dll = FeatureDesktopHost.PartProgram?.Invoke(VlcPart, "libvlc.dll");
                return dll != null && File.Exists(dll) ? Path.GetDirectoryName(dll) : null;
            }
        }

        /// <summary>False until VLC's part is added: the deck then only steers other players, and offers the part.</summary>
        public bool HasEngine => VlcFolder != null;

        private static string YtDlpExe
        {
            get
            {
                string exe = FeatureDesktopHost.PartProgram?.Invoke(MediaServerClient.YtDlpPartId, "yt-dlp.exe");
                return exe != null && File.Exists(exe) ? exe : null;
            }
        }

        private bool Ready()
        {
            Problem = null;
            string vlc = VlcFolder;
            if (vlc == null)
            {
                FeatureDesktopHost.GetPart?.Invoke(VlcPart);
                return false;
            }
            try
            {
                bool wasRunning = _player.ProcessId != 0;
                _player.Start(vlc, FeatureDesktopHost.GeneralUserSoundFont, Memory.LoudnessNorm, YtDlpExe);
                if (!wasRunning)
                    PushTvPrefs();
                if (!string.IsNullOrWhiteSpace(Memory.EqPreset) && !string.Equals(Memory.EqPreset, "flat", StringComparison.OrdinalIgnoreCase))
                    _player.Tone(Memory.Bass, Memory.Treble, Memory.EqPreset);
                else if (Memory.Bass != 0 || Memory.Treble != 0)
                    _player.Tone(Memory.Bass, Memory.Treble);
                return true;
            }
            catch (System.ComponentModel.Win32Exception ex)
            {
                Problem = $"The deck's player could not start: {ex.Message}";
                ShellLogger.Warning("Deck: " + Problem);
                Changed?.Invoke();
                return false;
            }
        }

        private void Play(IReadOnlyList<DeckItem> items, int index, DialBand band)
        {
            if (items.Count == 0 || !Ready()) return;
            if (DeckRules.IsMidi(items[index].Source) && string.IsNullOrEmpty(FeatureDesktopHost.GeneralUserSoundFont))
                FeatureDesktopHost.GetPart?.Invoke(FeatureDesktopHost.GeneralUserPartId);
            FlushResume();
            _list = items;
            _listBand = band;
            double? startAt = DeckRules.GetResumeSeconds(Memory, items[index].Source);
            _player.Open(items, index, startAt);
            if (band == DialBand.Tv) TriggerEpg(items[index]);
            SyncTvFavState(index);
            Changed?.Invoke();
        }

        public void PlayCustomItem(string name, string url)
        {
            _activeMediaServer = null;
            _activeServerItemId = null;
            var items = new List<DeckItem> { new DeckItem(name, url) };
            SetBandQuietly(DialBand.Tape);
            Play(items, 0, DialBand.Tape);
        }

        public void PlayServerItems(IReadOnlyList<DeckItem> items, int index, double? resumeSeconds, MediaServerAccount server, string itemId, bool isVideo)
        {
            if (items == null || items.Count == 0 || !Ready()) return;
            FlushResume();
            _activeMediaServer = server;
            _activeServerItemId = itemId;
            DialBand targetBand = isVideo ? DialBand.Tv : DialBand.Tape;
            SetBandQuietly(targetBand);
            _list = items;
            _listBand = targetBand;
            double? startAt = resumeSeconds ?? DeckRules.GetResumeSeconds(Memory, items[index].Source);
            _player.Open(items, index, startAt);
            Changed?.Invoke();
        }

        public async Task PlayWebChannelAsync(string url)
        {
            if (string.IsNullOrWhiteSpace(url)) return;
            string exe = YtDlpExe;
            if (exe == null)
            {
                FeatureDesktopHost.GetPart?.Invoke(MediaServerClient.YtDlpPartId);
                return;
            }
            LoadingChannels = true;
            Changed?.Invoke();
            try
            {
                List<DeckItem> items = await MediaServerClient.ExpandWebChannelAsync(exe, url);
                if (items.Count == 0) return;
                _activeMediaServer = null;
                _activeServerItemId = null;
                _rawChannels = items;
                _channels = items;
                SetBandQuietly(DialBand.Tv);
                Play(items, 0, DialBand.Tv);
            }
            finally
            {
                LoadingChannels = false;
                Changed?.Invoke();
            }
        }

        private void OnState(FruorState state)
        {
            FruorState was = State;
            if (was.Active && was.Seekable && was.Length >= 90 && (!state.Active || state.Index != was.Index))
            {
                DeckItem prevItem = Item(was.Index);
                if (prevItem != null && DeckRules.RecordResume(Memory, prevItem.Source, was.Position, was.Length, true))
                    Save();
            }

            State = state;
            if (_listBand == DialBand.Tv && state.Active && state.Index >= 0 && state.Index < _channels.Count && state.Index != Memory.Channel)
                Memory.Channel = state.Index;
            if (_listBand == DialBand.Tv && (state.Index != was.Index || state.Video != was.Video))
            {
                SyncTvFavState(state.Index);
                if (state.Active && state.Index != was.Index && Item(state.Index) is DeckItem tuned)
                    TriggerEpg(tuned);
            }
            if (state.Active && state.Seekable && state.Length >= 90)
            {
                long now = Environment.TickCount64;
                if (now - _lastResumeSavedTick >= 12_000)
                {
                    _lastResumeSavedTick = now;
                    DeckItem curItem = Item(state.Index);
                    if (curItem != null && DeckRules.RecordResume(Memory, curItem.Source, state.Position, state.Length, true))
                        Save();
                }
            }
            if (state.Playing && !was.Playing) Started?.Invoke();
            if (state.Video && !was.Video) PictureShown?.Invoke(_player.ProcessId);
            if (!state.Active && _aiCaptionBadge != null) StopAiCaptions(showOsd: false);
            Changed?.Invoke();
        }

        private void FlushResume()
        {
            if (State.Active && State.Seekable && State.Length >= 90 && Item(State.Index) is DeckItem cur)
            {
                if (DeckRules.RecordResume(Memory, cur.Source, State.Position, State.Length, true))
                    Save();
            }
            if (_activeMediaServer != null && !string.IsNullOrEmpty(_activeServerItemId) && State.Position >= 15)
            {
                bool finished = State.Length > 0 && (State.Position >= State.Length - 20 || State.Position / State.Length >= 0.92);
                _ = MediaServerClient.ReportProgressAsync(Web, _activeMediaServer, _activeServerItemId, State.Position, State.Length, finished);
            }
        }

        private void TriggerEpg(DeckItem item)
        {
            if (!HasXtream || item == null) return;
            string streamId = item.StreamId ?? XtreamClient.TryExtractLiveStreamId(item.Source);
            if (string.IsNullOrEmpty(streamId)) return;
            int ticket = System.Threading.Interlocked.Increment(ref _epgTicket);
            XtreamAccount acct = Memory.Xtream;
            _ = Task.Run(async () =>
            {
                List<EpgItem> items = await XtreamClient.LoadShortEpgAsync(Web, acct, streamId).ConfigureAwait(false);
                if (ticket != System.Threading.Volatile.Read(ref _epgTicket)) return;
                if (items.Count > 0) _player.Epg(items);
            });
        }

        private IReadOnlyList<XtreamCategory> FilterCategories(List<XtreamCategory> cats, string scope)
        {
            if (Memory.CategoryFilters == null || !Memory.CategoryFilters.TryGetValue(scope, out CategoryFilter filter))
                return cats;
            return cats.Where(c => filter.Allows(c.Name)).ToList();
        }

        public string ActiveChannelFilterScope(bool moviesTab)
        {
            if (moviesTab) return HasXtream && _xtreamMovieCategories.Count > 0 ? XtreamClient.FilterScopeMovies : null;
            if (XtreamClient.TryParseSource(Memory.Channels, out bool isVod, out _))
                return isVod ? (HasXtream && _xtreamMovieCategories.Count > 0 ? XtreamClient.FilterScopeMovies : null)
                             : (HasXtream && _xtreamLiveCategories.Count > 0 ? XtreamClient.FilterScopeLive : null);
            if (!ViewingFavouriteChannels && !string.IsNullOrWhiteSpace(Memory.Channels) && _rawChannels.Any(c => !string.IsNullOrWhiteSpace(c.Group)))
                return Memory.Channels;
            return null;
        }

        public List<(string Name, int Count)> BuildFilterCategories(string scope)
        {
            if (string.Equals(scope, XtreamClient.FilterScopeLive, StringComparison.OrdinalIgnoreCase))
            {
                var counts = _rawChannels.Where(c => !string.IsNullOrWhiteSpace(c.Group))
                    .GroupBy(c => c.Group, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
                return _xtreamLiveCategories.Select(c => (c.Name, counts.TryGetValue(c.Name, out int n) ? n : 0)).ToList();
            }
            if (string.Equals(scope, XtreamClient.FilterScopeMovies, StringComparison.OrdinalIgnoreCase))
            {
                var counts = _rawChannels.Where(c => !string.IsNullOrWhiteSpace(c.Group))
                    .GroupBy(c => c.Group, StringComparer.OrdinalIgnoreCase)
                    .ToDictionary(g => g.Key, g => g.Count(), StringComparer.OrdinalIgnoreCase);
                return _xtreamMovieCategories.Select(c => (c.Name, counts.TryGetValue(c.Name, out int n) ? n : 0)).ToList();
            }
            return _rawChannels
                .GroupBy(c => string.IsNullOrWhiteSpace(c.Group) ? "Ungrouped" : c.Group, StringComparer.OrdinalIgnoreCase)
                .Select(g => (g.Key, g.Count()))
                .OrderBy(x => x.Key, StringComparer.OrdinalIgnoreCase)
                .ToList();
        }

        public void SaveCategoryFilter(string scope, CategoryFilter filter)
        {
            Memory.CategoryFilters ??= new Dictionary<string, CategoryFilter>(StringComparer.OrdinalIgnoreCase);
            if (filter == null) Memory.CategoryFilters.Remove(scope);
            else Memory.CategoryFilters[scope] = filter;
            Save();
            ReapplyChannelFilter();
            Changed?.Invoke();
        }

        private void ReapplyChannelFilter()
        {
            if (ViewingFavouriteChannels) return;
            string scope = XtreamClient.TryParseSource(Memory.Channels, out bool isVod, out string catId)
                ? (catId == null ? (isVod ? XtreamClient.FilterScopeMovies : XtreamClient.FilterScopeLive) : null)
                : Memory.Channels;
            CategoryFilter filter = scope != null && Memory.CategoryFilters != null && Memory.CategoryFilters.TryGetValue(scope, out CategoryFilter f) ? f : null;
            _channels = DeckRules.ApplyCategoryFilter(_rawChannels, filter);
            Memory.Channel = Math.Clamp(Memory.Channel, 0, Math.Max(0, _channels.Count - 1));
            SyncTvFavState(Memory.Channel);
        }

        /// <summary>The room's other players changed.</summary>
        public void Hear()
        {
            if (!State.Active) Changed?.Invoke();
        }

        /// <summary>Another player of the room started: the deck's own pauses (2155A).</summary>
        public void Yield()
        {
            if (State.Playing) _player.Say("pause");
        }

        public void PlayPause()
        {
            Problem = null;
            // If the user switched to a different band while another band was playing, start the newly selected band
            if (State.Active && _listBand != Band) { Start(); return; }
            if (State.Playing) _player.Say("pause");
            else if (State.Paused) _player.Say("play");
            else if (Other is MediaSession other) Tell?.Invoke(other.AppId, other.Playing ? MediaCommand.Pause : MediaCommand.Play, 0);
            else Start();
        }

        /// <summary>Plays what the dial's band has in it.</summary>
        private void Start()
        {
            if (Band == DialBand.Radio) Tune(Memory.Station);
            else if (Band == DialBand.Tv) Tune(Memory.Channel);
            else if (Memory.Tape != null) PutIn(Memory.Tape);
            else if (Memory.Disc != null) PutInDisc(Memory.Disc);
        }

        public void Stop()
        {
            if (State.Active) _player.Say("stop");
            else if (Other?.Playing == true) Tell?.Invoke(Other.AppId, MediaCommand.Pause, 0);
        }

        public void Skip(bool forward)
        {
            if (State.Active && _listBand != Band)
            {
                if (Band == DialBand.Radio || Band == DialBand.Tv) Tune(Tuned + (forward ? 1 : -1));
                else Start();
                return;
            }
            if (State.Active) _player.Say(forward ? "next" : "previous");
            else if (Other != null) Tell?.Invoke(Other.AppId, forward ? MediaCommand.Next : MediaCommand.Previous, 0);
            else if ((Band == DialBand.Radio || Band == DialBand.Tv) && Names.Count > 0) Tune(Tuned + (forward ? 1 : -1));
        }

        /// <summary>Where what is shown stands, how long it is, and whether it can be wound.</summary>
        public (double Position, double Length, bool CanWind) Position =>
            State.Active ? (State.Position, State.Length, State.Seekable)
            : Other == null ? (0, 0, false)
            : (Other.PositionNow(DateTime.UtcNow), Other.Length, Other.CanSeek);

        public void WindTo(double seconds)
        {
            var (_, length, canWind) = Position;
            if (!canWind) return;
            seconds = Math.Clamp(seconds, 0, length > 0 ? length : seconds);
            if (State.Active) _player.Seek(seconds);
            else Tell?.Invoke(Other.AppId, MediaCommand.Seek, seconds);
        }

        public void Wind(double by) => WindTo(Position.Position + by);

        public void SetBand(DialBand band)
        {
            if (Memory.Band == band) return;
            Memory.Band = band;
            Save();
            if (band == DialBand.Tv) _ = ReadChannels();
            else if (band == DialBand.Radio) _ = ReadRadioDirectory();
            Changed?.Invoke();
        }

        /// <summary>A station or a channel was chosen on the dial or in the list; on the tape band, a track.</summary>
        public void Tune(int index)
        {
            IReadOnlyList<DeckItem> names = Names;
            if (names.Count == 0) return;
            index = ((index % names.Count) + names.Count) % names.Count;
            if (Band == DialBand.Radio) Memory.Station = index;
            else if (Band == DialBand.Tv) Memory.Channel = index;
            Save();
            Play(names, index, Band);
        }

        public void AddStation(string name, string address)
        {
            Memory.Stations.Add(new DeckItem(name, address));
            RebuildRadio();
            Memory.Station = Math.Max(0, Memory.Stations.Count - 1);
            Save();
            Changed?.Invoke();
        }

        public bool IsSavedStation(DeckItem item) =>
            item != null && Memory.Stations.Any(s => string.Equals(s.Source, item.Source, StringComparison.OrdinalIgnoreCase));

        public void ToggleSavedStation(DeckItem item)
        {
            if (item == null) return;
            int existing = Memory.Stations.FindIndex(s => string.Equals(s.Source, item.Source, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0) Memory.Stations.RemoveAt(existing);
            else Memory.Stations.Add(item);
            Memory.StationsSeeded = true;
            RebuildRadio();
            Memory.Station = Math.Clamp(Memory.Station, 0, Math.Max(0, _radioCombined.Count - 1));
            Save();
            Changed?.Invoke();
        }

        public void MoveSavedStation(int fromIndex, int toIndex)
        {
            var list = Memory.Stations;
            if (fromIndex < 0 || fromIndex >= list.Count || toIndex < 0 || toIndex >= list.Count || fromIndex == toIndex) return;
            DeckItem moved = list[fromIndex];
            list.RemoveAt(fromIndex);
            list.Insert(toIndex, moved);
            RebuildRadio();
            Save();
            Changed?.Invoke();
        }

        public void RemoveStation(int index)
        {
            if (index < 0 || index >= Memory.Stations.Count) return;
            Memory.Stations.RemoveAt(index);
            Memory.StationsSeeded = true;
            RebuildRadio();
            Memory.Station = Math.Clamp(Memory.Station, 0, Math.Max(0, _radioCombined.Count - 1));
            Save();
            Changed?.Invoke();
        }

        private string RegisterSavedSource(List<SavedSource> bucket, string prefix, string rawSource, IReadOnlyList<DeckItem> builtIn)
        {
            if (string.IsNullOrWhiteSpace(rawSource)) return rawSource;
            if (rawSource.StartsWith("roda:", StringComparison.OrdinalIgnoreCase)) return rawSource;
            if (builtIn.Any(d => string.Equals(d.Source, rawSource, StringComparison.OrdinalIgnoreCase))) return rawSource;
            SavedSource existing = bucket.FirstOrDefault(s => string.Equals(s.ReadSource(), rawSource.Trim(), StringComparison.OrdinalIgnoreCase));
            if (existing == null)
            {
                existing = SavedSource.Create(rawSource);
                bucket.Add(existing);
            }
            return prefix + existing.Id;
        }

        private static string ResolveSavedSource(List<SavedSource> bucket, string prefix, string source)
        {
            if (string.IsNullOrWhiteSpace(source) || !source.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) return source;
            string id = source.Substring(prefix.Length);
            SavedSource found = bucket.FirstOrDefault(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
            return found?.ReadSource() ?? "";
        }

        public void RemoveSavedRadioList(string id)
        {
            Memory.SavedRadioLists.RemoveAll(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
            if (string.Equals(Memory.RadioDirectory, DeckRules.SavedRadioPrefix + id, StringComparison.OrdinalIgnoreCase))
            {
                Memory.RadioDirectory = DeckRules.DefaultRadioDirectory(RegionInfo.CurrentRegion.TwoLetterISORegionName);
                _radioRead = null;
            }
            Save();
            _ = ReadRadioDirectory();
            Changed?.Invoke();
        }

        public void RemoveSavedChannelList(string id)
        {
            Memory.SavedChannelLists.RemoveAll(s => string.Equals(s.Id, id, StringComparison.OrdinalIgnoreCase));
            string token = DeckRules.SavedTvPrefix + id;
            if (string.Equals(Memory.Channels, token, StringComparison.OrdinalIgnoreCase))
            {
                Memory.Channels = DeckRules.DefaultTvDirectory(RegionInfo.CurrentRegion.TwoLetterISORegionName);
                _channelsRead = null;
            }
            if (string.Equals(Memory.LastChannelDirectory, token, StringComparison.OrdinalIgnoreCase))
                Memory.LastChannelDirectory = DeckRules.DefaultTvDirectory(RegionInfo.CurrentRegion.TwoLetterISORegionName);
            Save();
            _ = ReadChannels();
            Changed?.Invoke();
        }

        /// <summary>The open radio station directory (IPRD, saved M3U token, or custom M3U address; empty = custom stations only).</summary>
        public Task SetRadioDirectory(string source)
        {
            string stored = string.IsNullOrWhiteSpace(source)
                ? ""
                : RegisterSavedSource(Memory.SavedRadioLists, DeckRules.SavedRadioPrefix, source, DeckRules.RadioDirectories);
            Memory.RadioDirectory = stored;
            Memory.Station = 0;
            Save();
            if (string.IsNullOrWhiteSpace(Memory.RadioDirectory))
            {
                _radioDirectory = new List<DeckItem>();
                _radioRead = "";
                RebuildRadio();
                Changed?.Invoke();
                return Task.CompletedTask;
            }
            return ReadRadioDirectory();
        }

        public async Task ReadRadioDirectory()
        {
            string key = Memory.RadioDirectory;
            if (string.IsNullOrWhiteSpace(key) || key == _radioRead) return;
            if (string.Equals(key, DeckRules.SceneRadioSource, StringComparison.OrdinalIgnoreCase))
            {
                _radioDirectory = new List<DeckItem>(DeckRules.SceneRadioStations);
                _radioRead = key;
                RebuildRadio();
                Problem = null;
                Changed?.Invoke();
                return;
            }
            string source = ResolveSavedSource(Memory.SavedRadioLists, DeckRules.SavedRadioPrefix, key);
            if (string.IsNullOrWhiteSpace(source)) return;
            LoadingRadio = true;
            Changed?.Invoke();
            try
            {
                bool remote = source.StartsWith("http", StringComparison.OrdinalIgnoreCase);
                string text = remote ? await DeckRules.FetchListAsync(Web, source) : await File.ReadAllTextAsync(source);
                List<DeckItem> parsed = DeckRules.ParseList(text, remote ? null : Path.GetDirectoryName(source));
                if (remote) parsed.Sort((a, b) => DeckRules.CompareNames(a.Name, b.Name));
                _radioDirectory = parsed;
                _radioRead = key;
                RebuildRadio();
                Problem = _radioCombined.Count == 0 ? "No stations in that list." : null;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is IOException || ex is TaskCanceledException
                                       || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is UriFormatException
                                       || ex is ArgumentException || ex is NotSupportedException)
            {
                _radioDirectory = new List<DeckItem>();
                RebuildRadio();
                Problem = $"The station list could not be read: {ex.Message}";
                ShellLogger.Warning("Deck: " + Problem);
            }
            finally
            {
                LoadingRadio = false;
            }
            Changed?.Invoke();
        }

        /// <summary>True when the TV band is currently tuned to the user's ordered Favourite channels list.</summary>
        public bool ViewingFavouriteChannels =>
            string.Equals(Memory.Channels, DeckRules.FavouritesSource, StringComparison.OrdinalIgnoreCase);

        public bool IsFavouriteChannel(DeckItem item) =>
            item != null && Memory.FavouriteChannels.Any(f => string.Equals(f.Source, item.Source, StringComparison.OrdinalIgnoreCase));

        public void ToggleFavouriteChannel(DeckItem item)
        {
            if (item == null) return;
            int existing = Memory.FavouriteChannels.FindIndex(f => string.Equals(f.Source, item.Source, StringComparison.OrdinalIgnoreCase));
            if (existing >= 0) Memory.FavouriteChannels.RemoveAt(existing);
            else Memory.FavouriteChannels.Add(item);
            RefreshFavouriteChannelsIfActive();
            Save();
            SyncTvFavState(State.Active && _listBand == DialBand.Tv ? State.Index : Memory.Channel);
            Changed?.Invoke();
        }

        public void MoveFavouriteChannel(int fromIndex, int toIndex)
        {
            var favs = Memory.FavouriteChannels;
            if (fromIndex < 0 || fromIndex >= favs.Count || toIndex < 0 || toIndex >= favs.Count || fromIndex == toIndex) return;
            DeckItem current = ViewingFavouriteChannels && Memory.Channel >= 0 && Memory.Channel < favs.Count ? favs[Memory.Channel] : null;
            DeckItem moved = favs[fromIndex];
            favs.RemoveAt(fromIndex);
            favs.Insert(toIndex, moved);
            if (current != null)
            {
                int nextIdx = favs.IndexOf(current);
                if (nextIdx >= 0) Memory.Channel = nextIdx;
            }
            RefreshFavouriteChannelsIfActive();
            Save();
            Changed?.Invoke();
        }

        public void RemoveFavouriteChannel(int index)
        {
            var favs = Memory.FavouriteChannels;
            if (index < 0 || index >= favs.Count) return;
            favs.RemoveAt(index);
            if (ViewingFavouriteChannels)
                Memory.Channel = Math.Clamp(Memory.Channel, 0, Math.Max(0, favs.Count - 1));
            RefreshFavouriteChannelsIfActive();
            Save();
            SyncTvFavState(State.Active && _listBand == DialBand.Tv ? State.Index : Memory.Channel);
            Changed?.Invoke();
        }

        private void ToggleCurrentTvFavourite()
        {
            if (_listBand != DialBand.Tv || _list.Count == 0) return;
            int idx = Math.Clamp(State.Index, 0, _list.Count - 1);
            ToggleFavouriteChannel(_list[idx]);
        }

        private async Task ToggleFavouriteChannelMode()
        {
            if (ViewingFavouriteChannels)
            {
                string fallback = !string.IsNullOrWhiteSpace(Memory.LastChannelDirectory)
                    ? Memory.LastChannelDirectory
                    : DeckRules.DefaultTvDirectory(RegionInfo.CurrentRegion.TwoLetterISORegionName);
                await SetChannels(fallback);
            }
            else
            {
                if (Memory.FavouriteChannels.Count == 0) return;
                await SetChannels(DeckRules.FavouritesSource);
            }
            if (_channels.Count > 0 && Band == DialBand.Tv)
                Play(_channels, Math.Clamp(Memory.Channel, 0, _channels.Count - 1), DialBand.Tv);
        }

        private void RefreshFavouriteChannelsIfActive()
        {
            if (!ViewingFavouriteChannels) return;
            _channels = new List<DeckItem>(Memory.FavouriteChannels);
            _channelsRead = DeckRules.FavouritesSource;
            if (_listBand == DialBand.Tv) _list = _channels;
        }

        private void SyncTvFavState(int index)
        {
            if (_listBand != DialBand.Tv) return;
            DeckItem cur = index >= 0 && index < _list.Count ? _list[index] : null;
            _player.FavState(ViewingFavouriteChannels, IsFavouriteChannel(cur));
        }

        /// <summary>The TV channel list: an M3U file, an address of one, a saved list token, Xtream source, or DeckRules.FavouritesSource.</summary>
        public Task SetChannels(string source)
        {
            string stored = RegisterSavedSource(Memory.SavedChannelLists, DeckRules.SavedTvPrefix, source, DeckRules.TvDirectories);
            if (!string.IsNullOrWhiteSpace(stored) && !string.Equals(stored, DeckRules.FavouritesSource, StringComparison.OrdinalIgnoreCase))
                Memory.LastChannelDirectory = stored;
            Memory.Channels = stored;
            Memory.Channel = 0;
            Save();
            return ReadChannels();
        }

        public async Task<(bool Ok, string Error)> ConnectXtreamAsync(string server, string username, string password, string userAgent)
        {
            var account = new XtreamAccount
            {
                Server = XtreamClient.NormalizeServer(server),
                Username = (username ?? "").Trim(),
                UserAgent = string.IsNullOrWhiteSpace(userAgent) ? null : userAgent.Trim(),
            };
            account.SetPassword(password);
            try
            {
                (bool ok, string status) = await XtreamClient.AuthenticateAsync(Web, account);
                if (!ok) return (false, $"Xtream sign-in was rejected ({status}).");
                Memory.Xtream = account;
                _xtreamCategoriesLoaded = false;
                _xtreamLiveCategories = new List<XtreamCategory>();
                _xtreamMovieCategories = new List<XtreamCategory>();
                _channelsRead = null;
                Memory.Channels = XtreamClient.LiveAll;
                Memory.LastChannelDirectory = XtreamClient.LiveAll;
                Memory.Channel = 0;
                Save();
                await ReadChannels();
                return (true, null);
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is System.Text.Json.JsonException
                                       || ex is UriFormatException || ex is InvalidOperationException || ex is ArgumentException)
            {
                return (false, $"Could not connect to Xtream server: {ex.Message}");
            }
        }

        public void DisconnectXtream()
        {
            Memory.Xtream = null;
            _xtreamLiveCategories = new List<XtreamCategory>();
            _xtreamMovieCategories = new List<XtreamCategory>();
            _xtreamCategoriesLoaded = false;
            if (XtreamClient.IsXtreamSource(Memory.Channels))
            {
                string fallback = DeckRules.DefaultTvDirectory(RegionInfo.CurrentRegion.TwoLetterISORegionName);
                Memory.Channels = fallback;
                Memory.LastChannelDirectory = fallback;
                Memory.Channel = 0;
                _channelsRead = null;
            }
            Save();
            _ = ReadChannels();
            Changed?.Invoke();
        }

        private async Task EnsureXtreamCategoriesAsync()
        {
            if (_xtreamCategoriesLoaded || !HasXtream) return;
            try
            {
                Task<List<XtreamCategory>> liveTask = XtreamClient.LoadCategoriesAsync(Web, Memory.Xtream, movies: false);
                Task<List<XtreamCategory>> vodTask = XtreamClient.LoadCategoriesAsync(Web, Memory.Xtream, movies: true);
                await Task.WhenAll(liveTask, vodTask);
                _xtreamLiveCategories = liveTask.Result;
                _xtreamMovieCategories = vodTask.Result;
                _xtreamCategoriesLoaded = true;
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is TaskCanceledException || ex is System.Text.Json.JsonException)
            {
                ShellLogger.Warning("Deck: Xtream categories could not be read: " + ex.Message);
            }
        }

        public async Task ReadChannels()
        {
            string source = Memory.Channels;
            if (string.Equals(source, DeckRules.FavouritesSource, StringComparison.OrdinalIgnoreCase))
            {
                _channels = new List<DeckItem>(Memory.FavouriteChannels);
                _channelsRead = source;
                Problem = null;
                SyncTvFavState(Memory.Channel);
                Changed?.Invoke();
                return;
            }
            if (string.IsNullOrWhiteSpace(source) || source == _channelsRead) return;
            LoadingChannels = true;
            Changed?.Invoke();
            try
            {
                if (XtreamClient.TryParseSource(source, out bool movies, out string catId))
                {
                    if (!HasXtream)
                    {
                        _rawChannels = new List<DeckItem>();
                        _channels = new List<DeckItem>();
                        Problem = "No channels in that list.";
                    }
                    else
                    {
                        await EnsureXtreamCategoriesAsync();
                        var catMap = (movies ? _xtreamMovieCategories : _xtreamLiveCategories)
                            .ToDictionary(c => c.Id, c => c.Name, StringComparer.OrdinalIgnoreCase);
                        _rawChannels = await XtreamClient.LoadStreamsAsync(Web, Memory.Xtream, movies, catId, catMap);
                        string scope = movies ? XtreamClient.FilterScopeMovies : XtreamClient.FilterScopeLive;
                        CategoryFilter filter = catId == null && Memory.CategoryFilters != null && Memory.CategoryFilters.TryGetValue(scope, out CategoryFilter f) ? f : null;
                        _channels = DeckRules.ApplyCategoryFilter(_rawChannels, filter);
                        _channelsRead = source;
                        Problem = _channels.Count == 0 ? "No streams in that category." : null;
                    }
                }
                else
                {
                    if (HasXtream && !_xtreamCategoriesLoaded) _ = EnsureXtreamCategoriesAsync().ContinueWith(_ => _ui.BeginInvoke(new Action(() => Changed?.Invoke())));
                    string resolved = ResolveSavedSource(Memory.SavedChannelLists, DeckRules.SavedTvPrefix, source);
                    if (string.IsNullOrWhiteSpace(resolved))
                    {
                        _rawChannels = new List<DeckItem>();
                        _channels = new List<DeckItem>();
                        Problem = "No channels in that list.";
                    }
                    else
                    {
                        bool remote = resolved.StartsWith("http", StringComparison.OrdinalIgnoreCase);
                        string text = remote ? await DeckRules.FetchListAsync(Web, resolved, Memory.Xtream?.UserAgent) : await File.ReadAllTextAsync(resolved);
                        List<DeckItem> parsed = DeckRules.ParseList(text, remote ? null : Path.GetDirectoryName(resolved));
                        if (remote) parsed.Sort((a, b) => DeckRules.CompareNames(a.Name, b.Name));
                        _rawChannels = parsed;
                        CategoryFilter filter = Memory.CategoryFilters != null && Memory.CategoryFilters.TryGetValue(source, out CategoryFilter f) ? f : null;
                        _channels = DeckRules.ApplyCategoryFilter(_rawChannels, filter);
                        _channelsRead = source;
                        Problem = _channels.Count == 0 ? "No channels in that list." : null;
                    }
                }
            }
            catch (Exception ex) when (ex is HttpRequestException || ex is IOException || ex is TaskCanceledException
                                       || ex is UnauthorizedAccessException || ex is InvalidOperationException || ex is UriFormatException
                                       || ex is ArgumentException || ex is NotSupportedException || ex is System.Text.Json.JsonException)
            {
                _channels = new List<DeckItem>();
                Problem = $"The channel list could not be read: {ex.Message}";
                ShellLogger.Warning("Deck: " + Problem);
            }
            finally
            {
                LoadingChannels = false;
            }
            Changed?.Invoke();
        }

        /// <summary>A tape goes in (a folder or an M3U list) and plays.</summary>
        public void PutIn(string tape)
        {
            List<DeckItem> items = Read(tape);
            if (items == null) return;
            Memory.Tape = tape;
            SetBandQuietly(DialBand.Tape);
            Play(items, 0, DialBand.Tape);
        }

        /// <summary>A disc goes in: a drive with an audio disc ("D:"), or an album folder (4344C).</summary>
        public void PutInDisc(string disc)
        {
            if (disc.Length <= 3 && disc.Contains(':'))
            {
                if (!Ready()) return;
                Memory.Disc = disc;
                SetBandQuietly(DialBand.Tape);
                // the disc's tracks are numbered, not named; the player counts them
                _list = Array.Empty<DeckItem>();
                _listBand = DialBand.Tape;
                _player.Disc(disc);
                Changed?.Invoke();
                return;
            }
            List<DeckItem> items = Read(disc);
            if (items == null) return;
            Memory.Disc = disc;
            SetBandQuietly(DialBand.Tape);
            Play(items, 0, DialBand.Tape);
        }

        public void Eject(bool disc)
        {
            if (disc) Memory.Disc = null;
            else Memory.Tape = null;
            Save();
            if (State.Active) _player.Say("stop");
            _list = Array.Empty<DeckItem>();
            Changed?.Invoke();
        }

        private void SetBandQuietly(DialBand band)
        {
            Memory.Band = band;
            Save();
        }

        private List<DeckItem> Read(string source)
        {
            try
            {
                List<DeckItem> items = DeckRules.FromSource(source);
                if (items.Count > 0) return items;
                Problem = $"Nothing to play in {source}";
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Problem = $"That could not be read: {ex.Message}";
                ShellLogger.Warning("Deck: " + Problem);
            }
            Changed?.Invoke();
            return null;
        }

        public void SetTone(double bass, double treble)
        {
            Memory.Bass = bass;
            Memory.Treble = treble;
            Memory.EqPreset = "flat";
            Save();
            _player.Tone(bass, treble);
        }

        public void SetEqPreset(string preset)
        {
            string p = string.IsNullOrWhiteSpace(preset) ? "flat" : preset.Trim().ToLowerInvariant();
            Memory.EqPreset = p;
            if (p == "flat") { Memory.Bass = 0; Memory.Treble = 0; }
            else if (p == "loudness") { Memory.Bass = 4.5; Memory.Treble = 3.0; }
            else if (p == "vinyl") { Memory.Bass = 3.5; Memory.Treble = -2.5; }
            else if (p == "latenight") { Memory.Bass = -4.0; Memory.Treble = -1.5; }
            Save();
            _player.Tone(Memory.Bass, Memory.Treble, p == "flat" ? null : p);
            Changed?.Invoke();
        }

        public void SetSleepTimer(int minutes)
        {
            SleepMinutes = Math.Max(0, minutes);
            _player.Sleep(SleepMinutes);
            Changed?.Invoke();
        }

        public void SetSilent(bool silent)
        {
            if (Memory.Silent == silent) return;
            Memory.Silent = silent;
            Save();
            PushTvPrefs();
            Changed?.Invoke();
        }

        public void SetTvScanlines(bool enabled)
        {
            if (Memory.TvScanlines == enabled) return;
            Memory.TvScanlines = enabled;
            Save();
            PushTvPrefs();
            Changed?.Invoke();
        }

        public void SetLoudnessNorm(bool enabled)
        {
            if (Memory.LoudnessNorm == enabled) return;
            Memory.LoudnessNorm = enabled;
            Save();
            Changed?.Invoke();
        }

        public void SetShowTvForMusic(bool show)
        {
            if (Memory.ShowTvForMusic == show) return;
            Memory.ShowTvForMusic = show;
            Save();
            PushTvPrefs();
            Changed?.Invoke();
        }

        public void SetOnlineLyrics(bool enabled)
        {
            if (Memory.OnlineLyrics == enabled) return;
            Memory.OnlineLyrics = enabled;
            Save();
            PushTvPrefs();
            Changed?.Invoke();
        }

        private void PushTvPrefs() =>
            _player.TvPrefs(Memory.TvGlassPercent, Memory.TvFillScreen, Memory.TvGlowRaster, Memory.ShowTvForMusic, Memory.OnlineLyrics, Memory.TvScanlines, Memory.Silent);

        private void SaveTvPrefs(int glass, bool fill, bool glow, bool? scanlines)
        {
            int clamped = Math.Clamp(glass, 0, 100);
            bool nextScan = scanlines ?? Memory.TvScanlines;
            if (Memory.TvGlassPercent == clamped && Memory.TvFillScreen == fill && Memory.TvGlowRaster == glow && Memory.TvScanlines == nextScan) return;
            Memory.TvGlassPercent = clamped;
            Memory.TvFillScreen = fill;
            Memory.TvGlowRaster = glow;
            Memory.TvScanlines = nextScan;
            Save();
        }

        public void Save()
        {
            try { Memory.Save(MemoryFile); }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException) { ShellLogger.Warning("Deck: not remembered: " + ex.Message); }
        }

        private void OnAiCaptionsRequested(string mode)
        {
            if (string.Equals(mode, "off", StringComparison.OrdinalIgnoreCase))
            {
                StopAiCaptions(showOsd: true);
                return;
            }
            if (string.Equals(mode, "toggle", StringComparison.OrdinalIgnoreCase))
            {
                if (_aiCaptionBadge != null) { StopAiCaptions(showOsd: true); return; }
                mode = _lastAiCaptionMode;
            }
            bool translate = string.Equals(mode, "translate", StringComparison.OrdinalIgnoreCase);
            string lang = translate ? "auto" : string.Equals(mode, "no", StringComparison.OrdinalIgnoreCase) ? "no" : "en";
            string badge = translate ? "→EN" : lang == "no" ? "NO" : "EN";
            _lastAiCaptionMode = translate ? "translate" : lang;
            if (FeatureDesktopHost.StartEmbeddedCaptions?.Invoke(_player.ProcessId, lang, translate) == true)
            {
                _aiCaptionBadge = badge;
                _player.LiveCaption("", badge);
                _player.ShowOsd($"WHISPER: {badge}");
            }
            else
            {
                _aiCaptionBadge = null;
            }
        }

        private void StopAiCaptions(bool showOsd)
        {
            bool wasOn = _aiCaptionBadge != null;
            _aiCaptionBadge = null;
            if (wasOn)
            {
                FeatureDesktopHost.StopEmbeddedCaptions?.Invoke();
                _player.LiveCaption("", null);
                if (showOsd) _player.ShowOsd("WHISPER: OFF");
            }
        }

        private async Task OnGenerateSrtRequestedAsync(string mode)
        {
            if (_generatingSrt) { _player.ShowOsd("SRT ALREADY RUNNING"); return; }
            DeckItem cur = Item(State.Index);
            if (cur == null || string.IsNullOrWhiteSpace(cur.Source) || cur.Source.Contains("://") || !File.Exists(cur.Source))
            {
                _player.ShowOsd("SRT NEEDS A LOCAL FILE");
                return;
            }
            string ffmpeg = FeatureDesktopHost.PartProgram?.Invoke("ffmpeg", Path.Combine("bin", "ffmpeg.exe"));
            if (string.IsNullOrEmpty(ffmpeg) || !File.Exists(ffmpeg))
            {
                FeatureDesktopHost.GetPart?.Invoke("ffmpeg");
                return;
            }

            bool translate = string.Equals(mode, "translate", StringComparison.OrdinalIgnoreCase);
            string lang = translate ? "auto" : string.Equals(mode, "no", StringComparison.OrdinalIgnoreCase) ? "no" : "en";
            string dir = Path.GetDirectoryName(cur.Source) ?? "";
            string stem = Path.GetFileNameWithoutExtension(cur.Source);
            string srtPath = Path.Combine(dir, translate ? $"{stem}.en.srt" : $"{stem}.srt");
            string tempWav = Path.Combine(Path.GetTempPath(), $"roda-srt-{Guid.NewGuid():N}.wav");

            _generatingSrt = true;
            _player.ShowOsd("EXTRACTING AUDIO...");
            try
            {
                bool extracted = await Task.Run(() => ExtractWav16k(ffmpeg, cur.Source, tempWav));
                if (!extracted)
                {
                    TryDeleteFile(tempWav);
                    _generatingSrt = false;
                    _player.ShowOsd("AUDIO EXTRACT FAILED");
                    return;
                }
                bool started = FeatureDesktopHost.TranscribeWavToSrt?.Invoke(
                    tempWav,
                    srtPath,
                    lang,
                    translate,
                    pct => _ui.BeginInvoke(new Action(() => _player.ShowOsd($"WHISPER SRT: {pct}%"))),
                    (outPath, cues, err) => _ui.BeginInvoke(new Action(() =>
                    {
                        TryDeleteFile(tempWav);
                        _generatingSrt = false;
                        if (string.IsNullOrEmpty(err) && File.Exists(outPath))
                            _player.AddSubtitle(outPath);
                        else
                        {
                            ShellLogger.Warning("Deck: SRT generation failed: " + (err ?? "no file written"));
                            _player.ShowOsd("SRT FAILED");
                        }
                    }))) == true;
                if (!started)
                {
                    TryDeleteFile(tempWav);
                    _generatingSrt = false;
                }
            }
            catch (Exception ex)
            {
                TryDeleteFile(tempWav);
                _generatingSrt = false;
                ShellLogger.Warning("Deck: SRT extraction failed: " + ex.Message);
                _player.ShowOsd("SRT FAILED");
            }
        }

        private static bool ExtractWav16k(string ffmpegExe, string mediaPath, string wavPath)
        {
            var psi = new ProcessStartInfo(ffmpegExe)
            {
                UseShellExecute = false,
                CreateNoWindow = true,
                RedirectStandardError = true,
            };
            psi.ArgumentList.Add("-y");
            psi.ArgumentList.Add("-i");
            psi.ArgumentList.Add(mediaPath);
            psi.ArgumentList.Add("-vn");
            psi.ArgumentList.Add("-ac");
            psi.ArgumentList.Add("1");
            psi.ArgumentList.Add("-ar");
            psi.ArgumentList.Add("16000");
            psi.ArgumentList.Add("-c:a");
            psi.ArgumentList.Add("pcm_s16le");
            psi.ArgumentList.Add(wavPath);
            using var p = Process.Start(psi);
            if (p == null) return false;
            _ = p.StandardError.ReadToEnd();
            p.WaitForExit(300_000);
            return p.HasExited && p.ExitCode == 0 && File.Exists(wavPath);
        }

        private static void TryDeleteFile(string path)
        {
            try { if (File.Exists(path)) File.Delete(path); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        public void Dispose()
        {
            StopAiCaptions(showOsd: false);
            FlushResume();
            _player.Dispose();
        }
    }
}
#endif
