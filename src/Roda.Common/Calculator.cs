using System;
using System.Globalization;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (11 Dec 2026, 1629B, "sums"): the search fields' calculator (the owner: "I am thinking calc is a
    /// given"). Typed straight into the search, no space first: "250*1,08", "(2+3)^2", "sqrt(2)", "=17/4". Roda's own
    /// code; Launchy (GPL) only showed that a launcher should answer sums.
    ///
    /// What it reads: numbers with a decimal point or a decimal comma (both, since Norwegian writes "1,5"); + - * /
    /// (and × ÷), ^ for powers (right to left, and -2^2 is -4 as in maths), brackets, the constants pi and e, and the
    /// functions sqrt, abs, round, floor, ceil, ln and log (base 10), each with one argument, so the comma is never
    /// needed between arguments. A "=" at the start or the end is dropped. No percent and no sin, cos or tan: each of
    /// those means two things (200+10% is 210 or 200.1; degrees or radians), and a calculator that guesses gives wrong
    /// answers.
    ///
    /// What counts as a sum: something with an operator or a bracket, and a digit or a function. A bare number
    /// ("2026", "24.12") or a name is not a sum, so a search for a file or a program never turns into a calculation.
    /// </summary>
    public static class Calculator
    {
        /// <summary>The value of the sum, or null when the text is not a sum Roda can work out (or it divides by
        /// zero).</summary>
        public static double? Evaluate(string text)
        {
            if (string.IsNullOrWhiteSpace(text)) return null;
            string s = text.Trim();
            if (s.StartsWith("=")) s = s.Substring(1);
            if (s.EndsWith("=")) s = s.Substring(0, s.Length - 1);
            if (!LooksLikeSum(s) || LooksLikeDate(s)) return null;

            var parser = new Parser(s);
            double? value = parser.Run();
            if (value == null || double.IsNaN(value.Value) || double.IsInfinity(value.Value)) return null;
            return Clean(value.Value);
        }

        /// <summary>The answer as shown: "= 1 234,5" in Norwegian, with the culture's digit grouping.</summary>
        public static string Display(double value, CultureInfo culture)
        {
            return "= " + Format(value, culture, grouped: true);
        }

        /// <summary>The answer as copied: no grouping, the culture's decimal mark, so it pastes into a spreadsheet.</summary>
        public static string CopyText(double value, CultureInfo culture)
        {
            return Format(value, culture, grouped: false);
        }

        private static string Format(double value, CultureInfo culture, bool grouped)
        {
            double a = Math.Abs(value);
            if (value != 0 && (a < 1e-6 || a >= 1e15))
                return value.ToString("G12", culture);
            return value.ToString(grouped ? "#,##0.##########" : "0.##########", culture);
        }

        // 0.1+0.2 is 0.30000000000000004 in doubles: keep 12 significant digits, which hides that and nothing a
        // person would type.
        private static double Clean(double value)
        {
            return double.Parse(value.ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        // "2024-05", "2024-05-17" and "12-05" are a date or a part number, not a subtraction (card 3444)
        private static bool LooksLikeDate(string s) =>
            System.Text.RegularExpressions.Regex.IsMatch(s, @"^(\d{4}-\d{1,2}(-\d{1,2})?|\d+(-\d+)*-0\d+(-\d+)*)$");

        private static bool LooksLikeSum(string s)
        {
            bool digit = false, op = false;
            for (int i = 0; i < s.Length; i++)
            {
                char c = s[i];
                if (char.IsDigit(c)) digit = true;
                else if (c == '*' || c == '/' || c == '^' || c == '(' || c == '×' || c == '÷') op = true;
                // + and - count between things, not as a sign in front: "-5" is a number, "5-3" a sum
                else if ((c == '+' || c == '-') && i > 0) op = true;
            }
            // a function needs no digit: "ln(e)", "sqrt(pi)"; an unknown name fails in the parser
            return op && (digit || s.IndexOf('(') >= 0);
        }

        private sealed class Parser
        {
            private readonly string _s;
            private int _i;
            private bool _failed;

            public Parser(string s) { _s = s; }

            public double? Run()
            {
                double v = Expression();
                Skip();
                if (_failed || _i != _s.Length) return null;
                return v;
            }

            private double Fail()
            {
                _failed = true;
                return double.NaN;
            }

            private void Skip()
            {
                while (_i < _s.Length && char.IsWhiteSpace(_s[_i])) _i++;
            }

            private bool Take(char c)
            {
                Skip();
                if (_i < _s.Length && _s[_i] == c)
                {
                    _i++;
                    return true;
                }
                return false;
            }

            // expression := term (("+" | "-") term)*
            private double Expression()
            {
                double v = Term();
                while (!_failed)
                {
                    if (Take('+')) v += Term();
                    else if (Take('-')) v -= Term();
                    else break;
                }
                return v;
            }

            // term := unary (("*" | "/") unary)*
            private double Term()
            {
                double v = Unary();
                while (!_failed)
                {
                    if (Take('*') || Take('×')) v *= Unary();
                    else if (Take('/') || Take('÷'))
                    {
                        double d = Unary();
                        if (d == 0) return Fail();
                        v /= d;
                    }
                    else break;
                }
                return v;
            }

            // unary := ("-" | "+") unary | power, so -2^2 is -(2^2)
            private double Unary()
            {
                if (!Enter()) return Fail();
                try
                {
                    if (Take('-')) return -Unary();
                    if (Take('+')) return Unary();
                    return Power();
                }
                finally { _depth--; }
            }

            // Every "-", "(" and "^" nests one call deeper: a pasted wall of them must fail, not end Roda with a stack overflow
            private int _depth;
            private bool Enter()
            {
                if (_depth >= 200) return false;
                _depth++;
                return true;
            }

            // power := primary ("^" unary)?, right to left: 2^3^2 is 2^9
            private double Power()
            {
                double v = Primary();
                if (!_failed && Take('^')) v = Math.Pow(v, Unary());
                return v;
            }

            // primary := number | "(" expression ")" | constant | function "(" expression ")"
            private double Primary()
            {
                Skip();
                if (_i >= _s.Length) return Fail();
                char c = _s[_i];

                if (c == '(')
                {
                    _i++;
                    if (!Enter()) return Fail();
                    double v;
                    try { v = Expression(); }
                    finally { _depth--; }
                    return Take(')') ? v : Fail();
                }
                if (char.IsDigit(c) || c == '.' || c == ',') return Number();
                if (char.IsLetter(c)) return Name();
                return Fail();
            }

            // Digits with at most one decimal mark, a point or a comma.
            private double Number()
            {
                int start = _i;
                bool mark = false;
                while (_i < _s.Length && (char.IsDigit(_s[_i]) || _s[_i] == '.' || _s[_i] == ','))
                {
                    if (_s[_i] == '.' || _s[_i] == ',')
                    {
                        if (mark) return Fail();   // "1.000,5" or "1,2,3": not a number Roda can be sure of
                        mark = true;
                    }
                    _i++;
                }
                string n = _s.Substring(start, _i - start).Replace(',', '.');
                if (n == ".") return Fail();
                return double.TryParse(n, NumberStyles.AllowDecimalPoint, CultureInfo.InvariantCulture, out double v) ? v : Fail();
            }

            private double Name()
            {
                int start = _i;
                while (_i < _s.Length && char.IsLetter(_s[_i])) _i++;
                string name = _s.Substring(start, _i - start).ToLowerInvariant();

                switch (name)
                {
                    case "pi": return Math.PI;
                    case "e": return Math.E;
                }

                Func<double, double> f = name switch
                {
                    "sqrt" => Math.Sqrt,
                    "abs" => Math.Abs,
                    "round" => x => Math.Round(x, MidpointRounding.AwayFromZero),
                    "floor" => Math.Floor,
                    "ceil" => Math.Ceiling,
                    "ln" => Math.Log,
                    "log" => Math.Log10,
                    _ => null
                };
                if (f == null || !Take('(')) return Fail();
                double arg = Expression();
                if (!Take(')')) return Fail();
                return f(arg);
            }
        }
    }
}
