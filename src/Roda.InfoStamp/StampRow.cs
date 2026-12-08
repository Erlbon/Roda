namespace Roda.InfoStamp
{
    /// <summary>How a row's value is coloured (2016B): as W11PPI's panel, yellow to look at, red when something is wrong.</summary>
    public enum StampLevel { Normal, Warn, Bad }

    /// <summary>What a row's bar shows (2332A, 2337A, 2338B): how full or busy something is, or how hot.</summary>
    public enum StampBar { None, Fill, Heat }

    /// <summary>
    /// One line of the stamp: a label and a value, and for the load and storage rows a short figure on the right ("27 %",
    /// "48 °C") and a bar (2332A, 2337A). Key names the kind of row (StampRows.Kinds), for the ticks; Group names the group
    /// it is shown under (2335A).
    /// </summary>
    public sealed class StampRow
    {
        public StampRow(string key, string label, string value, StampLevel level = StampLevel.Normal)
        {
            Key = key;
            Label = label;
            Value = value;
            Level = level;
            Group = StampRows.GroupOf(key);
        }

        public string Key { get; }

        /// <summary>Empty on the second and later lines of a kind with several lines (network), as W11PPI.</summary>
        public string Label { get; }

        public string Value { get; }
        public StampLevel Level { get; }

        /// <summary>The group's heading (2335A): "This PC", "Reach", "Load", "Storage", "Security".</summary>
        public string Group { get; }

        /// <summary>A line that belongs to the line above it (a volume under its drive, 2336A): its label is set in.</summary>
        public bool Sub { get; set; }

        /// <summary>The short figure in the right-hand column, or null.</summary>
        public string Figure { get; set; }

        /// <summary>The bar, 0 to 1, or null for none.</summary>
        public double? BarValue { get; set; }

        public StampBar Bar { get; set; }

        /// <summary>What "Copy this row" and "Copy all" give when it differs from Value (2334A: the full version).</summary>
        public string CopyValue { get; set; }

        /// <summary>The value as copied: CopyValue, or the value and the figure.</summary>
        public string CopyText => CopyValue ?? (string.IsNullOrEmpty(Figure) ? Value : Value + "  " + Figure);

        public override string ToString() => string.IsNullOrEmpty(Label) ? CopyText : Label + "  " + CopyText;
    }
}
