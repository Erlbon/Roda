// Roda addition (11 Dec 2026, 1629B): the search fields' calculator.
using System.Globalization;
using System.Linq;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    public class CalculatorTests
    {
        private static readonly CultureInfo Norwegian = new CultureInfo("nb-NO");

        [Theory]
        [InlineData("2+2", 4)]
        [InlineData("250*1,08", 270)]
        [InlineData("250*1.08", 270)]
        [InlineData("2+3*4", 14)]
        [InlineData("(2+3)*4", 20)]
        [InlineData("(2+3)^2", 25)]
        [InlineData("2^3^2", 512)]
        [InlineData("-2^2", -4)]
        [InlineData("10-2-3", 5)]
        [InlineData("17/4", 4.25)]
        [InlineData("7 × 6", 42)]
        [InlineData("9 ÷ 3", 3)]
        [InlineData("=17/4", 4.25)]
        [InlineData("2+2=", 4)]
        [InlineData("0,1+0,2", 0.3)]
        [InlineData("sqrt(16)", 4)]
        [InlineData("SQRT(2)^2", 2)]
        [InlineData("round(2,5)", 3)]
        [InlineData("floor(2.7)+ceil(2.2)", 5)]
        [InlineData("abs(3-10)", 7)]
        [InlineData("log(1000)", 3)]
        [InlineData("2*pi", 6.28318530718)]
        [InlineData("ln(e)", 1)]
        [InlineData("sqrt(pi)^2", 3.14159265359)]
        [InlineData(" 1 + 1 ", 2)]
        public void Works_out_sums(string text, double expected)
        {
            double? v = Calculator.Evaluate(text);
            Assert.NotNull(v);
            Assert.Equal(expected, v.Value, 9);
        }

        [Theory]
        [InlineData("")]
        [InlineData("2026")]            // a bare number is a search
        [InlineData("24.12")]
        [InlineData("-5")]
        [InlineData("notepad")]
        [InlineData("Office 365 - 2019")]
        [InlineData("1/0")]             // no answer
        [InlineData("2+")]
        [InlineData("(2+3")]
        [InlineData("1.000,5+1")]       // two decimal marks: not sure what is meant
        [InlineData("200+10%")]         // percent means two things
        [InlineData("sin(1)")]          // degrees or radians
        [InlineData("2e3+1")]
        [InlineData("sqrt 4")]
        [InlineData("notepad(1)")]
        [InlineData("(notes)")]
        [InlineData("2024-05")]         // a month, not 2019
        [InlineData("2024-05-17")]
        [InlineData("12-05")]           // leading zero: a part number
        public void Leaves_what_is_not_a_sum(string text)
        {
            Assert.Null(Calculator.Evaluate(text));
        }

        [Fact]
        public void A_pasted_wall_of_brackets_or_minus_signs_gives_no_answer_and_no_stack_overflow()
        {
            Assert.Null(Calculator.Evaluate(new string('(', 50000) + "1" + new string(')', 50000)));
            Assert.Null(Calculator.Evaluate(new string('-', 50000) + "1+1"));
            Assert.Null(Calculator.Evaluate("1" + string.Concat(Enumerable.Repeat("^-", 50000)) + "1"));
            Assert.Equal(2, Calculator.Evaluate("((((1))))+1"));
        }

        [Fact]
        public void Shows_and_copies_in_the_users_way_of_writing_numbers()
        {
            // the grouping mark is a no-break space in Norwegian; which one depends on the culture data, so ask it
            Assert.Equal("= 1" + Norwegian.NumberFormat.NumberGroupSeparator + "234,5", Calculator.Display(1234.5, Norwegian));
            Assert.Equal("1234,5", Calculator.CopyText(1234.5, Norwegian));
            Assert.Equal("= 1,234.5", Calculator.Display(1234.5, CultureInfo.InvariantCulture));
            Assert.Equal("0.3", Calculator.CopyText(Calculator.Evaluate("0.1+0.2").Value, CultureInfo.InvariantCulture));
            Assert.Equal("= 0", Calculator.Display(0, Norwegian));
        }
    }
}
