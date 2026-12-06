using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.InfoStamp;
using Xunit;

namespace Roda.InfoStamp.Tests
{
    public class PlacementTests
    {
        private static readonly StampRect Area = new StampRect(0, 30, 2560, 1370);   // under a 30 px menu bar, over a 40 px app bar

        [Fact]
        public void Right_middle_keeps_the_margin_and_centres_in_the_work_area()
        {
            StampRect r = StampPlacement.Place(StampSpot.RightMiddle, Area, 300, 200);
            Assert.Equal(2560 - 24 - 300, r.X);
            Assert.Equal(30 + (1370 - 200) / 2.0, r.Y);
        }

        [Fact]
        public void Corners_stay_clear_of_the_bars()
        {
            StampRect top = StampPlacement.Place(StampSpot.TopRight, Area, 300, 200);
            Assert.Equal(54, top.Y);
            StampRect bottom = StampPlacement.Place(StampSpot.BottomLeft, Area, 300, 200);
            Assert.Equal(24, bottom.X);
            Assert.Equal(30 + 1370 - 24 - 200, bottom.Y);
        }

        [Fact]
        public void A_stamp_larger_than_the_screen_starts_at_its_corner()
        {
            StampRect r = StampPlacement.Place(StampSpot.BottomRight, new StampRect(100, 100, 200, 200), 500, 500);
            Assert.Equal(100, r.X);
            Assert.Equal(100, r.Y);
        }

        [Fact]
        public void Auto_takes_the_pictures_own_spot()
        {
            Assert.Equal(StampSpot.RightMiddle, StampPlacement.Resolve(StampSpot.Auto, @"C:\Pictures\Roda_desktop_dark.jpg"));
            Assert.Equal(StampSpot.RightMiddle, StampPlacement.Resolve(StampSpot.Auto, @"C:\Pictures\holiday.jpg"));
            Assert.Equal(StampSpot.TopLeft, StampPlacement.Resolve(StampSpot.TopLeft, @"C:\Pictures\Roda_desktop_dark.jpg"));
        }

        [Fact]
        public void Spot_setting_parses_and_unknown_is_auto()
        {
            Assert.Equal(StampSpot.BottomRight, StampPlacement.ParseSpot("bottomright"));
            Assert.Equal(StampSpot.Auto, StampPlacement.ParseSpot("middle of nowhere"));
            Assert.Equal(StampSpot.Auto, StampPlacement.ParseSpot(null));
            Assert.Equal(StampSpot.Auto, StampPlacement.ParseSpot("42"));
        }

        [Fact]
        public void Main_screen_only_until_screens_are_ticked()
        {
            Assert.True(StampPlacement.ShowOn(@"\\.\DISPLAY2", true, null));
            Assert.False(StampPlacement.ShowOn(@"\\.\DISPLAY1", false, ""));
            var all = new List<(string, bool)> { (@"\\.\DISPLAY1", false), (@"\\.\DISPLAY2", true) };
            string s = StampPlacement.WithScreen(null, all, @"\\.\DISPLAY1", true);
            Assert.Equal(@"\\.\DISPLAY2;\\.\DISPLAY1", s);   // the main screen stays ticked
            Assert.True(StampPlacement.ShowOn(@"\\.\DISPLAY1", false, s));
            s = StampPlacement.WithScreen(s, all, @"\\.\DISPLAY2", false);
            Assert.Equal(@"\\.\DISPLAY1", s);
            Assert.False(StampPlacement.ShowOn(@"\\.\DISPLAY2", true, s));
        }
    }

    public class RedWatchTests
    {
        private static StampRow R(string key, StampLevel l, string label = "L") => new StampRow(key, label, "v", l);

        [Fact]
        public void A_red_kind_alerts_once_and_again_after_it_cleared()
        {
            var w = new RedWatch();
            Assert.Single(w.NewlyRed(new[] { R("network", StampLevel.Bad) }));
            Assert.Empty(w.NewlyRed(new[] { R("network", StampLevel.Bad) }));
            Assert.Empty(w.NewlyRed(new[] { R("network", StampLevel.Normal) }));
            Assert.Single(w.NewlyRed(new[] { R("network", StampLevel.Bad) }));
        }

        [Fact]
        public void Several_red_lines_of_one_kind_give_one_alert_and_yellow_none()
        {
            var w = new RedWatch();
            List<StampRow> fresh = w.NewlyRed(new[] { R("drivehealth", StampLevel.Bad), R("drivehealth", StampLevel.Bad, ""), R("disks", StampLevel.Warn) });
            Assert.Single(fresh);
            Assert.Equal("stamp:drivehealth", RedWatch.AlertKey(fresh[0]));
        }

        [Fact]
        public void Alert_title_uses_the_kinds_name_when_the_line_has_no_label()
        {
            Assert.Equal("Drive health (W11PPI): v", RedWatch.AlertTitle(R("drivehealth", StampLevel.Bad, "")));
            Assert.Equal("Network: NO NETWORK", RedWatch.AlertTitle(new StampRow("network", "Network", "NO NETWORK", StampLevel.Bad)));
        }
    }

    public class HandoverTests
    {
        [Fact]
        public void Marker_is_written_and_removed_in_the_users_own_folder()
        {
            string root = Path.Combine(Path.GetTempPath(), "roda-infostamp-tests-" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = W11ppiHandover.MarkerPath(root);
                Assert.Equal(Path.Combine(root, "Roda", "info-stamp.json"), path);
                Assert.True(W11ppiHandover.WriteMarker(path, 1234, "Roda", new DateTime(2026, 12, 6, 21, 0, 0)));
                string text = File.ReadAllText(path);
                Assert.Contains("\"pid\":1234", text);
                Assert.Contains("\"process\":\"Roda\"", text);
                W11ppiHandover.RemoveMarker(path);
                Assert.False(File.Exists(path));
                W11ppiHandover.RemoveMarker(path);   // twice is fine
            }
            finally
            {
                if (Directory.Exists(root)) Directory.Delete(root, true);
            }
        }

        [Fact]
        public void State_from_task_and_script()
        {
            Assert.Equal(PanelState.None, W11ppiHandover.StateOf(false, false, false));
            Assert.Equal(PanelState.Off, W11ppiHandover.StateOf(true, false, true));
            Assert.Equal(PanelState.StepsAside, W11ppiHandover.StateOf(true, true, true));
            Assert.Equal(PanelState.RunsOld, W11ppiHandover.StateOf(true, true, false));
        }

        [Fact]
        public void Script_knows_Roda_by_the_files_name()
        {
            Assert.True(W11ppiHandover.ScriptKnowsRoda("... Join-Path $env:LOCALAPPDATA 'Roda\\info-stamp.json' ..."));
            Assert.False(W11ppiHandover.ScriptKnowsRoda("Show-Info.ps1 - draws a panel of machine facts"));
            Assert.False(W11ppiHandover.ScriptKnowsRoda(null));
        }

        [Fact]
        public void Panel_picture_is_W11PPIs_info_png_only()
        {
            string cache = @"C:\Users\x\AppData\Local\W11PPI";
            Assert.True(W11ppiHandover.IsPanelPicture(@"C:\Users\x\AppData\Local\W11PPI\info-20261206204429.png", cache));
            Assert.False(W11ppiHandover.IsPanelPicture(@"C:\Users\x\AppData\Local\W11PPI\base.jpg", cache));
            Assert.False(W11ppiHandover.IsPanelPicture(@"C:\Temp\info-1.png", cache));
            Assert.False(W11ppiHandover.IsPanelPicture(null, cache));
        }

        [Fact]
        public void On_by_default_only_where_W11PPIs_panel_ran_and_never_in_the_PE()
        {
            Assert.True(W11ppiHandover.DefaultOn(false, PanelState.RunsOld));
            Assert.True(W11ppiHandover.DefaultOn(false, PanelState.StepsAside));
            Assert.False(W11ppiHandover.DefaultOn(false, PanelState.None));
            Assert.False(W11ppiHandover.DefaultOn(false, PanelState.Off));
            Assert.False(W11ppiHandover.DefaultOn(true, PanelState.RunsOld));
        }

        [Fact]
        public void Task_switch_arguments()
        {
            Assert.Equal("/Change /TN \"W11PPI-InfoOverlay\" /DISABLE", W11ppiHandover.TaskSwitchArguments(false));
            Assert.Equal("/Change /TN \"W11PPI-InfoOverlay\" /ENABLE", W11ppiHandover.TaskSwitchArguments(true));
        }
    }
}
