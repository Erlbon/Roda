// Roda addition (29 Dec 2026, 4416A). Licensed under the Apache License 2.0, like the rest of this tree.
// The microphone in the menu bar. Everything it does goes through SpeechService, so all menu bars share one Enuntio. It is
// hidden until the Spoke is on this PC, and amber while the microphone listens.

using Roda.Common;
using Roda.Common.Localization;
using System;
using System.Linq;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Shapes;

namespace Roda.MenuBarExtensions
{
    public partial class SpeechMenu : UserControl
    {
        private readonly Path _sign = new Path { Data = Geometry.Parse(StatusIcons.MicrophonePath(muted: false)), StrokeThickness = 1.6, StrokeLineJoin = PenLineJoin.Round, Width = 24, Height = 24, Stretch = Stretch.None };

        public SpeechMenu()
        {
            InitializeComponent();
            MicrophoneItem.Header = new Viewbox { Width = 22, Height = 22, Child = _sign };
            MicrophoneItem.Items.Insert(0, FlyoutTitleStrip.AsMenuItem(StatusIcons.MicrophonePath(muted: false), "Speech"));
            PanelColumn.Follow(MicrophoneItem);
            Loaded += (s, e) => { SpeechService.Changed += ShowState; ShowState(); };
            Unloaded += (s, e) => SpeechService.Changed -= ShowState;
            ShowState();
        }

        private void ShowState()
        {
            Visibility = SpeechService.There ? Visibility.Visible : Visibility.Collapsed;
            string sign = AutoTranslate.Text(SpeechService.Speaking ? "The microphone is on" : "Speak, or have text read aloud");
            MicrophoneItem.ToolTip = sign;
            AutomationProperties.SetName(MicrophoneItem, sign);
            _sign.SetResourceReference(Shape.StrokeProperty, SpeechService.Speaking ? "RodaIconAmber" : "RodaIconInk");
            SpeakItem.Header = AutoTranslate.Text(SpeechService.Speaking ? "Stop speaking" : "Speak now");
            SpeakItem.InputGestureText = SpeechService.Speaking ? "" : AutoTranslate.Text("hold Win+H");
            ReadItem.Header = AutoTranslate.Text(SpeechService.Reading ? "Stop reading" : "Read the marked text");
        }

        private void MicrophoneItem_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            if (e.OriginalSource != MicrophoneItem) return;
            ItemCollection lines = MicrophoneItem.Items;
            while (lines[lines.IndexOf(LanguagesStart) + 1] != LanguagesEnd) lines.RemoveAt(lines.IndexOf(LanguagesStart) + 1);
            CaptionsItem.Visibility = SpeechService.CanCaption ? Visibility.Visible : Visibility.Collapsed;
            CaptionsItem.Items.Clear();
            CaptionsItem.Items.Add(Choice(AutoTranslate.Text("Off"), SpeechService.Captions == null, () => SpeechService.Caption(null)));
            foreach (var (id, name) in new[] { (SpeechService.Norwegian, "Norwegian"), (SpeechService.English, "English") })
            {
                lines.Insert(lines.IndexOf(LanguagesEnd), Choice(AutoTranslate.Text(name), id == SpeechService.Language, () => SpeechService.Language = id));
                CaptionsItem.Items.Add(Choice(AutoTranslate.Text(name), id == SpeechService.Captions, () => SpeechService.Caption(id)));
            }
            VoiceItem.Items.Clear();
            foreach (var (id, name) in SpeechService.Voices)
                VoiceItem.Items.Add(Choice(name, id == SpeechService.Voice, () => SpeechService.Voice = id));
            VoiceItem.Header = string.Format(AutoTranslate.Text("Voice: {0}"), SpeechService.Voices.First(v => v.Id == SpeechService.Voice).Name);
        }

        private MenuItem Choice(string name, bool chosen, Action choose)
        {
            var line = new MenuItem { Header = name, IsCheckable = true, IsChecked = chosen, Style = (Style)FindResource(typeof(MenuItem)) };
            AutoTranslate.SetKeep(line, true);
            line.OnTick(choose);
            return line;
        }

        private void Speak_Click(object sender, RoutedEventArgs e) => SpeechService.SpeakOrWrite();

        private void Read_Click(object sender, RoutedEventArgs e) => SpeechService.ReadOrStop();
    }
}
