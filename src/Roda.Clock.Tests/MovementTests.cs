using System;
using Roda.Clock;
using Xunit;

namespace Roda.Clock.Tests
{
    // 9 Dec 2026: the rates of the Skeleton face's movement (21 600 beats an hour).
    public class MovementTests
    {
        [Fact]
        public void Balance_swings_three_times_a_second_and_passes_the_middle_at_every_beat()
        {
            Assert.Equal(0, Movement.BalanceSwing(0), 9);
            Assert.Equal(1, Movement.BalanceSwing(1 / 12.0), 9);      // a quarter of a swing: the far end
            Assert.Equal(0, Movement.BalanceSwing(1 / 6.0), 9);       // the next beat
            Assert.Equal(-1, Movement.BalanceSwing(1 / 4.0), 9);      // the other end
            Assert.Equal(Movement.BalanceSwing(0.07), Movement.BalanceSwing(0.07 + 1 / 3.0), 9);
            Assert.Equal(Movement.BalanceSwing(0.07), Movement.BalanceSwing(51127.07), 6);   // any second of the day
            Assert.Equal(6, Movement.BeatsPerSecond);
        }

        [Fact]
        public void Escape_wheel_steps_twelve_degrees_at_each_beat_and_rests_between()
        {
            Assert.Equal(0, Movement.EscapeAngle(0), 9);
            Assert.Equal(-6, Movement.EscapeAngle(1 / 12.0), 9);            // between two beats: at rest
            Assert.Equal(-6, Movement.EscapeAngle(1 / 12.0 + 0.02), 9);     // still at rest
            Assert.Equal(-12, Movement.EscapeAngle(1 / 6.0), 9);            // the next beat, half way through its drop
            Assert.Equal(-18, Movement.EscapeAngle(1 / 4.0), 9);
            Assert.Equal(-180, Movement.EscapeAngle(2.5), 9);
        }

        [Fact]
        public void Escape_wheel_goes_round_once_in_five_seconds()
        {
            Assert.Equal(Movement.EscapeAngle(1.3), Movement.EscapeAngle(6.3), 9);
            Assert.Equal(Movement.EscapeAngle(1.3), Movement.EscapeAngle(40001.3), 6);   // 8000 turns later
            double before = Movement.EscapeAngle(4.99), after = Movement.EscapeAngle(5.01);
            Assert.InRange(before, -360, -350);   // the end of the turn...
            Assert.InRange(after, -10, 0);        // ...is the start of the next
        }

        [Fact]
        public void Pallet_fork_rests_on_one_side_and_flips_at_the_beat_against_the_balance()
        {
            Assert.Equal(0, Movement.PalletSwing(0), 9);              // half way over, at the beat
            Assert.Equal(-1, Movement.PalletSwing(1 / 12.0), 9);      // the balance went clockwise: the fork lies the other way
            Assert.Equal(-1, Movement.PalletSwing(0.03), 9);          // already over just after the beat
            Assert.Equal(1, Movement.PalletSwing(1 / 4.0), 9);
            Assert.Equal(1, Movement.PalletSwing(86399.25), 6);
        }

        [Fact]
        public void Centre_wheel_stands_with_the_minute_hand_and_the_fourth_with_the_second_hand()
        {
            var at = new DateTime(2026, 12, 9, 14, 7, 32, 250);
            var hands = StatusClock.HandAngles(at, sweep: true);
            var train = Movement.TrainAngles(at);
            Assert.Equal(hands.Minute, train.Centre, 9);
            Assert.Equal(hands.Second, train.Fourth, 9);
        }

        [Fact]
        public void Third_wheel_turns_eight_times_an_hour_the_other_way()
        {
            Assert.Equal(0, Movement.TrainAngles(new DateTime(2026, 12, 9, 0, 0, 0)).Third, 9);
            Assert.Equal(-180, Movement.TrainAngles(new DateTime(2026, 12, 9, 0, 3, 45)).Third, 9);
            Assert.Equal(-180, Movement.TrainAngles(new DateTime(2026, 12, 9, 17, 3, 45)).Third, 6);
            Assert.Equal(-48, Movement.TrainAngles(new DateTime(2026, 12, 9, 9, 1, 0)).Third, 6);   // a minute: 6 degrees of the centre wheel, eight times that here
        }

        [Fact]
        public void Skeleton_is_the_fourth_face_with_a_steel_and_a_gold_dial()
        {
            Assert.Equal(3, (int)BigClockFace.Skeleton);   // Settings saves the list's index
            Assert.Equal(BigClockFace.Skeleton, StatusClock.ParseFace("skeleton"));
            Assert.Equal(new[] { "Steel", "Gold" }, StatusClock.SkeletonDials);
            Assert.Equal("Steel", StatusClock.ParseOf(StatusClock.SkeletonDials, null));
            Assert.Equal("Gold", StatusClock.ParseOf(StatusClock.SkeletonDials, "gold"));
            Assert.Same(StatusClock.SkeletonDials, StatusClock.DialsOf(BigClockFace.Skeleton));
            Assert.Same(StatusClock.PlainDials, StatusClock.DialsOf(BigClockFace.Plain));
            // Plain is Light or Dark in every theme; an older saved "Theme" reads as Light
            Assert.Equal(new[] { "Light", "Dark" }, StatusClock.PlainDials);
            Assert.Equal("Light", StatusClock.ParseOf(StatusClock.PlainDials, "Theme"));
            Assert.Equal("Dark", StatusClock.ParseOf(StatusClock.PlainDials, "dark"));
            Assert.Same(StatusClock.ClassicDials, StatusClock.DialsOf(BigClockFace.Classic));
            Assert.Same(StatusClock.CommanderDials, StatusClock.DialsOf(BigClockFace.Commander));
        }

        [Fact]
        public void Barrel_turns_once_in_eight_hours_against_the_centre_wheel()
        {
            Assert.Equal(0, Movement.TrainAngles(new DateTime(2026, 12, 9, 8, 0, 0)).Barrel, 9);
            Assert.Equal(-180, Movement.TrainAngles(new DateTime(2026, 12, 9, 4, 0, 0)).Barrel, 9);
            Assert.Equal(-45, Movement.TrainAngles(new DateTime(2026, 12, 9, 17, 0, 0)).Barrel, 9);
        }
    }
}
