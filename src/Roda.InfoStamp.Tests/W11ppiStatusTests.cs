using System;
using System.Collections.Generic;
using System.Linq;
using Roda.InfoStamp;
using Xunit;

namespace Roda.InfoStamp.Tests
{
    // The JSON below is shaped like the files W11PPI writes on a Windows 11 PC (6 Dec 2026), written by Windows PowerShell 5.1.
    public class W11ppiStatusTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 6, 21, 30, 0);

        [Fact]
        public void Access_guard_that_repairs()
        {
            StampRow r = W11ppiStatus.AccessGuard("{ \"lastRun\": \"2026-12-06T21:18:21\", \"mode\": \"repair\", \"found\": 0, \"changes\": 2, \"failures\": 0 }", Now);
            Assert.Equal("checked 11 min ago, 2 repaired", r.Value);
            Assert.Equal(StampLevel.Normal, r.Level);
        }

        [Fact]
        public void Access_guard_report_only_with_something_to_fix_is_yellow_and_failures_red()
        {
            StampRow r = W11ppiStatus.AccessGuard("{ \"lastRun\": \"2026-12-06T21:18:21\", \"mode\": \"report\", \"found\": 3, \"changes\": 0, \"failures\": 0 }", Now);
            Assert.Equal("checked 11 min ago, 3 off (only reported, not repaired)", r.Value);
            Assert.Equal(StampLevel.Warn, r.Level);
            r = W11ppiStatus.AccessGuard("{ \"lastRun\": \"2026-12-06T21:18:21\", \"failures\": 1 }", Now);
            Assert.Equal(StampLevel.Bad, r.Level);
            Assert.Equal("checked 11 min ago, 1 could not be repaired", r.Value);   // no mode = an older guard, which repaired
            Assert.Equal("Access check", r.Label);
            Assert.Equal("checked 11 min ago, all in order", W11ppiStatus.AccessGuard("{ \"lastRun\": \"2026-12-06T21:18:21\", \"mode\": \"repair\" }", Now).Value);
        }

        [Fact]
        public void Access_guard_old_run_is_yellow_and_paused_says_until()
        {
            Assert.Equal(StampLevel.Warn, W11ppiStatus.AccessGuard("{ \"lastRun\": \"2026-12-06T20:00:00\", \"mode\": \"repair\" }", Now).Level);
            StampRow p = W11ppiStatus.AccessGuard("{ \"lastRun\": \"2026-12-06T20:00:00\", \"paused\": true, \"until\": \"2026-12-07T08:00:00\" }", Now);
            Assert.Equal("repairs paused until 2026-12-07 08:00", p.Value);
            Assert.Equal(StampLevel.Warn, p.Level);
        }

        [Fact]
        public void Unreadable_file_gives_no_row()
        {
            Assert.Null(W11ppiStatus.AccessGuard("not json", Now));
            Assert.Null(W11ppiStatus.AccessGuard(null, Now));
            Assert.Empty(W11ppiStatus.HealthEvents("{", Now));
        }

        [Fact]
        public void Install_password_not_changed_is_red()
        {
            string json = "[ { \"name\": \"setupadmin\", \"passwordLastSet\": \"2026-11-02T22:33:17\" }, { \"name\": \"alex\", \"passwordLastSet\": \"2026-11-02T22:33:17\" } ]";
            Assert.Equal(new[] { "setupadmin", "alex" }, W11ppiStatus.InitialPasswordNames(json));
            var set = new Dictionary<string, DateTime?>
            {
                { "setupadmin", new DateTime(2026, 11, 2, 22, 34, 0) },   // within two minutes: still the install password
                { "alex", new DateTime(2026, 11, 20, 10, 0, 0) },  // changed since
            };
            StampRow r = W11ppiStatus.Passwords(json, set);
            Assert.Equal("CHANGE the install password of: setupadmin", r.Value);
            Assert.Equal(StampLevel.Bad, r.Level);
            set["setupadmin"] = new DateTime(2026, 11, 21);
            Assert.Null(W11ppiStatus.Passwords(json, set));
        }

        [Fact]
        public void One_password_entry_written_as_an_object_is_read_too()
        {
            Assert.Equal(new[] { "setupadmin" }, W11ppiStatus.InitialPasswordNames("{ \"name\": \"setupadmin\", \"passwordLastSet\": \"2026-11-02T22:33:17\" }"));
        }

        [Fact]
        public void Patch_window_next_and_last()
        {
            string json = "{ \"lastRun\": \"2026-11-15T03:00:00\", \"found\": 1, \"installed\": 1, \"failed\": 0, \"error\": \"\" }";
            StampRow r = W11ppiStatus.PatchWindow(true, new DateTime(2026, 12, 13, 3, 0, 0), json, Now);
            Assert.Equal("next Sun 2026-12-13 03:00, last 2026-11-15: 1 installed", r.Value);
            Assert.Equal(StampLevel.Normal, r.Level);
            Assert.Null(W11ppiStatus.PatchWindow(false, null, json, Now));
            Assert.Equal("not run yet", W11ppiStatus.PatchWindow(true, null, null, Now).Value);
        }

        [Fact]
        public void Patch_window_failure_is_red_and_old_run_yellow()
        {
            StampRow r = W11ppiStatus.PatchWindow(true, null, "{ \"lastRun\": \"2026-11-15T03:00:00\", \"installed\": 0, \"failed\": 2, \"error\": \"\" }", Now);
            Assert.Equal("last 2026-11-15: 0 installed, 2 FAILED", r.Value);
            Assert.Equal(StampLevel.Bad, r.Level);
            r = W11ppiStatus.PatchWindow(true, null, "{ \"lastRun\": \"2026-10-01T03:00:00\", \"installed\": 3, \"failed\": 0, \"error\": \"\" }", Now);
            Assert.Equal(StampLevel.Warn, r.Level);
        }

        [Fact]
        public void Unexpected_restarts_red_within_a_week()
        {
            string json = "{ \"checked\": \"2026-12-06T13:34:21\", \"unexpected_count\": 13, \"last_unexpected\": \"2026-12-05T17:50:33\", \"disk_error_count\": 0, \"last_disk_error\": null }";
            List<StampRow> rows = W11ppiStatus.HealthEvents(json, Now).ToList();
            Assert.Single(rows);
            Assert.Equal("13 in 14 days, last 2026-12-05 17:50", rows[0].Value);
            Assert.Equal(StampLevel.Bad, rows[0].Level);
            rows = W11ppiStatus.HealthEvents(json, Now.AddDays(10)).ToList();
            Assert.Equal(StampLevel.Warn, rows[0].Level);
        }

        [Fact]
        public void Disk_errors_add_a_red_row()
        {
            string json = "{ \"unexpected_count\": 0, \"disk_error_count\": 2, \"last_disk_error\": \"2026-12-04T10:00:00\" }";
            List<StampRow> rows = W11ppiStatus.HealthEvents(json, Now).ToList();
            Assert.Equal("none in 14 days", rows[0].Value);
            Assert.Equal("2 in 14 days, last 2026-12-04 10:00", rows[1].Value);
            Assert.Equal(StampLevel.Bad, rows[1].Level);
        }

        [Fact]
        public void Health_disks_gives_each_drive_with_temperature_and_problems()
        {
            // Example health file where an older SSD reports no temperature (0)
            string json = "{ \"checked\": \"2026-12-07T18:13:46\", \"disks\": [ { \"name\": \"KINGSTON SFYRS1000G\", \"media\": \"SSD\", \"health\": \"Healthy\", \"temperature\": 32, \"wear\": 0, \"problems\": [ ] }, "
                + "{ \"name\": \"Samsung SSD 840 EVO 500GB\", \"temperature\": 0, \"problems\": [ \"wear 92%\", \"hot\" ] } ] }";
            List<DriveHealthEntry> d = W11ppiStatus.HealthDisks(json);
            Assert.Equal(2, d.Count);
            Assert.Equal(32, d[0].Temperature);
            Assert.Empty(d[0].Problems);
            Assert.Null(d[1].Temperature);
            Assert.Equal(new[] { "wear 92%", "hot" }, d[1].Problems);
            Assert.Empty(W11ppiStatus.HealthDisks("{"));
            Assert.Empty(W11ppiStatus.HealthDisks(null));
        }
    }
}
