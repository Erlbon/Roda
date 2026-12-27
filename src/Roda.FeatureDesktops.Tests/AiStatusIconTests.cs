// Roda addition (26 Dec 2026). Licensed under the Apache License 2.0.
using System;
using System.Linq;
using System.Windows.Media;
using Roda.Ai;
using Roda.FeatureDesktops;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class AiStatusIconTests
    {
        [Fact]
        public void EveryStatusHasAShapeOfItsOwnThatFitsTheSquare()
        {
            AiStatus[] all = Enum.GetValues<AiStatus>();
            Assert.Equal(all.Length, all.Select(s => AiStatusIcon.Icons[s].Lines).Distinct().Count());
            foreach (AiStatus s in all)
            {
                var b = Geometry.Parse(AiStatusIcon.Icons[s].Lines).Bounds;
                Assert.True(b.Left >= 0 && b.Top >= 0 && b.Right <= 16 && b.Bottom <= 16, s.ToString());
            }
        }

        [Fact]
        public void AJobThatMeetsACheckWaitsForYouAndALostOneHasFailed()
        {
            Assert.Equal(AiStatus.WaitingForYou, AiStatusIcon.Of(new JobEntry { State = JobState.Running, WaitingForSite = "loc.gov" }));
            Assert.Equal(AiStatus.Working, AiStatusIcon.Of(new JobEntry { State = JobState.Running }));
            Assert.Equal(AiStatus.Failed, AiStatusIcon.Of(new JobEntry { State = JobState.Lost }));
            Assert.Equal(AiStatus.Stopped, AiStatusIcon.Of(new JobEntry { State = JobState.Cancelled }));
            Assert.Equal(AiStatus.WaitingForYou, AiStatusIcon.Of(AiState.Waiting));
        }
    }
}
