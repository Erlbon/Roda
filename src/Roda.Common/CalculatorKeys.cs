using System;
using System.Globalization;
using System.Text.RegularExpressions;

namespace Roda.Common
{
    /// <summary>
    /// Roda addition (11 Dec 2026, 1629B): the keys of the pocket calculator in the centre search (the owner: "This one
    /// is better for me. I had one of these", a white pocket calculator with black keys, red clear keys and blue
    /// memory keys). The search field is the calculator's tape: a key changes the field's text, and the display shows
    /// what the text comes to (Calculator). Memory and OFF live here, for as long as Roda runs.
    ///
    /// The keys, as on such a calculator: digits and the point; + - × ÷ (pressed twice, the last one counts); = puts
    /// the answer in the field; % works out a percentage the way pocket calculators do (200 + 10 % is 220, 200 - 10 %
    /// is 180, 200 × 10 % is 20, 200 ÷ 10 % is 2000); √ takes the root of what is shown; C clears the last number, AC
    /// everything; M+ and M- add what is shown to the memory or take it away, MR brings it back; OFF turns the display
    /// off until the next key.
    /// </summary>
    public sealed class CalculatorKeys
    {
        public const int Digits = 8;   // the display's width, as on the real thing

        private static readonly Regex TrailingNumber = new Regex(@"\d+(?:[.,]\d*)?\s*$|[.,]\d+\s*$");
        private static readonly Regex BareNumber = new Regex(@"^\s*-?\s*(?:\d+(?:[.,]\d*)?|[.,]\d+)\s*$");
        private static readonly Regex PercentSum = new Regex(@"^(?<a>.*\S)\s*(?<op>[+\-*/×÷])\s*(?<b>\d+(?:[.,]\d*)?|[.,]\d+)\s*$");
        private static readonly Regex Names = new Regex(@"sqrt|abs|round|floor|ceil|ln|log|pi|e", RegexOptions.IgnoreCase);
        private static readonly Regex ArithmeticChars = new Regex(@"^[\s\d.,+\-*/×÷^()=]*$");

        private readonly CultureInfo _culture;

        public CalculatorKeys(CultureInfo culture)
        {
            _culture = culture ?? CultureInfo.CurrentCulture;
        }

        /// <summary>What is in the memory (0 when empty).</summary>
        public double Memory { get; private set; }

        /// <summary>The display shows an M while the memory holds something.</summary>
        public bool HasMemory => Memory != 0;

        /// <summary>OFF was pressed (or the calculator turned itself off); the next key turns it on.</summary>
        public bool IsOff { get; private set; }

        public void TurnOff() => IsOff = true;

        /// <summary>Typing in the field turns it on, as a key does.</summary>
        public void TurnOn() => IsOff = false;

        private char DecimalMark => _culture.NumberFormat.NumberDecimalSeparator == "," ? ',' : '.';

        /// <summary>Presses a key; returns the field's new text. Keys: "0"-"9", ".", "+", "-", "*", "/", "=", "%",
        /// "√", "C", "AC", "M+", "M-", "MR", "OFF".</summary>
        public string Press(string text, string key)
        {
            text ??= "";
            if (key == "OFF")
            {
                IsOff = true;
                return text;
            }
            IsOff = false;

            switch (key)
            {
                case "0": case "1": case "2": case "3": case "4":
                case "5": case "6": case "7": case "8": case "9":
                    return text + key;

                case ".":
                {
                    Match m = TrailingNumber.Match(text);
                    if (m.Success && (m.Value.Contains('.') || m.Value.Contains(','))) return text;   // one point per number
                    return m.Success ? text.TrimEnd() + DecimalMark : text + "0" + DecimalMark;
                }

                case "+": case "-": case "*": case "/":
                {
                    string t = text.TrimEnd();
                    if (t.Length == 0) return "0" + key;
                    if (IsOperator(t[t.Length - 1])) t = t.Substring(0, t.Length - 1);   // the last operator counts
                    return t + key;
                }

                case "=":
                {
                    double? v = Value(text);
                    return v == null ? text : Write(v.Value);
                }

                case "%":
                    return Percent(text);

                case "√":
                {
                    double? v = Value(text);
                    return v == null || v.Value < 0 ? text : Write(Math.Sqrt(v.Value));
                }

                case "C":
                {
                    Match m = TrailingNumber.Match(text);
                    if (m.Success) return text.Substring(0, m.Index);
                    return text.Length > 0 ? text.Substring(0, text.Length - 1) : text;
                }

                case "AC":
                    return "";

                case "M+":
                case "M-":
                {
                    double? v = Value(text);
                    if (v == null) return text;
                    Memory = Clean(Memory + (key == "M+" ? v.Value : -v.Value));
                    return Write(v.Value);   // the sum is worked out first, as on the real thing
                }

                case "MR":
                {
                    string recalled = Write(Memory);
                    Match m = TrailingNumber.Match(text);
                    if (m.Success) return text.Substring(0, m.Index) + recalled;
                    string t = text.TrimEnd();
                    if (t.Length > 0 && t[t.Length - 1] == '-' && Memory < 0) return t.Substring(0, t.Length - 1) + "+" + Write(-Memory);
                    return t + recalled;
                }
            }
            return text;
        }

        /// <summary>What the display shows for the field's text: the whole sum if it can be worked out; after an
        /// operator, what comes before it ("12+" shows 12, "2+3*" shows 5, as the real thing does); else the number
        /// being typed; else null (the display shows 0).</summary>
        public double? Shown(string text)
        {
            text ??= "";
            double? sum = Value(text);
            if (sum != null) return sum;
            string before = text.TrimEnd(' ', '+', '-', '*', '/', '×', '÷', '^', '(');
            if (before.Length < text.Length && before.Length > 0)
            {
                double? sofar = Value(before);
                if (sofar != null) return sofar;
            }
            Match m = TrailingNumber.Match(before);
            return m.Success ? ParseNumber(m.Value) : null;
        }

        /// <summary>The text for an 8-digit display: "270.", "-4.25", "0.3333333", or "E" when it does not fit.</summary>
        public static string DisplayText(double? value)
        {
            if (value == null) return "0.";
            double v = value.Value;
            if (double.IsNaN(v) || double.IsInfinity(v)) return "E";
            double a = Math.Abs(v);
            if (a >= Math.Pow(10, Digits)) return "E";

            int whole = a < 1 ? 1 : (int)Math.Floor(Math.Log10(a)) + 1;
            int decimals = Math.Max(0, Digits - whole);
            double r = Math.Round(v, decimals, MidpointRounding.AwayFromZero);
            if (Math.Abs(r) >= Math.Pow(10, Digits)) return "E";   // 99999999.6 rounds up out of the display
            string s = r.ToString("0." + new string('#', decimals), CultureInfo.InvariantCulture);
            if (s == "-0") s = "0";
            return s.Contains('.') ? s : s + ".";
        }

        /// <summary>Whether the text is only numbers, operators, brackets and the calculator's names: the calculator
        /// stays shown while it is (also "2" and "2+", which are not sums yet), and steps aside for a search.</summary>
        public static bool IsArithmetic(string text)
        {
            return ArithmeticChars.IsMatch(Names.Replace(text ?? "", ""));
        }

        /// <summary>The value of the whole text: a sum, or a bare number.</summary>
        public double? Value(string text)
        {
            double? sum = Calculator.Evaluate(text);
            if (sum != null) return sum;
            return BareNumber.IsMatch(text ?? "") ? ParseNumber(text) : null;
        }

        private string Percent(string text)
        {
            Match m = PercentSum.Match(text);
            if (!m.Success)
            {
                double? only = Value(text);
                return only == null ? text : Write(only.Value / 100);
            }
            double? a = Value(m.Groups["a"].Value);
            double? b = ParseNumber(m.Groups["b"].Value);
            if (a == null || b == null) return text;
            double result;
            switch (m.Groups["op"].Value)
            {
                case "+": result = a.Value + a.Value * b.Value / 100; break;
                case "-": result = a.Value - a.Value * b.Value / 100; break;
                case "*": case "×": result = a.Value * b.Value / 100; break;
                default:
                    if (b.Value == 0) return text;
                    result = a.Value / b.Value * 100;
                    break;
            }
            return Write(result);
        }

        private string Write(double v)
        {
            v = Clean(v);
            // the field keeps plain digits; a value too large or small for them is written whole, so it still reads
            double a = Math.Abs(v);
            if (v != 0 && (a < 1e-6 || a >= 1e15)) return v.ToString("0.############", _culture);
            return v.ToString("0.##########", _culture);
        }

        private static double Clean(double v)
        {
            return double.Parse(v.ToString("G12", CultureInfo.InvariantCulture), CultureInfo.InvariantCulture);
        }

        private static double? ParseNumber(string s)
        {
            string n = s.Replace(" ", "").Replace(',', '.');
            return double.TryParse(n, NumberStyles.AllowDecimalPoint | NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture, out double v) ? v : (double?)null;
        }

        private static bool IsOperator(char c) => c == '+' || c == '-' || c == '*' || c == '/' || c == '×' || c == '÷';
    }
}
