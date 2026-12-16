// Roda addition (16 Dec 2026, cards 3190B 3191B). Licensed under the Apache License 2.0.
// The change board's data: one Board per project file, cards in the five columns of 3190B.
using System.Collections.Generic;

namespace Roda.Board
{
    public static class BoardColumns
    {
        public const string Idea = "Idea";
        public const string Decided = "Decided";
        public const string Building = "Building";
        public const string Built = "Built";
        public const string Released = "Released";

        public static readonly string[] All = { Idea, Decided, Building, Built, Released };
    }

    public sealed class HistoryEntry
    {
        public string When { get; set; } = "";
        public string Text { get; set; } = "";
    }

    /// <summary>3191B: number, title, column, owner, risk, approver, linked PR or commit, effort, notes, history.</summary>
    public sealed class Card
    {
        public string Number { get; set; } = "";
        public string Title { get; set; } = "";
        public string Column { get; set; } = BoardColumns.Idea;
        public string Owner { get; set; } = "";
        public string Risk { get; set; } = "";
        public string Approver { get; set; } = "";
        public string Link { get; set; } = "";
        public string Effort { get; set; } = "";
        public string Notes { get; set; } = "";
        public List<HistoryEntry> History { get; set; } = new List<HistoryEntry>();
    }

    public sealed class Board
    {
        public string Name { get; set; } = "";
        public List<Card> Cards { get; set; } = new List<Card>();
    }
}
