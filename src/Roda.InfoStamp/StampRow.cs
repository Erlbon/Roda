namespace Roda.InfoStamp
{
    /// <summary>How a row's value is coloured (2016B): as W11PPI's panel, yellow to look at, red when something is wrong.</summary>
    public enum StampLevel { Normal, Warn, Bad }

    /// <summary>One line of the stamp: a label and a value. Key names the kind of row (StampRows.Kinds), for the ticks.</summary>
    public sealed class StampRow
    {
        public StampRow(string key, string label, string value, StampLevel level = StampLevel.Normal)
        {
            Key = key;
            Label = label;
            Value = value;
            Level = level;
        }

        public string Key { get; }

        /// <summary>Empty on the second and later lines of a kind with several lines (network, disks), as W11PPI.</summary>
        public string Label { get; }

        public string Value { get; }
        public StampLevel Level { get; }

        public override string ToString() => string.IsNullOrEmpty(Label) ? Value : Label + "  " + Value;
    }
}
