using System;
using System.Collections.Generic;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>Card 2826: the developer channel's "fault" command reads its request exactly, or refuses it.</summary>
    public class FaultRequestTests
    {
        private static Dictionary<string, string> Args(params string[] pairs)
        {
            var d = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            for (int i = 0; i + 1 < pairs.Length; i += 2) d[pairs[i]] = pairs[i + 1];
            return d;
        }

        [Theory]
        [InlineData("ui", FaultKind.Ui)]
        [InlineData("pool", FaultKind.Pool)]
        [InlineData("timer", FaultKind.Timer)]
        [InlineData("kill", FaultKind.Kill)]
        [InlineData("KILL", FaultKind.Kill)]
        public void A_kind_without_a_number_is_read(string kind, FaultKind expected)
        {
            var request = FaultRequest.Parse(Args("kind", kind), out string error);
            Assert.Null(error);
            Assert.Equal(expected, request.Kind);
        }

        [Fact]
        public void The_bare_word_of_the_command_line_names_the_kind()
        {
            // "Roda.exe /ctl fault ui" arrives as action=ui
            Assert.Equal(FaultKind.Ui, FaultRequest.Parse(Args("action", "ui"), out _).Kind);
        }

        [Fact]
        public void Hang_needs_its_seconds_within_the_limit()
        {
            var request = FaultRequest.Parse(Args("kind", "hang", "seconds", "60"), out string error);
            Assert.Null(error);
            Assert.Equal(FaultKind.Hang, request.Kind);
            Assert.Equal(60, request.Seconds);
            Assert.Equal(FaultKind.Wait, FaultRequest.Parse(Args("kind", "wait", "seconds", "60"), out _).Kind);

            foreach (string bad in new[] { null, "", "0", "-5", "601", "ten", "1.5" })
            {
                Assert.Null(FaultRequest.Parse(bad == null ? Args("kind", "hang") : Args("kind", "hang", "seconds", bad), out error));
                Assert.Contains("seconds", error);
            }
        }

        [Fact]
        public void Exit_needs_its_code()
        {
            foreach (int code in new[] { 0, 1, 3, 4, 255 })
            {
                var request = FaultRequest.Parse(Args("kind", "exit", "code", code.ToString()), out string error);
                Assert.Null(error);
                Assert.Equal(code, request.Code);
            }
            foreach (string bad in new[] { null, "-1", "256", "x" })
            {
                Assert.Null(FaultRequest.Parse(bad == null ? Args("kind", "exit") : Args("kind", "exit", "code", bad), out string error));
                Assert.Contains("code", error);
            }
        }

        [Theory]
        [InlineData(null)]
        [InlineData("")]
        [InlineData("crash")]
        [InlineData("1")]          // a number is not a kind, though the enum has a value 1
        [InlineData("ui,pool")]
        public void Anything_else_is_refused_with_the_usage(string kind)
        {
            Assert.Null(FaultRequest.Parse(kind == null ? Args() : Args("kind", kind), out string error));
            Assert.Equal(FaultRequest.Usage, error);
        }

        [Fact]
        public void No_arguments_at_all_is_refused()
        {
            Assert.Null(FaultRequest.Parse(null, out string error));
            Assert.Equal(FaultRequest.Usage, error);
        }

        [Fact]
        public void A_part_goes_with_a_fault_that_can_happen_inside_it()
        {
            FaultRequest request = FaultRequest.Parse(Args("kind", "timer", "part", "grabber"), out _);
            Assert.Equal("grabber", request.Part);
            Assert.Equal(FaultKind.Timer, request.Kind);

            Assert.Null(FaultRequest.Parse(Args("kind", "kill", "part", "grabber"), out string error));
            Assert.Contains("part=", error);
            Assert.Null(FaultRequest.Parse(Args("part", "grabber"), out _));
        }
    }
}
