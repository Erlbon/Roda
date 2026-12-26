// Roda addition (new file, 22 Dec 2026, card 3976A). Licensed under the Apache License 2.0. Desktop build only.
// A Garrio call in a window of its own: it opens when a call rings or is made, whether the chat window is open or not, and
// closes a moment after the call is over. SomeRoomModel holds what the call is; CallMedia its sound and picture.

using System;
using System.Collections.Generic;
using System.IO;
using System.Media;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Shell;
using System.Windows.Threading;
using ManagedShell.Common.Logging;
using Roda.Common;
using Roda.Common.Garrio;
using Roda.Common.Localization;

namespace Roda
{
    internal sealed class CallWindow : Window
    {
        private static CallWindow _open;

        private readonly SomeRoomModel _model = SomeRoomHost.Model;
        private readonly string _id;
        private readonly TextBlock _words = new TextBlock { VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis, Margin = new Thickness(0, 0, 12, 0) };
        private readonly Image _theirs = new Image { Stretch = Stretch.Uniform };
        private readonly Image _mine = new Image { Width = 176, RenderTransformOrigin = new Point(0.5, 0.5), RenderTransform = new ScaleTransform(-1, 1) };   // mirrored, as people know themselves
        private readonly Border _mineFrame;
        private readonly StackPanel _who = new StackPanel { HorizontalAlignment = HorizontalAlignment.Center, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _answerCamera, _answer, _sound, _cameraButton, _otherCamera, _end;
        private readonly DispatcherTimer _tick = new DispatcherTimer { Interval = TimeSpan.FromSeconds(1) };
        private readonly SoundPlayer _ring;
        private SomeRoomModel.Call _call;
        private CallMedia _media;
        private Microphone _microphone;
        private Camera _camera;
        private List<string> _cameras = new List<string>();
        private int _which;
        private DateTime? _since;
        private bool _muted, _askedVideo, _cameraShows;
        private volatile bool _sendPicture;
        private string _note;   // something that went wrong or was refused, shown beside the time

        /// <summary>Every change of a call comes here.</summary>
        public static void Changed(SomeRoomModel.Call call)
        {
            if (_open == null || _open._id != call.Id)
            {
                if (call.State == "ended") return;
                _open?.Close();   // the last call's, still saying why it ended
                _open = new CallWindow(call);
                _open.Closed += (s, e) => { if (_open == s) _open = null; };
                _open.Show();
            }
            _open.Update(call);
        }

        private static string Text(string english) => AutoTranslate.Text(english);

        private CallWindow(SomeRoomModel.Call call)
        {
            _id = call.Id;
            _call = call;
            AutoTranslate.SetKeep(this, true);   // Roda's own words come through Text; the rest are people's names
            Title = call.Name;
            (Width, Height, MinWidth, MinHeight) = call.Video ? (820, 580, 460, 360) : (500, 380, 460, 320);
            WindowStyle = WindowStyle.None;
            AllowsTransparency = true;
            Background = Brushes.Transparent;
            UseLayoutRounding = true;
            WindowStartupLocation = WindowStartupLocation.CenterScreen;
            ShowActivated = !call.Incoming;   // a call that rings does not take what is being typed elsewhere
            Topmost = call.Incoming;
            SetResourceReference(ForegroundProperty, "MenuItemForeground");
            ButtonLook.Use(this);
            this.KeepInWorkArea();
            WindowChrome.SetWindowChrome(this, new WindowChrome { CaptionHeight = 0, ResizeBorderThickness = new Thickness(16, 11, 16, 21), GlassFrameThickness = new Thickness(0), UseAeroCaptionButtons = false });

            _answerCamera = Button("Answer with camera", () => Answer(true));
            _answer = Button("Answer", () => Answer(false));
            _sound = Button("Mute", () => Mute(!_muted));
            _cameraButton = Button("Turn camera on", ToggleCamera);
            _otherCamera = Button("Other camera", () => { _which++; StopCamera(); StartCamera(); });
            _end = Button("Hang up", _model.HangUp);

            var face = SomeWindow.Disc(SomeWindow.ReadPicture(_model.Picture(call.AccountId, call.Conversation), 240), call.Name, 120);
            face.HorizontalAlignment = HorizontalAlignment.Center;
            _who.Children.Add(face);
            _who.Children.Add(new TextBlock { Text = call.Name, FontSize = RodaFonts.MediumTitleSize, FontWeight = FontWeights.Bold, Margin = new Thickness(20, 12, 20, 0), HorizontalAlignment = HorizontalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            _mineFrame = new Border { Child = _mine, BorderThickness = new Thickness(1), Margin = new Thickness(12), HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Bottom, Visibility = Visibility.Collapsed };
            _mineFrame.SetResourceReference(Border.BorderBrushProperty, "RodaBarLine");

            var root = new DockPanel();
            root.SetResourceReference(Panel.BackgroundProperty, "MenuBackgroundGradient");
            var bar = new DockPanel();
            var close = Glyph("Close", "M2,2 L10,10 M10,2 L2,10", Close);
            var minimise = Glyph("Minimise", "M1,6 H10", () => WindowState = WindowState.Minimized);
            foreach (var button in new[] { close, minimise })
            {
                DockPanel.SetDock(button, Dock.Right);
                bar.Children.Add(button);
            }
            bar.Children.Add(new TextBlock { Text = call.Name, FontWeight = FontWeights.Bold, VerticalAlignment = VerticalAlignment.Center, TextTrimming = TextTrimming.CharacterEllipsis });
            var top = SomeWindow.Band(bar, null, new Thickness(14, 6, 8, 6), new Thickness(0, 0, 0, 1));
            DockPanel.SetDock(top, Dock.Top);
            root.Children.Add(top);

            var line = new DockPanel();
            var buttons = new StackPanel { Orientation = Orientation.Horizontal };
            foreach (var button in new[] { _otherCamera, _cameraButton, _sound, _answerCamera, _answer, _end }) buttons.Children.Add(button);
            DockPanel.SetDock(buttons, Dock.Right);
            line.Children.Add(buttons);
            line.Children.Add(_words);
            var bottom = SomeWindow.Band(line, "RodaBarBack", new Thickness(14, 8, 8, 8), new Thickness(0, 1, 0, 0));
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(bottom);

            var stage = new Grid { ClipToBounds = true };
            stage.Children.Add(_who);
            stage.Children.Add(_theirs);
            stage.Children.Add(_mineFrame);
            root.Children.Add(stage);

            var frame = new DecoBorder();
            frame.SetResourceReference(StyleProperty, "RodaWindowStyle");
            var inside = new Border { Padding = new Thickness(1, 3, 1, 1), Background = Brushes.Transparent, Child = new DecoBorder { CornerRadius = new CornerRadius(6), ClipContent = true, Child = root } };
            inside.SetResourceReference(StyleProperty, "RodaWindowContainer");
            Content = new Grid { Children = { frame, inside } };
            MouseLeftButtonDown += (s, e) => { if (e.ButtonState == MouseButtonState.Pressed) DragMove(); };

            _tick.Tick += (s, e) => Say();
            string ring = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.Windows), "Media", "Ring01.wav");
            if (call.Incoming && !_model.Rests(call.AccountId) && File.Exists(ring))
            {
                _ring = new SoundPlayer(ring);
                _ring.PlayLooping();
            }
            FindCameras();
            if (!call.Incoming) Connect(call.Video);
        }

        private Button Button(string english, Action click)
        {
            var button = new Button { Content = Text(english), Margin = new Thickness(6, 0, 0, 0), Padding = new Thickness(12, 3, 12, 3), MinWidth = 0 };
            button.SetResourceReference(StyleProperty, "RodaButtonStyle");
            button.Click += (s, e) => click();
            return button;
        }

        private static Button Glyph(string english, string shape, Action click)
        {
            var button = new Button { Content = SomeWindow.Mark(shape), Width = 34, Height = 24 };
            button.SetResourceReference(StyleProperty, "RodaIconButton");
            button.Click += (s, e) => click();
            SomeWindow.Called(button, english);
            return button;
        }

        private async void FindCameras()
        {
            _cameras = await Camera.Names();
            if (_camera == null && _media != null && _call.Video && !_call.Incoming && _call.State != "ended") ToggleCamera();   // the call began before they were known
            Say();
        }

        private void Answer(bool camera)
        {
            _ring?.Stop();
            Topmost = false;
            if (Connect(camera)) _model.Answer();
        }

        /// <summary>The microphone and the camera are not touched before you call or answer.</summary>
        private bool Connect(bool camera)
        {
            try
            {
                _media = new CallMedia(_call.Port, _call.Key, (wide, high, pixels) => Dispatcher.BeginInvoke(DispatcherPriority.Render, () => ShowTheirs(wide, high, pixels)));
            }
            catch (Exception e) when (e is System.Net.Sockets.SocketException or IOException)
            {
                ShellLogger.Warning($"Garrio call: the engine's line is gone: {e.Message}");   // it ended this moment; its event follows
                return false;
            }
            var media = _media;
            _microphone = Microphone.Open(sound => { if (!_muted) media.Send('A', sound); });
            if (camera && _cameras.Count > 0) StartCamera();
            return true;
        }

        private void Mute(bool on)
        {
            _muted = on;
            _model.MuteCall(on);
            Say();
        }

        private void ToggleCamera()
        {
            bool on = _camera == null;
            if (on) StartCamera();
            else StopCamera();
            if (_call.State == "active") _model.CallCamera(on);
            Say();
        }

        private void StartCamera()
        {
            _note = null;
            var picture = new WriteableBitmap(Camera.Width, Camera.Height, 96, 96, PixelFormats.Bgr32, null);
            _mine.Source = picture;
            var media = _media;
            Camera camera = null;
            camera = new Camera(_cameras[_which % _cameras.Count],
                pixels => Dispatcher.Invoke(() =>
                {
                    picture.WritePixels(new Int32Rect(0, 0, Camera.Width, Camera.Height), pixels, Camera.Width * 4, 0);
                    if (_cameraShows || _camera != camera) return;
                    _cameraShows = true;
                    _mineFrame.Visibility = Visibility.Visible;
                    Say();
                }),
                unit => { if (_sendPicture) media.Send('V', unit); },
                () => Dispatcher.BeginInvoke(() =>
                {
                    if (_camera != camera) return;
                    StopCamera();
                    if (_call.State == "active") _model.CallCamera(false);
                    _note = "The camera could not be used. Another program may have it, or Windows does not allow it.";
                    Say();
                }));
            _camera = camera;
        }

        private void StopCamera()
        {
            _camera?.Dispose();
            _camera = null;
            _cameraShows = false;
            _mineFrame.Visibility = Visibility.Collapsed;
        }

        // The rows come bottom first
        private void ShowTheirs(int wide, int high, byte[] pixels)
        {
            if (_call.State == "ended" || !_call.TheirCamera) return;
            if (_theirs.Source is not WriteableBitmap picture || picture.PixelWidth != wide || picture.PixelHeight != high)
                _theirs.Source = picture = new WriteableBitmap(wide, high, 96, 96, PixelFormats.Bgr32, null);
            picture.Lock();
            for (int row = 0; row < high; row++)
                System.Runtime.InteropServices.Marshal.Copy(pixels, (high - 1 - row) * wide * 4, picture.BackBuffer + row * picture.BackBufferStride, wide * 4);
            picture.AddDirtyRect(new Int32Rect(0, 0, wide, high));
            picture.Unlock();
        }

        private void Update(SomeRoomModel.Call call)
        {
            _call = call;
            if (call.State == "active" && _since == null)
            {
                _since = DateTime.UtcNow;
                _tick.Start();
                if (call.Video && _camera == null) _model.CallCamera(false);
            }
            if (_askedVideo && !call.IAskVideo && !call.MyCamera)
            {
                StopCamera();
                _note = "They kept it a voice call.";
            }
            _askedVideo = call.IAskVideo;
            _sendPicture = call.State == "active" && call.MyCamera;
            if (!call.TheirCamera) _theirs.Source = null;   // else its last picture stands still when they turn it on again
            _theirs.LayoutTransform = new RotateTransform(90 * call.TheirTurn);
            if (call.State == "ended") Over();
            Say();
        }

        private void Over()
        {
            _ring?.Stop();
            StopMedia();
            _tick.Stop();
            var linger = new DispatcherTimer { Interval = TimeSpan.FromSeconds(2.5) };
            linger.Tick += (s, e) => { linger.Stop(); Close(); };
            linger.Start();
        }

        private void StopMedia()
        {
            StopCamera();
            _microphone?.Dispose();
            _media?.Dispose();
            (_microphone, _media) = (null, null);
        }

        private void Say()
        {
            bool over = _call.State == "ended", rings = _call.State == "ringing" && _call.Incoming && _media == null && !over;
            bool talks = !over && !rings;
            string state = _call.State switch
            {
                "ringing" => rings ? (_call.Video ? "Incoming video call" : "Incoming voice call") : _call.Incoming ? "Connecting..." : "Calling...",
                "connecting" => "Connecting...",
                "active" => null,
                _ => _call.Reason switch
                {
                    "declined" => "Declined",
                    "timeout" => "No answer",
                    "busy" => "Busy",
                    "failed" => "The call failed",
                    _ => "The call is over"
                }
            };
            string said = state == null ? VideoView.Clock((DateTime.UtcNow - _since.Value).TotalSeconds) : Text(state);
            string more = over ? null : _call.TheyAskVideo && _camera == null ? "They want to turn on video." : _call.IAskVideo ? "Asking them for video..." : _note ?? (!talks ? null
                : _microphone == null ? "They cannot hear you: Windows gives no microphone."
                : _camera != null && !_cameraShows ? "Your camera is starting..."
                : _muted ? "They cannot hear you: you are muted."
                : _call.Video && _camera == null ? "Your camera is off." : null);
            _words.Text = more == null ? said : said + "   " + Text(more);
            _words.ToolTip = _words.Text;

            void Show(UIElement part, bool on) => part.Visibility = on ? Visibility.Visible : Visibility.Collapsed;
            Show(_answer, rings);
            Show(_answerCamera, rings && _call.Video && _cameras.Count > 0);
            Show(_sound, talks && _microphone != null);
            Show(_cameraButton, talks && _cameras.Count > 0);
            Show(_otherCamera, talks && _camera != null && _cameras.Count > 1);
            Show(_end, !over);
            _sound.Content = Text(_muted ? "Unmute" : "Mute");
            _cameraButton.Content = Text(_camera == null ? "Turn camera on" : "Turn camera off");
            _end.Content = Text(rings ? "Decline" : "Hang up");
            bool seen = _call.TheirCamera && !over;
            Show(_theirs, seen);
            Show(_who, !seen);
        }

        protected override void OnClosed(EventArgs e)
        {
            if (_call.State != "ended") _model.HangUp();
            _ring?.Dispose();
            _tick.Stop();
            StopMedia();
            base.OnClosed(e);
        }
    }
}
