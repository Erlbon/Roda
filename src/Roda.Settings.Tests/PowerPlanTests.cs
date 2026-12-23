// Roda addition (18 Dec 2026, 3830A, 3831, 3832B+C): the rules behind the power plan item (PowerPlanLogic), Keep awake and the plan editor (PowerSettingLogic).
using Roda.Common;
using System;
using System.Collections.Generic;
using System.Linq;
using Xunit;

namespace Roda.Settings.Tests
{
    public class PowerPlanTests
    {
        private static readonly Guid Saver = new Guid("a1841308-3541-4fab-bc81-f71556f20b4a");
        private static readonly Guid Balanced = new Guid("381b4222-f694-41f0-9685-ff5bb260df2e");
        private static readonly Guid High = new Guid("8c5e7fda-e8bf-4a96-9a85-a6e23a8c635c");
        private static readonly Guid Maker = new Guid("11111111-2222-3333-4444-555555555555");

        private static PowerPlan Plan(Guid id) => new PowerPlan { Id = id, Name = id.ToString() };

        [Fact]
        public void The_known_plans_are_steps_from_slow_to_fast_whatever_order_windows_lists_them_in()
        {
            var all = new[] { Plan(High), Plan(Maker), Plan(Saver), Plan(Balanced) };
            Assert.Equal(new[] { Saver, Balanced, High }, PowerPlanLogic.StepsOf(all).Select(p => p.Id));
            Assert.Equal(new[] { Maker }, PowerPlanLogic.OthersOf(all).Select(p => p.Id));
        }

        [Fact]
        public void The_level_is_the_places_among_the_steps_this_pc_has_and_zero_for_a_makers_own_plan()
        {
            var all = new List<PowerPlan> { Plan(Balanced), Plan(High), Plan(Maker) };
            Assert.Equal(1, new PowerChoice(all, Balanced, Guid.Empty).Level);
            Assert.Equal(2, new PowerChoice(all, High, null).Level);
            Assert.Equal(0, new PowerChoice(all, Maker, null).Level);
        }

        [Fact]
        public void The_dial_has_a_segment_per_step_lit_up_to_the_plan_and_the_pointer_on_it()
        {
            var four = new PowerDial(4, 2);
            Assert.Equal(new[] { true, true, false, false }, four.Segments.Select(x => x.Lit));
            Assert.Equal(-112.5, four.PointerAngle, 6);

            var three = new PowerDial(3, 3);
            Assert.Equal(3, three.Segments.Count);
            Assert.Equal(-30, three.PointerAngle, 6);

            var unknown = new PowerDial(4, 0);
            Assert.DoesNotContain(unknown.Segments, x => x.Lit);
            Assert.False(unknown.HasPointer);
        }

        [Fact]
        public void A_single_plan_puts_the_power_mode_on_the_dial_and_several_plans_keep_it_theirs()
        {
            Guid best = new Guid("ded574b5-45a0-4f42-8737-46345c09c238");
            var single = new PowerChoice(new List<PowerPlan> { Plan(Balanced) }, Balanced, best);
            Assert.True(single.IsMode);
            Assert.Equal((3, 3), (single.Steps.Count, single.Level));
            Assert.Equal(new[] { "Save power", "Balanced", "Top speed" }, single.Steps.Select(p => PowerPlanLogic.StepName(p.Id)));

            var several = new PowerChoice(new List<PowerPlan> { Plan(Saver), Plan(Balanced) }, Balanced, best);
            Assert.False(several.IsMode);
            Assert.Equal(new[] { Saver, Balanced }, several.Steps.Select(p => p.Id));

            var noModes = new PowerChoice(new List<PowerPlan> { Plan(High) }, High, null);
            Assert.Empty(noModes.Steps);   // nothing to step through: the flyout keeps the rest and leaves the dial out
        }

        [Fact]
        public void Keep_awake_goes_on_and_off_and_says_so()
        {
            int changes = 0;
            void Count() => changes++;
            KeepAwake.Changed += Count;
            try
            {
                Assert.True(KeepAwake.Set(true));
                Assert.True(KeepAwake.On);
                Assert.True(KeepAwake.Set(true));   // already on: no second request, no second change
                Assert.True(KeepAwake.Set(false));
                Assert.False(KeepAwake.On);
                Assert.Equal(2, changes);
            }
            finally { KeepAwake.Changed -= Count; KeepAwake.Set(false); }
        }
        private static PowerSetting Setting(string name, string group, bool hidden = false, uint? ac = 1, uint? defaultAc = 1, Guid? groupId = null, Guid? id = null) =>
            new PowerSetting { Name = name, GroupName = group, Group = groupId ?? Guid.NewGuid(), Id = id ?? Guid.NewGuid(), Hidden = hidden, Ac = ac, DefaultAc = defaultAc, Min = 10, Max = 100, Increment = 5 };

        [Fact]
        public void An_idle_timer_steps_through_the_usual_times_and_keeps_a_value_the_plan_has()
        {
            Assert.Equal(new uint[] { 60, 300, 600, 900, 1800, 3600, 0 }, PowerSettingLogic.TimerSteps(900));
            Assert.Equal(new uint[] { 60, 300, 600, 900, 1200, 1800, 3600, 0 }, PowerSettingLogic.TimerSteps(1200));
            Assert.Equal(new uint[] { 60, 300, 600, 900, 1800, 3600, 0 }, PowerSettingLogic.TimerSteps(0));   // never is one step, not two
            Assert.Equal(("Never", 0u), PowerSettingLogic.TimerLabel(0));
            Assert.Equal(("{0} h", 1u), PowerSettingLogic.TimerLabel(3600));
            Assert.Equal(("{0} min", 20u), PowerSettingLogic.TimerLabel(1200));
            Assert.Equal(("{0} s", 91u), PowerSettingLogic.TimerLabel(91));
        }

        [Fact]
        public void The_table_lists_the_idle_timers_first_and_the_filters_and_search_narrow_it()
        {
            var (display, sleep) = (PowerSettingLogic.IdleTimers[0], PowerSettingLogic.IdleTimers[1]);
            var screen = Setting("Turn off display after", "Display", groupId: display.Group, id: display.Id);
            var sleeps = Setting("Sleep after", "Sleep", groupId: sleep.Group, id: sleep.Id);
            var hybrid = Setting("Allow hybrid sleep", "Sleep", groupId: sleep.Group);
            var secret = Setting("Deep thing", "Zebra", hidden: true);
            var changed = Setting("Brightness", "Display", ac: 80, defaultAc: 50);
            var all = new[] { changed, secret, hybrid, sleeps, screen };

            var groups = PowerSettingLogic.Grouped(all.Where(x => PowerSettingLogic.Show(x, PowerSettingFilter.Visible, "", true)), "Idle");
            Assert.Equal("Idle", groups[0].Name);
            Assert.Equal(new[] { "Turn off display after", "Sleep after" }, groups[0].Settings.Select(x => x.Name));
            Assert.DoesNotContain(groups, g => g.Name == "Zebra");   // hidden settings are not in the Visible filter
            Assert.Equal(new[] { "Deep thing" }, all.Where(x => PowerSettingLogic.Show(x, PowerSettingFilter.Hidden, "", true)).Select(x => x.Name));
            Assert.Equal(new[] { "Brightness" }, all.Where(x => PowerSettingLogic.Show(x, PowerSettingFilter.Modified, "", true)).Select(x => x.Name));
            Assert.Equal(new[] { "Allow hybrid sleep" }, all.Where(x => PowerSettingLogic.Show(x, PowerSettingFilter.All, " HYBRID ", true)).Select(x => x.Name));
            Assert.Equal(new[] { "Allow hybrid sleep", "Sleep after" }, all.Where(x => PowerSettingLogic.Show(x, PowerSettingFilter.All, "Sleep", true)).Select(x => x.Name).OrderBy(x => x));   // the group's name counts too
        }

        [Fact]
        public void A_typed_number_is_brought_into_the_settings_range_and_onto_its_step()
        {
            PowerSetting s = Setting("Brightness", "Display");   // 10 to 100 in steps of 5
            Assert.Equal(10u, PowerSettingLogic.Snap(s, 3));
            Assert.Equal(100u, PowerSettingLogic.Snap(s, 5000));
            Assert.Equal(55u, PowerSettingLogic.Snap(s, 58));
        }

        [Fact]
        public void The_editor_finds_the_idle_timers_among_this_pcs_settings()
        {
            Guid plan = PowerPlans.Active().Value;
            List<PowerSetting> settings = PowerSettings.Load(plan);
            foreach ((Guid group, Guid id) in PowerSettingLogic.IdleTimers)
            {
                PowerSetting timer = settings.SingleOrDefault(x => x.Group == group && x.Id == id);
                Assert.NotNull(timer);
                Assert.True(timer.Ac.HasValue);
            }
            Assert.All(settings, x => Assert.False(string.IsNullOrWhiteSpace(x.Name)));
        }

        [Fact]
        public void A_plan_of_windows_own_is_its_own_personality_so_its_defaults_are_its_own()
        {
            foreach (Guid plan in new[] { Saver, Balanced, High }.Where(g => PowerPlans.Read().Any(p => p.Id == g)))
                Assert.Equal(plan, PowerSettings.Personality(plan));
        }
    }
}
