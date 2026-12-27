// Roda addition (17 Dec 2026, cards 3703A, 3709A): when the active tab gets its focus back.
using System;
using Roda.FeatureDesktops.Tabs;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class FocusGuardTests
    {
        private const int Roda = 10, Game = 20, Other = 30;
        private static readonly TimeSpan Idle = TimeSpan.FromSeconds(30);

        [Fact]
        public void AnotherProgramTakingTheFocusWithNoInputIsUndone()
        {
            Assert.True(FocusGuard.ShouldRestore(true, Other, Roda, Game, Idle, false));
        }

        [Fact]
        public void WhatThePersonDidIsLeftAlone()
        {
            Assert.False(FocusGuard.ShouldRestore(true, Other, Roda, Game, TimeSpan.FromMilliseconds(300), false));
        }

        [Fact]
        public void RodaAndTheActiveTabsProgramMayAlwaysHaveTheFocus()
        {
            Assert.False(FocusGuard.ShouldRestore(true, Roda, Roda, Game, Idle, false));
            Assert.False(FocusGuard.ShouldRestore(true, Game, Roda, Game, Idle, false));
        }

        [Fact]
        public void AGameFoundAtStartTakesTheKeyboardOnlyFromNobodyRodaOrItself()
        {
            Assert.True(FocusGuard.MayTakeForeground(0, Roda, Game));
            Assert.True(FocusGuard.MayTakeForeground(Roda, Roda, Game));
            Assert.True(FocusGuard.MayTakeForeground(Game, Roda, Game));
            Assert.False(FocusGuard.MayTakeForeground(Other, Roda, Game));
        }

        [Fact]
        public void NothingIsGuardedWhileNoTabIsShowingOrAfterTooManyUndos()
        {
            Assert.False(FocusGuard.ShouldRestore(false, Other, Roda, Game, Idle, false));
            Assert.False(FocusGuard.ShouldRestore(true, Other, Roda, Game, Idle, true));
        }
    }
}
