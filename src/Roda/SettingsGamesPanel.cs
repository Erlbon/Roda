using System.IO;
using System.Windows;
using System.Windows.Controls;
using Roda.Common;
#if !RODAPE
using Roda.FeatureDesktops;
#endif

namespace Roda
{
    // Roda addition (17 Dec 2026, ROADMAP 3ao, 3380A 3381C 3382A 3385A): the "Games" page of Roda Settings, with the group
    // "Music for older games": which synth plays ScummVM games' General MIDI music, the SoundFont, and the folder for the
    // person's own MT-32 ROM files. Roda writes the choice into its own ScummVM settings file each time a game starts
    // (FeatureDesktopHost.Consoles.cs). The page shows only once the ScummVM or the DOSBox Staging part is on the PC. Desktop build only.
    public partial class SettingsUI
    {
        private void loadGames()
        {
#if RODAPE
            TabGames.Visibility = Visibility.Collapsed;
#else
            buildGames();
            Activated += (s, e) => buildGames();   // the ROM files may have been copied in meanwhile
#endif
        }

#if !RODAPE
        private void buildGames()
        {
            TabGames.Visibility = FeatureDesktopHost.ScummVmThere || FeatureDesktopHost.DosBoxThere ? Visibility.Visible : Visibility.Collapsed;
            Settings settings = Settings.Instance;
            pnlGames.Children.Clear();
            pnlGames.Children.Add(new TextBlock { Text = "Music for older games", Style = GroupHeader });
            pnlGames.Children.Add(Note("How ScummVM games play their music. Roda writes it into its own ScummVM settings file each time a game starts."));

            var synth = new ComboBox { Width = 260, Margin = new Thickness(0, 2, 0, 2) };
            synth.Items.Add("FluidSynth, built into ScummVM");
            synth.Items.Add("Windows' own synth");
            synth.SelectedIndex = settings.GamesFluidSynth ? 0 : 1;
            synth.SelectionChanged += (s, e) => { settings.GamesFluidSynth = synth.SelectedIndex == 0; Dispatcher.BeginInvoke(new System.Action(buildGames)); };
            pnlGames.Children.Add(GamesRow("General MIDI", synth));

            string font = settings.GamesSoundFont;
            bool own = font.Length > 0;
            bool generalUser = FeatureDesktopHost.GeneralUserSoundFont != null;   // 3381C: used when no file of one's own is chosen
            string standard = generalUser ? "GeneralUser GS, from the Spokes page" : "The one inside ScummVM";
            var fontLine = new StackPanel { Orientation = Orientation.Horizontal, IsEnabled = settings.GamesFluidSynth };
            fontLine.Children.Add(new TextBlock
            {
                Text = !own ? standard : File.Exists(font) ? Path.GetFileName(font) : Path.GetFileName(font) + (generalUser ? " (not found: GeneralUser GS plays)" : " (not found: the one inside ScummVM plays)"),
                ToolTip = own ? font : null, VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0),
            });
            fontLine.Children.Add(SmallButton("Choose file...", (s, e) =>
            {
                using var dlg = new System.Windows.Forms.OpenFileDialog { Filter = "SoundFont files|*.sf2;*.sf3|All files|*.*" };
                if (own) dlg.InitialDirectory = Path.GetDirectoryName(font);
                if (dlg.ShowDialog() != System.Windows.Forms.DialogResult.OK) return;
                settings.GamesSoundFont = dlg.FileName;
                buildGames();
            }));
            if (own) fontLine.Children.Add(SmallButton(generalUser ? "Use GeneralUser GS" : "Use the one inside ScummVM", (s, e) => { settings.GamesSoundFont = ""; buildGames(); }));
            else if (!generalUser) fontLine.Children.Add(SmallButton("Get GeneralUser GS...", (s, e) => FeatureDesktopHost.GetPart?.Invoke(FeatureDesktopHost.GeneralUserPartId)));
            pnlGames.Children.Add(GamesRow("SoundFont", fontLine));
            pnlGames.Children.Add(Note("A SoundFont is a file of instrument sounds (.sf2 or .sf3) that FluidSynth plays from; a better one gives better music.", 125));

            bool found = FeatureDesktopHost.Mt32RomsFound;
            var romLine = new StackPanel { Orientation = Orientation.Horizontal };
            romLine.Children.Add(new TextBlock { Text = found ? "Found" : "Not found", VerticalAlignment = VerticalAlignment.Center, Margin = new Thickness(0, 0, 6, 0) });
            romLine.Children.Add(SmallButton("Open the folder", (s, e) =>
            {
                Directory.CreateDirectory(FeatureDesktopHost.Mt32RomsFolder);
                _commandService.InvokeCommand("OpenLocationInWindow", ("Path", FeatureDesktopHost.Mt32RomsFolder));
            }));
            pnlGames.Children.Add(GamesRow("MT-32 ROMs", romLine));
            pnlGames.Children.Add(Note("Games written for the Roland MT-32 sound right only with its own ROM files, copied from a unit you own. The files are MT32_CONTROL.ROM and MT32_PCM.ROM, or CM32L_CONTROL.ROM and CM32L_PCM.ROM. Roda never downloads them. When they are in the folder, those games use ScummVM's MT-32 emulator. The other games use the synth above.", 125));
            if (FeatureDesktopHost.DosBoxThere)
                pnlGames.Children.Add(Note("DOS games play General MIDI with the same SoundFont, through DOSBox Staging. DOSBox cannot read the SoundFont inside ScummVM. Until GeneralUser GS or a file of your own is there, DOS games use Windows' synth. To switch a DOS game to MT-32, use the game's own menu in the Games room.", 125));
        }

        private static StackPanel GamesRow(string label, UIElement content)
        {
            var row = new StackPanel { Orientation = Orientation.Horizontal, Margin = new Thickness(5, 4, 5, 0) };
            row.Children.Add(new TextBlock { Text = label, Width = 120, VerticalAlignment = VerticalAlignment.Center });
            row.Children.Add(content);
            return row;
        }
#endif
    }
}
