// Roda addition (22 Dec 2026, card 3980A): Close game asks first and ends the game only if it stays.
using System;
using System.Threading.Tasks;
using Roda.FeatureDesktops.Games;
using Xunit;

namespace Roda.FeatureDesktops.Tests
{
    public class GameCloseTests
    {
        [Fact]
        public async Task AGameThatClosesWhenAskedIsNotEnded()
        {
            int asked = 0, ended = 0, checks = 0;
            bool gently = await GameClose.CloseAsync(() => ++checks < 3, () => asked++, () => ended++, _ => Task.CompletedTask);
            Assert.True(gently);
            Assert.Equal(1, asked);
            Assert.Equal(0, ended);
        }

        [Fact]
        public async Task AGameThatStaysIsEndedAfterTheWait()
        {
            int asked = 0, ended = 0;
            TimeSpan waited = TimeSpan.Zero;
            bool gently = await GameClose.CloseAsync(() => true, () => asked++, () => ended++, t => { waited += t; return Task.CompletedTask; });
            Assert.False(gently);
            Assert.Equal(1, asked);
            Assert.Equal(1, ended);
            Assert.True(waited >= GameClose.Grace);
        }

        [Fact]
        public async Task AGameAlreadyGoneIsLeftAlone()
        {
            int asked = 0, ended = 0;
            await GameClose.CloseAsync(() => false, () => asked++, () => ended++, _ => Task.CompletedTask);
            Assert.Equal(0, asked);
            Assert.Equal(0, ended);
        }
    }
}
