using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    // 27 Dec 2026, 4279A: swipes on the touchpad. Windows' own setting must always come back, so most of these are about that.
    public sealed class TouchpadSwipesTests : IDisposable
    {
        private readonly string _folder = Path.Combine(Path.GetTempPath(), $"roda-swipes-{Guid.NewGuid():N}");
        private readonly Dictionary<string, int> _windows = new();
        private int _writesLeft = int.MaxValue;

        private sealed class PowerCut : Exception { }

        private WindowsSwipes Swipes() => new(
            name => _windows.TryGetValue(name, out int value) ? value : null,
            (name, value) =>
            {
                if (_writesLeft-- == 0) throw new PowerCut();
                if (value == null) _windows.Remove(name);
                else _windows[name] = value.Value;
            },
            Path.Combine(_folder, "note.txt"));

        public void Dispose()
        {
            if (Directory.Exists(_folder)) Directory.Delete(_folder, recursive: true);
        }

        private static TouchpadSwipe Swipe(int fingers, SwipeDirection direction) => new(fingers, direction);

        private static readonly TouchpadSwipe[] Taken = { Swipe(3, SwipeDirection.Up), Swipe(4, SwipeDirection.Left) };

        private static readonly Dictionary<string, int>[] Own =
        {
            new(),                                                                  // nothing written: Windows' start choice
            new() { ["ThreeFingerSlideEnabled"] = 2, ["FourFingerSlideEnabled"] = 0 },
            new() { ["ThreeFingerSlideEnabled"] = 0xFFFF, ["ThreeFingerUp"] = 11, ["ThreeFingerDown"] = 13, ["FourFingerSlideEnabled"] = 1, ["FourFingerLeft"] = 9 },
        };

        private void Start(int own)
        {
            _windows.Clear();
            foreach (var value in Own[own]) _windows[value.Key] = value.Value;
        }

        [Fact]
        public void OnlyTheChosenSwipesAreSetAside()
        {
            var held = Swipes().Take(Taken);

            // the set, then left, up, right, down. The others go on doing what Windows' ready sets do
            Assert.Equal(new int?[] { 0xFFFF, 1, 0, 1, 3 }, held[3]);
            Assert.Equal(new int?[] { 0xFFFF, 0, 2, 4, 3 }, held[4]);
            Assert.Equal(0, _windows["ThreeFingerUp"]);
            Assert.Equal(4, _windows["FourFingerRight"]);
        }

        [Theory]
        [InlineData(0)]
        [InlineData(1)]
        [InlineData(2)]
        public void WindowsOwnComeBackWhereverRodaEnded(int own)
        {
            for (int writes = 0; writes <= 20; writes++)
            {
                Start(own);
                _writesLeft = writes;   // ended after this many writes, in the taking (10) or the giving back (10)
                try
                {
                    Swipes().Take(Taken);
                    Swipes().GiveBack();
                }
                catch (PowerCut) { }
                _writesLeft = int.MaxValue;

                Swipes().GiveBack();   // the next start
                Assert.Equal(Own[own].OrderBy(v => v.Key), _windows.OrderBy(v => v.Key));
            }
        }

        [Fact]
        public void AChoiceMadeInWindowsMeanwhileStays()
        {
            Swipes().Take(Taken);
            Assert.False(Swipes().ChangedByOther());
            _windows["ThreeFingerDown"] = 13;           // one direction of a ready set
            _windows["FourFingerSlideEnabled"] = 1;     // another ready set
            Assert.True(Swipes().ChangedByOther());
            Swipes().GiveBack();

            Assert.Equal(new Dictionary<string, int>
            {
                ["ThreeFingerSlideEnabled"] = 0xFFFF, ["ThreeFingerLeft"] = 1, ["ThreeFingerUp"] = 2, ["ThreeFingerRight"] = 1, ["ThreeFingerDown"] = 13,
                ["FourFingerSlideEnabled"] = 1,
            }.OrderBy(v => v.Key), _windows.OrderBy(v => v.Key));
        }

        [Fact]
        public void TheChoicesAreKeptAsText()
        {
            string text = TouchpadSwipes.With(null, Swipe(4, SwipeDirection.Left), SwipeDoes.NextDesktop);
            text = TouchpadSwipes.With(text, Swipe(3, SwipeDirection.Up), SwipeDoes.WindowList);
            Assert.Equal("3Up=WindowList;4Left=NextDesktop", text);
            Assert.Equal(SwipeDoes.WindowList, TouchpadSwipes.Read(text)[Swipe(3, SwipeDirection.Up)]);

            Assert.Empty(TouchpadSwipes.Read("5Up=WindowList;3Sideways=WindowList;3Up=Dance;3=;nonsense"));
            text = TouchpadSwipes.With(text, Swipe(3, SwipeDirection.Up), SwipeDoes.Windows);
            Assert.Null(TouchpadSwipes.With(text, Swipe(4, SwipeDirection.Left), SwipeDoes.Windows));
        }

        // ---- the fingers ----

        private static (double, double)[] Fingers(int count, double x, double y) => Enumerable.Range(0, count).Select(i => (x + i * 15, y)).ToArray();

        [Fact]
        public void FourFingersThatLandOneByOneAreFourAndSwipeOnce()
        {
            var tracker = new SwipeTracker();
            for (int count = 1; count <= 4; count++) Assert.Null(tracker.Frame(Fingers(count, 10, 40)));   // the middle of the hand moves, the fingers do not
            Assert.Null(tracker.Frame(Fingers(4, 10, 35)));
            Assert.Null(tracker.Frame(Fingers(3, 10, 33)));   // one lost for a moment
            Assert.Equal(Swipe(4, SwipeDirection.Up), tracker.Frame(Fingers(4, 11, 29)));
            Assert.Null(tracker.Frame(Fingers(4, 11, 5)));    // the same swipe, further
            Assert.Null(tracker.Frame(Fingers(3, 40, 5)));    // the hand on its way up
            Assert.True(tracker.Busy);

            Assert.Null(tracker.Frame(Fingers(0, 0, 0)));
            Assert.False(tracker.Busy);
            tracker.Frame(Fingers(3, 50, 20));
            Assert.Equal(Swipe(3, SwipeDirection.Left), tracker.Frame(Fingers(3, 39, 22)));
        }

        [Fact]
        public void TwoFingersNeverSwipe()
        {
            var tracker = new SwipeTracker();
            tracker.Frame(Fingers(2, 10, 10));
            Assert.Null(tracker.Frame(Fingers(2, 10, 60)));
        }

        [Fact]
        public void AFrameIsPutTogetherFromOneReportOrSeveral()
        {
            var frames = new TouchFrames();
            // all in one; the places after the last finger are not read
            Assert.Equal(new[] { (1.0, 2.0), (3.0, 4.0) }, frames.Report(2, new[] { (true, 1.0, 2.0), (true, 3, 4), (true, 9, 9) }));
            // one finger a report, the number only in the first
            Assert.Null(frames.Report(3, new[] { (true, 1.0, 1.0) }));
            Assert.Null(frames.Report(0, new[] { (false, 2.0, 2.0) }));   // lifted
            Assert.Equal(new[] { (1.0, 1.0), (3.0, 3.0) }, frames.Report(0, new[] { (true, 3.0, 3.0) }));
        }

        [Fact]
        public void ThePadsOwnUnitsAreMeasured()
        {
            Assert.Equal(0.1, TouchFrames.MillimetresPerUnit(0, 1200, 0, 1200, 0x11, 0xE).Value, 6);   // hundredths of a centimetre
            Assert.Equal(0.0254, TouchFrames.MillimetresPerUnit(0, 4000, 0, 400, 0x13, 0xE).Value, 6); // hundredths of an inch
            Assert.Null(TouchFrames.MillimetresPerUnit(0, 1200, 0, 0, 0, 0));
        }
    }
}
