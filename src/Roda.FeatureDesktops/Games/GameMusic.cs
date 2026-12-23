// Roda addition (new file, 23 Dec 2026, cards 4224-4226). Licensed under the Apache License 2.0.
// What plays a ScummVM game's music. It belongs to the host, not to the Games room's window, so the music goes on when
// the room is left. Otium makes the one sound that is asked for into a file; Windows plays the file. Never in RodaPE.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.ComponentModel;
using System.IO;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Media;
using ManagedShell.Common.Logging;

namespace Roda.FeatureDesktops.Games
{
    public sealed class GameMusic
    {
        private static readonly string Folder = Path.Combine(Path.GetTempPath(), "Roda", "music");

        private readonly MediaPlayer _player = new MediaPlayer();
        private readonly Func<GameEntry, string, string, string> _prepare;
        private readonly Func<GameEntry, GameSound, bool> _skipped;
        private IReadOnlyList<GameSound> _list = Array.Empty<GameSound>();
        private int _asked;
        private bool _opened;   // the player keeps the last file's place and length until the next one is open

        /// <param name="prepare">Makes a game's sound (its id) into the file named last, and says which file to play;
        /// called on another thread.</param>
        /// <param name="skipped">True for a track the person took the tick off (4226A).</param>
        public GameMusic(Func<GameEntry, string, string, string> prepare, Func<GameEntry, GameSound, bool> skipped)
        {
            _prepare = prepare;
            _skipped = skipped;
            _player.MediaOpened += (s, e) => _opened = true;
            _player.MediaEnded += (s, e) => Ended();
            _player.MediaFailed += (s, e) => Fail(e.ErrorException);
        }

        public GameEntry Game { get; private set; }
        public GameSound Sound { get; private set; }
        public bool Playing { get; private set; }

        /// <summary>True when the sound that was asked for last could not be played.</summary>
        public bool Failed { get; private set; }

        /// <summary>Another sound, or playing, paused or failed. Not the position, which is read while it is shown.</summary>
        public event Action Changed;

        public TimeSpan Position
        {
            get => _opened ? _player.Position : TimeSpan.Zero;
            set { if (_opened) _player.Position = value; }
        }

        public TimeSpan Length => _opened && _player.NaturalDuration.HasTimeSpan ? _player.NaturalDuration.TimeSpan : TimeSpan.FromSeconds(Sound?.Seconds ?? 0);

        /// <summary>Plays a sound; <paramref name="list"/> is what Next and Previous go through.</summary>
        public async void Play(GameEntry game, IReadOnlyList<GameSound> list, GameSound sound)
        {
            int asked = ++_asked;
            _player.Close();
            _opened = false;
            (Game, _list, Sound, Playing, Failed) = (game, list, sound, true, false);
            Changed?.Invoke();
            string file;
            try
            {
                file = await Task.Run(() =>
                {
                    Directory.CreateDirectory(Folder);
                    DeleteOld();
                    return _prepare(game, sound.Id, Path.Combine(Folder, $"{Environment.ProcessId}-{asked}.wav"));
                });
            }
            catch (Exception e) when (e is InvalidOperationException or IOException or UnauthorizedAccessException or Win32Exception or JsonException)
            {
                if (asked == _asked) Fail(e);
                return;
            }
            if (asked != _asked) return;
            _player.Open(new Uri(file));
            if (Playing) _player.Play();
        }

        public void Pause()
        {
            if (!Playing) return;
            Playing = false;
            _player.Pause();
            Changed?.Invoke();
        }

        public void Resume()
        {
            if (Failed) { Play(Game, _list, Sound); return; }
            Playing = true;
            _player.Play();
            Changed?.Invoke();
        }

        /// <summary>The next (1) or the previous (-1) track with a tick; nothing at the end of the list.</summary>
        public void Step(int step)
        {
            if (After(_list, Sound, step, s => _skipped(Game, s)) is GameSound next) Play(Game, _list, next);
        }

        public static GameSound After(IReadOnlyList<GameSound> list, GameSound current, int step, Func<GameSound, bool> skipped)
        {
            int at = list.ToList().IndexOf(current);
            do at += step;
            while (at >= 0 && at < list.Count && skipped(list[at]));
            return at >= 0 && at < list.Count ? list[at] : null;
        }

        public void Stop()
        {
            _asked++;
            _player.Close();
            Playing = false;
        }

        /// <summary>After a track comes the next one; an effect is heard once.</summary>
        private void Ended()
        {
            int before = _asked;
            if (Sound.Music) Step(1);
            if (_asked != before) return;
            Playing = false;
            _player.Stop();
            Changed?.Invoke();
        }

        private void Fail(Exception e)
        {
            ShellLogger.Warning($"Games: sound {Sound.Id} of {Game.Name} did not play: {e?.Message}");
            Playing = false;
            Failed = true;
            Changed?.Invoke();
        }

        private static void DeleteOld()
        {
            foreach (string file in Directory.EnumerateFiles(Folder))
            {
                try { File.Delete(file); }
                catch (Exception e) when (e is IOException or UnauthorizedAccessException) { }   // still held by the player; it goes the next time
            }
        }
    }
}
#endif
