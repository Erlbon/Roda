using System;
using System.IO;
using System.Linq;
using Roda.ActionCentre;
using Roda.Common.Localization;
using Roda.Places;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public class VigilTests
    {
        [Fact]
        public void StartupDiff_seeds_baseline_without_alerting_then_flags_new_entries_once()
        {
            var diff = new StartupDiff();
            var baseline = new[]
            {
                new StartupEntry { Key = "HKCU\\Run:One=a.exe", Name = "One", Command = "a.exe" },
            };

            Assert.Empty(diff.FindNew(baseline));
            Assert.True(diff.IsSeeded);

            var second = new[]
            {
                new StartupEntry { Key = "HKCU\\Run:One=a.exe", Name = "One", Command = "a.exe" },
                new StartupEntry { Key = "HKCU\\Run:Two=b.exe", Name = "Two", Command = "b.exe" },
            };
            var added = diff.FindNew(second);
            Assert.Single(added);
            Assert.Equal("Two", added[0].Name);

            // Seeing the same entry again does not re-alert.
            Assert.Empty(diff.FindNew(second));
        }

        [Fact]
        public void An_entry_switched_off_in_Task_Manager_counts_as_new_only_when_it_is_switched_on()
        {
            string sub = @"Software\RodaTest-" + Guid.NewGuid().ToString("N");
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            File.WriteAllText(Path.Combine(dir, "helper.lnk"), "x");
            try
            {
                using var user = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(sub + @"\user");
                using var machine = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(sub + @"\machine");
                using var run = user.CreateSubKey(StartupSnapshot.RunSubKey);
                run.SetValue("Helper", "h.exe");
                const string approved = @"Software\Microsoft\Windows\CurrentVersion\Explorer\StartupApproved\";
                using var runList = user.CreateSubKey(approved + "Run");
                using var folderList = user.CreateSubKey(approved + "StartupFolder");
                void Switch(byte first)
                {
                    runList.SetValue("Helper", new byte[] { first, 0, 0, 0 }, Microsoft.Win32.RegistryValueKind.Binary);
                    folderList.SetValue("helper.lnk", new byte[] { first, 0, 0, 0 }, Microsoft.Win32.RegistryValueKind.Binary);
                }
                var diff = new StartupDiff();

                Switch(3);
                Assert.Empty(diff.FindNew(StartupSnapshot.Read(user, machine, dir, null)));

                Switch(2);
                Assert.Equal(2, diff.FindNew(StartupSnapshot.Read(user, machine, dir, null)).Count);
            }
            finally
            {
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(sub, false);
                Directory.Delete(dir, true);
            }
        }

        [Theory]
        [InlineData("\"C:\\Program Files\\App\\app.exe\" --minimized", "C:\\Program Files\\App\\app.exe")]
        [InlineData("C:\\Tools\\helper.exe /tray", "C:\\Tools\\helper.exe")]
        [InlineData("notepad.exe", "notepad.exe")]
        public void StartupDiff_extracts_executable_path(string command, string expected)
        {
            Assert.Equal(expected, StartupDiff.ExtractExecutablePath(command));
        }

        [Fact]
        public void A_clean_and_a_flagged_report_become_alerts()
        {
            var ok = Assert.Single(VigilRunnerBridge.ToAlerts(Report()));
            Assert.Equal(AlertColour.Green, ok.Colour);
            Assert.Equal("This PC looks fine", ok.Title);

            var alerts = VigilRunnerBridge.ToAlerts(Report(
                new Finding("av.none", "Virus protection", Mark.LookAtThis, "No AV", "Turn on Windows Security", null),
                new Finding("disk.c", "Storage space", Mark.Suspicious, "C: is almost full", "3 GB free", "C:\\")));
            Assert.Equal(3, alerts.Count);
            Assert.Equal(AlertColour.Red, alerts[0].Colour);
            Assert.Contains("1 suspicious", alerts[0].Title);
            Assert.Equal("C: is almost full", alerts[1].Title);      // the suspicious one first
            Assert.Equal(AlertColour.Yellow, alerts[2].Colour);

            // two findings of one check must both stay in the panel
            var roots = VigilRunnerBridge.ToAlerts(Report(
                new Finding("cert.added-root", "Certificates", Mark.LookAtThis, "Root A", "why", "path\\A"),
                new Finding("cert.added-root", "Certificates", Mark.LookAtThis, "Root B", "why", "path\\B")));
            Assert.Equal(3, roots.Select(a => a.Key).Distinct().Count());
        }

        // ---- the Startup list (3220A-3226A) ----

        [Fact]
        public void Startup_items_are_one_line_with_a_button_but_a_suspicious_one_stands_alone()
        {
            Finding Startup(string name, Mark mark) =>
                new Finding("startup:run:" + name, "Startup", mark, name + " starts by itself", "why", "Run: x.exe");

            var alerts = VigilRunnerBridge.ToAlerts(Report(Startup("a", Mark.LookAtThis), Startup("b", Mark.LookAtThis), Startup("c", Mark.Suspicious)));
            var line = Assert.Single(alerts, a => a.Key == "vigil:startup");
            Assert.Equal("Startup: 2 to look at", line.Title);
            Assert.Equal("Open the list", line.ActionText);
            Assert.Contains(alerts, a => a.Title == "c starts by itself");
            Assert.DoesNotContain(alerts, a => a.Title == "a starts by itself");

            var onlyStartup = VigilRunnerBridge.ToAlerts(Report(Startup("a", Mark.LookAtThis)));
            Assert.Equal(AlertColour.Yellow, onlyStartup[0].Colour);   // not "looks fine"
        }

        [Fact]
        public void Boot_findings_are_one_line_and_leave_the_five_places_to_the_other_checks()
        {
            var boot = Enumerable.Range(1, 6).Select(i => new Finding("boot:slow:program:" + i, "Boot time", Mark.LookAtThis, "P" + i + " slows down starting Windows", "why", "log"));
            var disk = new Finding("disk.c", "Storage space", Mark.LookAtThis, "C: is almost full", "3 GB free", "C:\\");

            var alerts = VigilRunnerBridge.ToAlerts(Report(boot.Append(disk).ToArray()));

            Assert.Equal(new[] { "Check this PC: 7 items to look at", "C: is almost full", "Boot time: 6 to look at" }, alerts.Select(a => a.Title));
            Assert.Contains("P6 slows down starting Windows", alerts[2].Message);
        }

        [Fact]
        public void A_kept_startup_entry_comes_back_when_its_file_changes()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-keep-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string exe = Path.Combine(dir, "helper.exe");
                File.WriteAllText(exe, "one");
                string where = "Run, your user: " + exe;
                var store = new StartupKeepStore(Path.Combine(dir, "kept.json"), StartupKeepStore.FileFingerprint);
                store.Keep("startup:run:helper", where);

                var again = new StartupKeepStore(Path.Combine(dir, "kept.json"), StartupKeepStore.FileFingerprint);
                Assert.Contains("startup:run:helper", again.KnownIds(new[] { ("startup:run:helper", where) }));

                File.WriteAllText(exe, "something else entirely");
                Assert.Empty(again.KnownIds(new[] { ("startup:run:helper", where) }));
                Assert.True(again.WasKept("startup:run:helper"));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Turn_off_moves_a_startup_file_away_and_Undo_puts_it_back_even_after_a_restart()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "helper.lnk");
                File.WriteAllText(file, "x");
                var item = new StartupListItem { Id = "startup:startup folders:x:helper.lnk", Name = "helper.lnk", OffKind = "startup-file", OffWhere = file };
                string logPath = Path.Combine(dir, "log.json");

                Assert.Null(StartupTurnOff.TurnOff(item, new StartupTurnOffLog(logPath), Path.Combine(dir, "quarantine")));
                Assert.False(File.Exists(file));

                var afterRestart = new StartupTurnOffLog(logPath);
                var done = Assert.Single(afterRestart.Items);
                Assert.Null(StartupTurnOff.Undo(done, afterRestart));
                Assert.True(File.Exists(file));
                Assert.Empty(new StartupTurnOffLog(logPath).Items);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Turn_off_moves_a_browser_add_on_folder_and_file_away_and_Undo_puts_them_back()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            string folder = Path.Combine(dir, "Extensions", "abcid");
            Directory.CreateDirectory(Path.Combine(folder, "1.0"));
            File.WriteAllText(Path.Combine(folder, "1.0", "manifest.json"), "{}");
            string xpi = Path.Combine(dir, "x@y.xpi");
            File.WriteAllText(xpi, "x");
            try
            {
                var log = new StartupTurnOffLog(Path.Combine(dir, "log.json"));
                var ext = new StartupListItem { Id = "e1", Name = "Helper", OffKind = "extension-folder", OffWhere = folder };
                var ff = new StartupListItem { Id = "e2", Name = "Ffx", OffKind = "extension-file", OffWhere = xpi };

                Assert.Null(StartupTurnOff.TurnOff(ext, log, Path.Combine(dir, "quarantine")));
                Assert.Null(StartupTurnOff.TurnOff(ff, log, Path.Combine(dir, "quarantine")));
                Assert.False(Directory.Exists(folder));
                Assert.False(File.Exists(xpi));

                foreach (var done in log.Items.ToList()) Assert.Null(StartupTurnOff.Undo(done, log));
                Assert.True(File.Exists(Path.Combine(folder, "1.0", "manifest.json")));
                Assert.True(File.Exists(xpi));
                Assert.Empty(log.Items);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Turn_off_of_a_browser_add_on_the_browser_holds_open_says_to_close_the_browser_and_logs_nothing()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            string folder = Path.Combine(dir, "Extensions", "abcid");
            Directory.CreateDirectory(folder);
            string held = Path.Combine(folder, "background.js");
            File.WriteAllText(held, "x");
            try
            {
                var log = new StartupTurnOffLog(Path.Combine(dir, "log.json"));
                var ext = new StartupListItem { Id = "e1", Name = "Helper", OffKind = "extension-folder", OffWhere = folder };
                using (new FileStream(held, FileMode.Open, FileAccess.Read, FileShare.None))
                    Assert.Equal(StartupTurnOff.CloseBrowser, StartupTurnOff.TurnOff(ext, log, Path.Combine(dir, "quarantine")));
                Assert.Empty(log.Items);
                Assert.True(Directory.Exists(folder));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Turn_off_switches_the_Windows_proxy_off_and_Undo_brings_the_old_values_back()
        {
            string sub = @"Software\RodaTest-" + Guid.NewGuid().ToString("N");
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(sub))
                {
                    k.SetValue("ProxyEnable", 1, Microsoft.Win32.RegistryValueKind.DWord);
                    k.SetValue("ProxyServer", "10.1.1.1:8080");
                    k.SetValue("AutoConfigURL", "http://10.1.1.1/p.pac");
                }
                var log = new StartupTurnOffLog(Path.Combine(dir, "log.json"));
                var server = new StartupListItem { Id = "p1", Name = "Proxy server", OffKind = "proxy", OffWhere = @"HKCU\" + sub, OffName = "ProxyEnable" };
                var pac = new StartupListItem { Id = "p2", Name = "Proxy script (PAC)", OffKind = "proxy", OffWhere = @"HKCU\" + sub, OffName = "AutoConfigURL" };

                Assert.Null(StartupTurnOff.TurnOff(server, log, dir));
                Assert.Null(StartupTurnOff.TurnOff(pac, log, dir));
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(sub))
                {
                    Assert.Equal(0, k.GetValue("ProxyEnable"));
                    Assert.Equal("10.1.1.1:8080", k.GetValue("ProxyServer"));
                    Assert.Null(k.GetValue("AutoConfigURL"));
                }

                foreach (var done in log.Items.ToList()) Assert.Null(StartupTurnOff.Undo(done, log));
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(sub))
                {
                    Assert.Equal(1, k.GetValue("ProxyEnable"));
                    Assert.Equal("http://10.1.1.1/p.pac", k.GetValue("AutoConfigURL"));
                }
            }
            finally
            {
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(sub, false);
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Turn_off_takes_a_Run_value_out_and_Undo_restores_its_text_and_kind()
        {
            string sub = @"Software\RodaTest-" + Guid.NewGuid().ToString("N");
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                using (var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(sub))
                    k.SetValue("Helper", @"%APPDATA%\h.exe", Microsoft.Win32.RegistryValueKind.ExpandString);
                var item = new StartupListItem { Id = "startup:run:helper", Name = "Helper", OffKind = "run-value", OffWhere = @"HKCU\" + sub, OffName = "Helper" };
                var log = new StartupTurnOffLog(Path.Combine(dir, "log.json"));

                Assert.Null(StartupTurnOff.TurnOff(item, log, dir));
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(sub)) Assert.Null(k.GetValue("Helper"));

                Assert.Null(StartupTurnOff.Undo(log.Items[0], log));
                using (var k = Microsoft.Win32.Registry.CurrentUser.OpenSubKey(sub))
                {
                    Assert.Equal(@"%APPDATA%\h.exe", k.GetValue("Helper", null, Microsoft.Win32.RegistryValueOptions.DoNotExpandEnvironmentNames));
                    Assert.Equal(Microsoft.Win32.RegistryValueKind.ExpandString, k.GetValueKind("Helper"));
                }
            }
            finally
            {
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(sub, false);
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void The_administrator_copy_keeps_what_it_turns_off_in_the_protected_folder_and_Undo_reads_only_that_list()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-admin-test-" + Guid.NewGuid().ToString("N"));
            string everyones = Path.Combine(dir, "StartUp"), place = Path.Combine(dir, "protected");
            Directory.CreateDirectory(everyones);
            Directory.CreateDirectory(place);
            try
            {
                string file = Path.Combine(everyones, "helper.lnk");
                File.WriteAllText(file, "x");
                File.SetAttributes(file, FileAttributes.ReadOnly);
                var item = new StartupListItem { Id = "startup:x", Name = "helper.lnk", OffKind = "startup-file", OffWhere = file };
                var list = new StartupListResult { Items = new System.Collections.Generic.List<StartupListItem> { item } };
                string trouble = null;
                string Run(string action, string id) => StartupAdmin.Run(action, id, () => list, () => place, _ => trouble, everyones).Error;

                Assert.Null(Run("turnoff", "startup:x"));
                Assert.False(File.Exists(file));
                var turned = Assert.Single(StartupTurnOffLog.In(place).Items);
                Assert.Equal(place, Path.GetDirectoryName(turned.Extra));

                Assert.NotNull(Run("undo", "startup:x"));   // the startup entry's own id names no line of the protected list
                Assert.False(File.Exists(file));
                trouble = "writable by somebody";
                Assert.Equal(trouble, Run("undo", turned.Key));
                trouble = null;
                File.WriteAllText(file, "a newer one");
                Assert.Equal(StartupTurnOff.PlaceTaken, Run("undo", turned.Key));
                Assert.Equal("a newer one", File.ReadAllText(file));
                File.Delete(file);
                Assert.Null(Run("undo", turned.Key));
                Assert.Equal("x", File.ReadAllText(file));
                Assert.Empty(StartupTurnOffLog.In(place).Items);
                Assert.False(File.Exists(turned.Extra));
                File.SetAttributes(file, FileAttributes.Normal);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void The_administrator_copy_leaves_files_alone_whose_place_the_users_own_programs_can_name()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-admin-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "x.xpi");
                File.WriteAllText(file, "x");
                foreach (var (kind, instead) in new[] { ("extension-file", StartupTurnOff.SwitchItOffInFirefox), ("startup-file", StartupTurnOff.MoveItYourself) })
                {
                    var item = new StartupListItem { Id = "e", Name = "x", OffKind = kind, OffWhere = file };
                    var list = new StartupListResult { Items = new System.Collections.Generic.List<StartupListItem> { item } };
                    Assert.Equal(instead, StartupAdmin.Run("turnoff", "e", () => list, () => dir, _ => null, Path.Combine(dir, "StartUp")).Error);
                    Assert.True(File.Exists(file));
                }
            }
            finally { Directory.Delete(dir, true); }
        }

        // A file by this name is nowhere on the PC: without the rights, Roda asks for them before it looks.
        [Fact]
        public void An_entry_in_everyones_startup_folder_is_never_moved_without_administrator_rights()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var log = new StartupTurnOffLog(Path.Combine(dir, "log.json"));
                var item = new StartupListItem { Id = "s", Name = "x", OffKind = "startup-file", OffWhere = Path.Combine(StartupTurnOff.EveryonesStartup, "RodaTest-" + Guid.NewGuid().ToString("N") + ".lnk") };
                Assert.Equal(StartupTurnOff.NeedsAdmin, StartupTurnOff.TurnOff(item, log, dir));
                Assert.Empty(log.Items);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void The_default_startup_folder_for_everyone_counts_also_when_the_folder_was_moved()
        {
            string moved = Path.Combine(Path.GetTempPath(), "Moved");
            foreach (string folder in new[] { moved, StartupTurnOff.DefaultEveryonesStartup })
            {
                var item = new StartupListItem { OffKind = "startup-file", OffWhere = Path.Combine(folder, "x.lnk") };
                Assert.True(StartupTurnOff.IsForAdministratorStep(item, moved, runsAsAdministrator: false));
                Assert.Null(StartupTurnOff.NotAsAdministrator(item, moved));
            }
        }

        [Theory]
        [InlineData("run-value", @"HKLM\Software\Microsoft\Windows\CurrentVersion\Run", true)]
        [InlineData("service", "Helper", true)]
        [InlineData("task", @"\Helper", true)]
        [InlineData("run-value", @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", false)]
        public void A_Roda_that_runs_as_administrator_leaves_what_is_everyones_to_the_administrator_step(string kind, string where, bool isForStep)
        {
            var item = new StartupListItem { OffKind = kind, OffWhere = where };
            Assert.Equal(isForStep, StartupTurnOff.IsForAdministratorStep(item, StartupTurnOff.EveryonesStartup, runsAsAdministrator: true));
            Assert.False(StartupTurnOff.IsForAdministratorStep(item, StartupTurnOff.EveryonesStartup, runsAsAdministrator: false));
        }

        [Fact]
        public void An_alert_whose_turn_off_needs_administrator_rights_offers_the_Startup_list()
        {
            var entry = new StartupEntry { IsRegistry = true, RegistryValueName = "Helper" };
            Assert.Equal("Open the list", AlertSources.CouldNotTurnOffAlert(entry, StartupTurnOff.NeedsAdmin).ActionText);
            Assert.Null(AlertSources.CouldNotTurnOffAlert(entry, StartupTurnOff.TaskGone).ActionText);
        }

        [Fact]
        public void A_damaged_protected_list_is_told_and_nothing_is_turned_off_or_written_over()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-admin-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                string file = Path.Combine(dir, "helper.lnk"), logFile = StartupTurnOffLog.FileIn(dir);
                File.WriteAllText(file, "x");
                File.WriteAllText(logFile, "[{\"Id\":");
                var item = new StartupListItem { Id = "e", Name = "x", OffKind = "startup-file", OffWhere = file };
                var list = new StartupListResult { Items = new System.Collections.Generic.List<StartupListItem> { item } };
                foreach (string action in new[] { "turnoff", "undo" })
                    Assert.Contains("damaged", StartupAdmin.Run(action, "e", () => list, () => dir, _ => null, dir).Error);
                Assert.True(File.Exists(file));
                Assert.Equal("[{\"Id\":", File.ReadAllText(logFile));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void Undo_does_not_overwrite_a_value_that_came_back_meanwhile()
        {
            string sub = @"Software\RodaTest-" + Guid.NewGuid().ToString("N");
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                using var k = Microsoft.Win32.Registry.CurrentUser.CreateSubKey(sub);
                k.SetValue("Helper", "old.exe");
                var log = new StartupTurnOffLog(Path.Combine(dir, "log.json"));
                Assert.Null(StartupTurnOff.TurnOff(new StartupListItem { Id = "h", Name = "Helper", OffKind = "run-value", OffWhere = @"HKCU\" + sub, OffName = "Helper" }, log, dir));
                k.SetValue("Helper", "new.exe");
                Assert.Equal(StartupTurnOff.PlaceTaken, StartupTurnOff.Undo(log.Items[0], log));
                Assert.Equal("new.exe", k.GetValue("Helper"));
                Assert.Single(log.Items);
            }
            finally
            {
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(sub, false);
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void An_entry_another_user_turned_off_in_their_own_registry_is_not_put_back_in_mine()
        {
            string dir = Path.Combine(Path.GetTempPath(), "roda-admin-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            string sub = @"Software\RodaTest-" + Guid.NewGuid().ToString("N");
            try
            {
                StartupTurnOffLog.In(dir).Add(new TurnedOff { Key = "k", User = "S-1-5-21-1-2-3-1001", Kind = "run-value", Where = @"HKCU\" + sub, Name = "Helper", Data = "h.exe", Extra = "String" });
                Assert.NotNull(StartupAdmin.Run("undo", "k", null, () => dir, _ => null, dir).Error);
                Assert.Null(Microsoft.Win32.Registry.CurrentUser.OpenSubKey(sub));
            }
            finally
            {
                Microsoft.Win32.Registry.CurrentUser.DeleteSubKeyTree(sub, false);
                Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void The_window_gets_the_administrator_copys_answer_and_one_that_never_answers_ends_the_wait()
        {
            string token = Guid.NewGuid().ToString("N");
            string language = Roda.Common.Localization.AutoTranslate.LanguageShown;
            Assert.Equal("Unknown job.", StartupAdmin.Ask(token, () => StartupAdmin.Execute("nothing", "", token, language) ? 0 : 1).Error);
            Assert.Contains("no answer", StartupAdmin.Ask(token, () => 1).Error);
        }

        [Fact]
        public void An_entry_of_the_own_list_that_needs_an_administrator_is_told_with_its_place()
        {
            string text = StartupTurnOff.ByHand(new TurnedOff { Kind = "service", Where = "Helper", Data = "2" });
            Assert.Contains(@"HKLM\SYSTEM\CurrentControlSet\Services\Helper", text);
            Assert.Contains(" 2", text);
        }

        [Fact]
        public void Only_a_task_that_is_there_asks_for_administrator_rights_whatever_the_language()
        {
            Assert.Equal(StartupTurnOff.NeedsAdmin, StartupTurnOff.TaskProblem(isThere: true, asAdministrator: false, "FEIL: Ingen tilgang."));
            Assert.Equal("FEIL: Ingen tilgang.", StartupTurnOff.TaskProblem(isThere: true, asAdministrator: true, "FEIL: Ingen tilgang."));

            // a task by this name is nowhere on the PC
            string dir = Path.Combine(Path.GetTempPath(), "roda-off-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var log = new StartupTurnOffLog(Path.Combine(dir, "log.json"));
                string name = "RodaTest-" + Guid.NewGuid().ToString("N");
                var item = new StartupListItem { Id = "t", Name = name, OffKind = "task", OffWhere = "\\" + name };
                Assert.Equal(Environment.IsPrivilegedProcess ? StartupTurnOff.NeedsAdmin : StartupTurnOff.TaskGone, StartupTurnOff.TurnOff(item, log, dir));
                Assert.Empty(log.Items);
                Assert.Equal(StartupTurnOff.TaskGone, StartupTurnOff.Undo(new TurnedOff { Kind = "task", Where = "\\" + name }, log));
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void The_administrator_copy_takes_no_path_from_the_command_line_and_acts_only_on_known_entries()
        {
            Assert.False(StartupAdmin.Execute("nothing", "", @"..\..\evil", "en_US"));

            string dir = Path.Combine(Path.GetTempPath(), "roda-admin-test-" + Guid.NewGuid().ToString("N"));
            Directory.CreateDirectory(dir);
            try
            {
                var list = new StartupListResult { Items = new System.Collections.Generic.List<StartupListItem>() };
                Assert.NotNull(StartupAdmin.Run("turnoff", "task:made-up", () => list, () => dir, _ => null, dir).Error);

                var quote = new StartupListItem { Id = "task:x", Name = "x", OffKind = "task", OffWhere = "\\a\" /RU SYSTEM \"b" };
                list.Items.Add(quote);
                Assert.Contains("cannot be used", StartupAdmin.Run("turnoff", "task:x", () => list, () => dir, _ => null, dir).Error);
            }
            finally { Directory.Delete(dir, true); }
        }

        [Fact]
        public void A_new_startup_entry_is_matched_to_Vigils_item_by_its_key_and_the_alert_carries_the_verdict()
        {
            var items = new[]
            {
                new StartupListItem { Name = "other", OffKind = "run-value", OffName = "Helper", OffWhere = @"HKLM\SOFTWARE\Microsoft\Windows\CurrentVersion\Run", Mark = "LooksFine" },
                new StartupListItem { Name = "Helper", OffKind = "run-value", OffName = "Helper", OffWhere = @"HKCU\Software\Microsoft\Windows\CurrentVersion\Run", Mark = "Suspicious", Reason = "Runs a hidden PowerShell." },
                new StartupListItem { Name = "x.lnk", OffKind = "startup-file", OffWhere = @"C:\Start\x.lnk", Mark = "LooksFine" },
            };
            var run = new StartupEntry { Key = "k1", Name = "Helper", Location = "Current user Run", Command = "powershell -enc AAAA", IsRegistry = true, RegistryValueName = "Helper" };
            var file = new StartupEntry { Key = "k2", Name = "x", Location = "User Startup folder", Command = @"C:\Start\X.lnk", FilePath = @"C:\Start\X.lnk" };

            Assert.Equal("Suspicious", StartupList.Match(run, items).Mark);          // the current user's key, not the machine's
            Assert.Equal("LooksFine", StartupList.Match(file, items).Mark);
            Assert.Null(StartupList.Match(new StartupEntry { IsRegistry = true, RegistryValueName = "Nope" }, items));

            var red = AlertSources.StartupAlert(run, new StartupJudgement { Mark = "Suspicious", Reason = "Runs a hidden PowerShell." }, null, null);
            Assert.Equal(AlertColour.Red, red.Colour);
            Assert.Equal(AlertUrgency.Urgent, red.Urgency);
            Assert.Contains("hidden PowerShell", red.Message);

            var fine = AlertSources.StartupAlert(file, new StartupJudgement { Mark = "LooksFine", Reason = "Signed." }, null, null);
            Assert.Equal(AlertColour.Green, fine.Colour);
            Assert.NotNull(fine.ExpiresAt);

            var plain = AlertSources.StartupAlert(file, null, null, null);
            Assert.Equal(AlertColour.Yellow, plain.Colour);
        }

        [Fact]
        public void Only_a_driver_that_starts_at_boot_is_risky_to_turn_off()
        {
            Assert.True(StartupTurnOff.IsRiskyDriver(new StartupListItem { OffKind = "service", OffName = "0" }));
            Assert.False(StartupTurnOff.IsRiskyDriver(new StartupListItem { OffKind = "service", OffName = "2" }));
            Assert.False(StartupTurnOff.IsRiskyDriver(new StartupListItem { OffKind = "task", OffName = "0" }));
        }

        // ---- the low-disk hand-off's "Free up space" (3070B 3071B 3074A): PEroxide's list and result, gdu's export ----

        [Fact]
        public void FreeSpace_reads_PEroxides_items_and_what_its_look_found()
        {
            var items = FreeSpaceRules.ReadItems(@"[
                {""id"": ""system.tmp"", ""group"": ""Windows"", ""default"": true, ""note"": ""Temporary files""},
                {""id"": ""peroxide.recycle_bin"", ""group"": ""Windows"", ""default"": false, ""note"": ""Recycle Bin""},
                {""id"": ""google_chrome.cache"", ""group"": ""Browsers"", ""default"": true, ""note"": ""Chrome cache""}]");
            Assert.Equal(new[] { "system.tmp", "peroxide.recycle_bin", "google_chrome.cache" }, items.Select(i => i.Id));
            Assert.Equal(new[] { true, false, true }, items.Select(i => i.DefaultOn));
            Assert.True(items[0].NeedsAdministrator);
            Assert.False(items[2].NeedsAdministrator);

            var result = FreeSpaceRules.ReadResult(@"{""mode"": ""preview"", ""errors"": 1, ""total_bytes"": 3000,
                ""options"": {""system.tmp"": {""bytes"": 1000, ""files"": 4}, ""google_chrome.cache"": {""bytes"": 2000, ""files"": 9}}}");
            Assert.Equal(3000, result.TotalBytes);
            Assert.Equal(1, result.Errors);
            Assert.Equal(2000, result.Bytes["google_chrome.cache"]);
            Assert.Null(FreeSpaceRules.ReadResult("not json"));
        }

        [Fact]
        public void FreeSpace_progress_is_the_newest_item_line_and_ignores_a_half_written_one()
        {
            Assert.Null(FreeSpaceRules.ReadProgress(@"{""ev"": ""profile"", ""n"": 1, ""of"": 1}"));
            var p = FreeSpaceRules.ReadProgress("{\"ev\": \"profile\", \"n\": 1, \"of\": 1}\n{\"ev\": \"item\", \"n\": 2, \"of\": 30, \"id\": \"system.tmp\"}\n{\"ev\": \"item\", \"n\": 3, \"of\": 30, \"id");
            Assert.Equal((2, 30, "system.tmp"), p.Value);
        }

        [Fact]
        public void FreeSpace_cleans_only_the_ticked_items_on_the_alerts_drive()
        {
            // the root goes unquoted: "C:\" before a closing quote would swallow the quote and the next argument
            string clean = FreeSpaceRules.PeroxideArgs(@"E:\Roda\PEroxide\app\peroxide.py", "clean", new[] { "system.tmp", "firefox.cache" },
                @"D:\", @"E:\work", @"E:\work\clean.json");
            Assert.Contains(@" --target D:\ --mode clean --opts system.tmp,firefox.cache --work ""E:\work""", clean);
            Assert.StartsWith(@"-I ""E:\Roda\PEroxide\app\peroxide.py"" run --live ", clean);
            Assert.Equal(@"-n --ianitor -o ""E:\work\folders.json"" C:\", FreeSpaceRules.GduArgs(@"C:\", @"E:\work\folders.json"));
        }

        [Fact]
        public void FreeSpace_folder_percent_is_what_gdu_counted_of_the_used_space_and_never_100()
        {
            Assert.Equal("43 %", FreeSpaceRules.FolderPercent(@"{""counted"":430000000000}", 1000000000000));
            Assert.Equal("99 %", FreeSpaceRules.FolderPercent(@"{""counted"":1100000000000}", 1000000000000));   // hard links count more than once
            Assert.Null(FreeSpaceRules.FolderPercent("Scanning...", 1000000000000));
        }

        [Fact]
        public void FreeSpace_reads_gdus_export_into_folders_biggest_first()
        {
            var root = FreeSpaceRules.ReadGdu(@"[1,2,{""progname"":""gdu"",""ianitor_source"":""walk""},
                [{""name"":""C:\\"",""gdu_asize"":900,""gdu_dsize"":1000,""items"":9,""count"":7},
                {""name"":""<small files>"",""asize"":50,""dsize"":50,""ianitor_lump"":true,""count"":3},
                {""name"":""pagefile.sys"",""asize"":300,""dsize"":300},
                [{""name"":""Users"",""gdu_asize"":600,""gdu_dsize"":650,""items"":3,""count"":3},
                  [{""name"":""anna"",""gdu_asize"":600,""gdu_dsize"":600,""items"":2,""count"":2},
                   {""name"":""film.mkv"",""asize"":600,""dsize"":600}]]]]");
            Assert.Equal(1000, root.Size);
            Assert.Equal(new[] { "Users", "pagefile.sys", "<small files>" }, root.Children.Select(c => c.Name));
            var users = root.Children[0];
            Assert.True(users.IsFolder);
            Assert.Equal(@"C:\Users", users.Path);
            Assert.Equal(@"C:\Users\anna\film.mkv", users.Children[0].Children[0].Path);
            Assert.Same(root, users.Parent);
            Assert.True(root.Children[2].IsSmallFiles);
            Assert.Null(FreeSpaceRules.ReadGdu("[1,2]"));
        }

        private static VigilReport Report(params Finding[] findings) =>
            new VigilReport(Array.Empty<string>(), findings);

        [Fact]
        public void The_reasons_of_a_finding_are_translated_one_by_one()
        {
            string json = Spoke.Vigil.VigilRunner.ToJson(new Spoke.Vigil.VigilReport("live", "this PC", DateTimeOffset.Now, Array.Empty<string>(), new[]
            {
                Spoke.Vigil.Finding.Of("startup:run:a", "Startup", Spoke.Vigil.Mark.LookAtThis, "A starts by itself",
                    new[] { "In Program Files.", "Signed by Acme." }, "Run: a.exe", null),
            }));
            string before = AutoTranslate.LanguageShown;
            try
            {
                AutoTranslate.LanguageShown = "nb_NO";
                Assert.Equal("I Programfiler. Signert av Acme.", Assert.Single(VigilProgram.Parse(json).Findings).Reason);
            }
            finally { AutoTranslate.LanguageShown = before; }
        }

        [Fact]
        public void What_Vigil_could_not_check_stands_after_the_good_news()
        {
            var ok = Assert.Single(VigilRunnerBridge.ToAlerts(new VigilReport(new[] { "Not read: x" }, Array.Empty<Finding>())));
            Assert.EndsWith(" Not read: x", ok.Message);
            Assert.NotEqual(" Not read: x", ok.Message);
        }

        [Fact]
        public void The_JSON_vigil_exe_writes_is_read_with_its_marks_notes_and_turn_off_keys()
        {
            // written by the Vigil in Spokes/Spoke-Vigil, so a change there that Roda cannot read fails here
            string json = Spoke.Vigil.VigilRunner.ToJson(new Spoke.Vigil.VigilReport("live", "this PC", DateTimeOffset.Now, new[] { "Not read: \u00e6" }, new[]
            {
                new Spoke.Vigil.Finding("startup:run:a", "Startup", Spoke.Vigil.Mark.LookAtThis, "A starts by itself", "why", "Run: a.exe", null,
                    new Spoke.Vigil.TurnOffKey("run-value", @"HKCU\Software\X", "A")),
                new Spoke.Vigil.Finding("av.none", "Virus protection", Spoke.Vigil.Mark.Suspicious, "No AV", "off", null, "https://example.com"),
            }));

            var report = VigilProgram.Parse(json);

            Assert.Equal(new[] { "Not read: \u00e6" }, report.Notes);
            Assert.Equal(new Finding("startup:run:a", "Startup", Mark.LookAtThis, "A starts by itself", "why", "Run: a.exe", new TurnOffKey("run-value", @"HKCU\Software\X", "A")), report.Findings[0]);
            Assert.Equal(new Finding("av.none", "Virus protection", Mark.Suspicious, "No AV", "off", null), report.Findings[1]);
        }
    }
}
