// Roda addition (11 Dec 2026, 1629B): the pocket calculator's keys in the centre search.
using System.Globalization;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class CalculatorKeysTests
    {
        private static CalculatorKeys Norwegian() => new CalculatorKeys(new CultureInfo("nb-NO"));

        private static string Press(CalculatorKeys k, string text, params string[] keys)
        {
            foreach (string key in keys) text = k.Press(text, key);
            return text;
        }

        [Fact]
        public void Digits_and_operators_build_the_sum()
        {
            var k = Norwegian();
            Assert.Equal("12+3", Press(k, "", "1", "2", "+", "3"));
            Assert.Equal("15", Press(k, "", "1", "2", "+", "3", "="));
            Assert.Equal("0-", Press(k, "", "-"));                 // an operator first works on 0
            Assert.Equal("5*", Press(k, "5+", "*"));               // the last operator counts
        }

        [Fact]
        public void The_point_is_the_users_own_and_comes_once_per_number()
        {
            var k = Norwegian();
            Assert.Equal("1,5", Press(k, "", "1", ".", "5"));
            Assert.Equal("1,5", Press(k, "1,5", "."));
            Assert.Equal("2+0,", Press(k, "2+", "."));
            Assert.Equal("1.5", Press(new CalculatorKeys(CultureInfo.InvariantCulture), "", "1", ".", "5"));
        }

        [Theory]
        [InlineData("200+10", "220")]
        [InlineData("200-10", "180")]
        [InlineData("200*10", "20")]
        [InlineData("200/10", "2000")]
        [InlineData("50", "0,5")]
        [InlineData("2*100+10", "220")]   // the percentage of everything before it
        public void Percent_works_as_on_a_pocket_calculator(string text, string expected)
        {
            Assert.Equal(expected, Norwegian().Press(text, "%"));
        }

        [Fact]
        public void Root_clear_and_all_clear()
        {
            var k = Norwegian();
            Assert.Equal("4", k.Press("16", "√"));
            Assert.Equal("5", k.Press("9+16", "√"));     // the root of what is shown
            Assert.Equal("-4", k.Press("-4", "√"));      // no root of a negative number
            Assert.Equal("12+", k.Press("12+34", "C"));
            Assert.Equal("12", k.Press("12+", "C"));
            Assert.Equal("", k.Press("12+34", "AC"));
        }

        [Fact]
        public void Memory_adds_takes_away_and_comes_back()
        {
            var k = Norwegian();
            Assert.Equal("7", k.Press("3+4", "M+"));
            Assert.Equal(7, k.Memory);
            Assert.True(k.HasMemory);
            Assert.Equal("2", k.Press("2", "M-"));
            Assert.Equal(5, k.Memory);
            Assert.Equal("10*5", k.Press("10*", "MR"));
            Assert.Equal("10*5", k.Press("10*3", "MR"));    // in place of the number being typed
            Assert.Equal("0", Press(k, "5", "M-", "MR"));   // 5 - 5: empty again
            Assert.False(k.HasMemory);
        }

        [Fact]
        public void Off_until_the_next_key()
        {
            var k = Norwegian();
            Assert.Equal("12", k.Press("12", "OFF"));
            Assert.True(k.IsOff);
            k.Press("12", "3");
            Assert.False(k.IsOff);
        }

        [Theory]
        [InlineData(null, "0.")]
        [InlineData(270.0, "270.")]
        [InlineData(-4.25, "-4.25")]
        [InlineData(1.0 / 3, "0.3333333")]
        [InlineData(12345678.0, "12345678.")]
        [InlineData(99999999.6, "E")]
        [InlineData(123456789.0, "E")]
        [InlineData(0.000000001, "0.")]
        public void The_display_holds_eight_digits(double? value, string expected)
        {
            Assert.Equal(expected, CalculatorKeys.DisplayText(value));
        }

        [Fact]
        public void The_display_shows_the_sum_or_the_number_being_typed()
        {
            var k = Norwegian();
            Assert.Equal(15, k.Shown("12+3"));
            Assert.Equal(12, k.Shown("12+"));
            Assert.Equal(5, k.Shown("2+3*"));
            Assert.Equal(3, k.Shown("(2+3*(3"));
            Assert.Equal(2.5, k.Shown("2,5"));
            Assert.Null(k.Shown(""));
        }

        [Theory]
        [InlineData("2", true)]
        [InlineData("2+", true)]
        [InlineData("", true)]
        [InlineData("sqrt(2)*pi", true)]
        [InlineData("1,5 × 3", true)]
        [InlineData("notepad", false)]
        [InlineData("2 apples", false)]
        public void The_calculator_stays_while_the_text_is_arithmetic(string text, bool expected)
        {
            Assert.Equal(expected, CalculatorKeys.IsArithmetic(text));
        }
    }
}
