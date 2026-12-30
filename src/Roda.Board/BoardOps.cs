// Roda addition (16 Dec 2026, cards 3191B 3197B). Licensed under the Apache License 2.0.
// Adding and moving cards. Every change writes a history entry; a move into Released is refused until the
// card has an approver and a linked PR or commit (3197B). Every other move is free.
using System;
using System.Globalization;
using System.Linq;
using System.Text.RegularExpressions;

namespace Roda.Board
{
    public static class BoardOps
    {
        public static string Stamp(DateTime now) => now.ToString("yyyy-MM-dd HH:mm", CultureInfo.InvariantCulture);

        public static void Log(Card card, DateTime now, string text) =>
            card.History.Add(new HistoryEntry { When = Stamp(now), Text = text });

        /// <summary>Adds a card in Idea. Returns why it was refused, or null when it was added.</summary>
        public static string? Add(Board board, string number, string title, DateTime now, out Card? card)
        {
            card = null;
            number = number.Trim();
            title = title.Trim();
            if (number.Length == 0) return "A card needs a number.";
            if (title.Length == 0) return "A card needs a title.";
            if (Find(board, number) != null) return "There is a card with this number already.";
            card = new Card { Number = number, Title = title };
            Log(card, now, "Added in " + card.Column);
            board.Cards.Add(card);
            return null;
        }

        public static Card? Find(Board board, string number) =>
            board.Cards.FirstOrDefault(c => string.Equals(c.Number, number.Trim(), StringComparison.OrdinalIgnoreCase));

        /// <summary>A number for a new card (4431A): one past the highest in any card's number, ranges ("3190B-3197B") included. Only a suggestion.</summary>
        public static string NextNumber(Board board)
        {
            int highest = board.Cards.SelectMany(c => Regex.Matches(c.Number, "[0-9]+")).Select(m => int.TryParse(m.Value, out int n) ? n : 0)
                .DefaultIfEmpty().Max();
            return highest == 0 ? "1" : (highest + 1).ToString(CultureInfo.InvariantCulture) + "A";
        }

        /// <summary>What 3197B still asks of a card before it can be released.</summary>
        public static (bool Approver, bool Link) Missing(Card card) =>
            (string.IsNullOrWhiteSpace(card.Approver), string.IsNullOrWhiteSpace(card.Link));

        /// <summary>The find box (4435A): the number, title, owner or notes hold the text.</summary>
        public static bool Matches(Card card, string find) =>
            string.IsNullOrWhiteSpace(find) || new[] { card.Number, card.Title, card.Owner, card.Notes }
                .Any(v => v.Contains(find.Trim(), StringComparison.CurrentCultureIgnoreCase));

        /// <summary>Moves a card. Returns why it was refused, or null when it moved (or was already there).</summary>
        public static string? Move(Card card, string column, DateTime now)
        {
            if (!BoardColumns.All.Contains(column)) return "There is no such column.";
            if (card.Column == column) return null;
            if (column == BoardColumns.Released && Missing(card) != (false, false))
                return "A card needs an approver and a linked PR or commit before it moves to Released.";
            Log(card, now, card.Column + " to " + column);
            card.Column = column;
            return null;
        }
    }
}
