using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Microsoft.Win32;
using Xunit;
// Spoke.Vigil.Core has a namespace "Registry" that hides the class (see Roda.ActionCentre.csproj)
using WinRegistry = Microsoft.Win32.Registry;

namespace Roda.ActionCentre.Tests
{
    public class ToastMirrorTests
    {
        private static readonly DateTime Noon = new DateTime(2026, 12, 25, 12, 0, 0);

        private static ToastInfo T(uint id, string app = "Chat", string title = "Anna", string body = "Lunch?", int daysAgo = 0) =>
            new ToastInfo { Id = id, AppId = app + "!App", App = app, Title = title, Body = body, Time = Noon.AddDays(-daysAgo) };

        [Fact]
        public void ClaudeToasts_areOneAlertPerDay_stampedWithWindowsTime()
        {
            ToastMirror m = Make();
            ToastInfo[] all = { T(1, "Claude", "old", daysAgo: 1), T(2, "Claude", "new a"), T(3, "Claude", "new b") };
            m.Sync(all);

            Assert.Equal(new[] { Noon, Noon.AddDays(-1) }, _center.Active.Select(a => a.Created).ToArray());
            Assert.Equal("Claude: 2 sessions", _center.Active[0].Title);
            Assert.Contains("12:00  new a", _center.Active[0].Message);

            _center.Dismiss(_center.Active[0].Id);   // today's card only: yesterday's stays, in Windows too
            Assert.Equal(new uint[] { 2, 3 }, _removed.OrderBy(i => i));
            Assert.Equal("old", _center.Active.Single().Title);
        }

        private readonly AlertCenter _center = new AlertCenter();
        private readonly List<uint> _removed = new List<uint>();
        private readonly List<string> _opened = new List<string>();
        private string _leaveOut = "", _urgent = "";

        private ToastMirror Make() => new ToastMirror(_center, () => _leaveOut, () => _urgent, _removed.Add, _opened.Add);

        [Fact]
        public void NewToast_becomesAnAlert_andGoneFromWindows_leavesThePanel()
        {
            ToastMirror m = Make();
            m.Sync(new[] { T(1) });
            Assert.Single(_center.Active);
            Assert.Equal("Anna", _center.Active[0].Title);

            m.Sync(new ToastInfo[0]);
            Assert.Empty(_center.Active);
            Assert.Empty(_removed);   // Windows dropped it itself: nothing to remove
        }

        [Fact]
        public void AListedToast_isReadOnce_andOneThatFailedIsTriedAgain()
        {
            var known = new Dictionary<uint, ToastInfo>();
            var asked = new List<uint>();
            bool twoFails = true;
            uint[] Shown(params uint[] listed) => ToastMirror.ReadNew(known, listed, id => id, id =>
            {
                asked.Add(id);
                return id == 2 && twoFails ? null : T(id);
            }).Select(t => t.Id).ToArray();

            Assert.Equal(new uint[] { 1 }, Shown(1, 2));
            twoFails = false;
            Assert.Equal(new uint[] { 1, 2 }, Shown(1, 2));
            Assert.Equal(new uint[] { 2 }, Shown(2));
            Assert.Equal(new uint[] { 1, 2, 2 }, asked);
            Assert.Equal(new uint[] { 2 }, known.Keys);   // what left Windows' list is not kept
        }

        [Fact]
        public void TheList_isAskedFor_whenWindowsWroteToItsStore()
        {
            DateTime written = Noon, read = Noon.AddSeconds(10);
            Assert.False(ToastMirror.MustRead(written, written, read, read.AddSeconds(2)));
            Assert.True(ToastMirror.MustRead(read.AddSeconds(1), written, read, read.AddSeconds(2)));
            Assert.True(ToastMirror.MustRead(written, written, Noon.AddSeconds(1), Noon.AddSeconds(3)));   // just written: once more
            Assert.True(ToastMirror.MustRead(written, written, read, read.AddMinutes(10)));
            DateTime none = File.GetLastWriteTimeUtc(Path.Combine(Path.GetTempPath(), Guid.NewGuid().ToString()));
            Assert.True(ToastMirror.MustRead(none, none, read, read.AddSeconds(2)));
        }

        [Fact]
        public void ToastsOfOneApp_shareAGroup_otherAppsDoNot()
        {
            ToastMirror m = Make();
            m.Sync(new[] { T(1, "Outlook"), T(2, "Outlook"), T(3, "Teams") });
            Assert.Equal(new[] { "Outlook", "Outlook", "Teams" }, _center.Active.Select(a => a.Group).OrderBy(g => g).ToArray());
        }

        [Fact]
        public void DismissedInThePanel_isRemovedFromWindows_andNotPostedAgainWhileWindowsKeepsIt()
        {
            ToastMirror m = Make();
            m.Sync(new[] { T(1) });
            _center.Dismiss(_center.Active[0].Id);
            Assert.Equal(new uint[] { 1 }, _removed);

            m.Sync(new[] { T(1) });   // Windows has not dropped it yet
            Assert.Empty(_center.Active);
        }

        [Fact]
        public void ToastsWaitingAtStart_areListedButNeverToasted_laterOnesAre()
        {
            _center.SetFullAlert(true);
            var toasted = new List<Alert>();
            _center.ToastRequested += toasted.Add;
            ToastMirror m = Make();

            m.Sync(new[] { T(1), T(2) });
            Assert.Equal(2, _center.Active.Count);
            Assert.Empty(toasted);

            m.Sync(new[] { T(1), T(2), T(3) });
            Assert.Single(toasted);
        }

        [Fact]
        public void LeftOutApps_areNotMirrored_urgentAppsAreUrgent()
        {
            _leaveOut = "Windows Security, other";
            _urgent = "Calendar";
            ToastMirror m = Make();
            m.Sync(new[] { T(1, app: "Windows Security"), T(2, app: "Calendar"), T(3, app: "Chat") });

            Assert.Equal(2, _center.Active.Count);
            Assert.Equal(AlertUrgency.Urgent, _center.Active.First(a => a.Source == "Calendar").Urgency);
            Assert.Equal(AlertUrgency.Normal, _center.Active.First(a => a.Source == "Chat").Urgency);
        }

        [Fact]
        public void OpenButton_startsTheSendingApp_andDismissesTheAlert()
        {
            ToastMirror m = Make();
            m.Sync(new[] { T(1, app: "Chat") });
            _center.RunAction(_center.Active[0].Id);
            Assert.Equal(new[] { "Chat!App" }, _opened);
            Assert.Equal(new uint[] { 1 }, _removed);
        }

        [Fact]
        public void ToastsFromUnknownPrograms_areShownOneByOne_withNothingToOpen()
        {
            ToastMirror m = Make();
            m.Sync(new[] { T(1), new ToastInfo { Id = 2, App = "Unknown program", Title = "Backup" }, new ToastInfo { Id = 3, App = "Unknown program", Title = "Update" } });

            List<Alert> unknown = _center.Active.Where(a => a.Source == "Unknown program").ToList();
            Assert.Equal(3, _center.Active.Count);
            Assert.Equal(new[] { "Backup", "Update" }, unknown.Select(a => a.Title).OrderBy(t => t).ToArray());
            Assert.All(unknown, a => Assert.Null(a.Act));

            _center.DismissBundle(unknown[0].Id);
            Assert.Single(_removed);
        }

        [Fact]
        public void ClaudeToasts_areOneAlert_otherAppsStayIndividual()
        {
            ToastMirror m = Make();
            m.Sync(new[] { T(1, "Claude", "Disk C cleanup"), T(2, "Claude", "Roda layout"), T(3, "Chat") });

            Assert.Equal(2, _center.Active.Count);
            Alert group = _center.Active.Single(a => a.Source == "Claude");
            Assert.Equal("Claude: 2 sessions", group.Title);
            Assert.Contains("Disk C cleanup", group.Message);

            m.Sync(new[] { T(1, "Claude", "Disk C cleanup"), T(2, "Claude", "Roda layout"), T(4, "Claude", "microG"), T(3, "Chat") });
            Assert.Equal("Claude: 3 sessions", _center.Active.Single(a => a.Source == "Claude").Title);
        }

        [Fact]
        public void DismissingTheClaudeAlert_removesEveryClaudeToastFromWindows()
        {
            ToastMirror m = Make();
            m.Sync(new[] { T(1, "Claude"), T(2, "Claude") });
            _center.Dismiss(_center.Active.Single().Id);

            Assert.Equal(new uint[] { 1, 2 }, _removed.OrderBy(i => i));
            m.Sync(new[] { T(1, "Claude"), T(2, "Claude") });   // Windows has not dropped them yet
            Assert.Empty(_center.Active);
        }
    }

    public class ToastBannersAndHistoryTests : IDisposable
    {
        private readonly string _root = @"Software\RodaToastTests\" + Guid.NewGuid().ToString("N");
        private readonly string _dir = Path.Combine(Path.GetTempPath(), "roda-toast-" + Guid.NewGuid().ToString("N"));

        public void Dispose()
        {
            WinRegistry.CurrentUser.DeleteSubKeyTree(_root, throwOnMissingSubKey: false);
            if (Directory.Exists(_dir)) Directory.Delete(_dir, true);
        }

        private int? Banner(string app)
        {
            using (RegistryKey k = WinRegistry.CurrentUser.OpenSubKey(_root + "\\" + app))
                return k?.GetValue("ShowBanner") as int?;
        }

        [Fact]
        public void Hide_switchesTheBannerOff_andRestoreAllPutsEveryAppBack()
        {
            using (RegistryKey k = WinRegistry.CurrentUser.CreateSubKey(_root + "\\HadOne")) k.SetValue("ShowBanner", 1);
            using (WinRegistry.CurrentUser.CreateSubKey(_root + "\\HadNone")) { }
            using (RegistryKey k = WinRegistry.CurrentUser.CreateSubKey(_root + "\\UserOff")) k.SetValue("ShowBanner", 0);

            var banners = new ToastBanners(_root, Path.Combine(_dir, "state.json"));
            banners.Hide("HadOne");
            banners.Hide("HadNone");
            banners.Hide("UserOff");
            Assert.Equal(0, Banner("HadOne"));
            Assert.Equal(0, Banner("HadNone"));

            // a new run of Roda knows what the last one changed
            var next = new ToastBanners(_root, Path.Combine(_dir, "state.json"));
            Assert.True(next.AnyChanged);   // so a run with the option off knows to put them back (3428)
            next.RestoreAll();
            Assert.False(next.AnyChanged);
            Assert.Equal(1, Banner("HadOne"));
            Assert.Null(Banner("HadNone"));
            Assert.Equal(0, Banner("UserOff"));   // the user's own choice is never touched
        }

        [Fact]
        public void KeptHistory_comesBackAfterARestart()
        {
            string file = Path.Combine(_dir, "history.json");
            var first = new AlertCenter();
            var mirror = new ToastMirror(first, () => "", () => "", id => { }, app => { });
            mirror.Sync(new[] { new ToastInfo { Id = 7, AppId = "Chat!App", App = "Chat", Title = "Anna", Body = "Lunch?" } });
            first.Dismiss(first.Active[0].Id);
            ToastHistoryFile.Save(file, first);

            var second = new AlertCenter();
            ToastHistoryFile.Load(file, second);
            Assert.Single(second.History);
            Assert.Equal("Lunch?", second.History[0].Alert.Message);
            Assert.Equal("Chat", second.History[0].Alert.Source);
        }
    }
}
