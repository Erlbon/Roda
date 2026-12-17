// Roda addition (16 Dec 2026, card 3196A). Licensed under the Apache License 2.0.
// CSV export and import of the flat columns (the history stays in the JSON). An import adds new cards, updates
// changed ones by number, and writes the change to each card's history. A column change in the file goes through
// the same move rule as the window, so the CSV cannot skip the approver check.
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using Roda.Clipboard;

namespace Roda.Board
{
    public sealed class ImportResult
    {
        public int Added { get; set; }
        public int Updated { get; set; }
        public int Skipped { get; set; }
        public List<string> Refused { get; } = new List<string>();
    }

    public static class BoardCsv
    {
        private static readonly string[] Header = { "Number", "Title", "Column", "Owner", "Risk", "Approver", "Link", "Effort", "Notes" };

        public static string Export(Board board)
        {
            var sb = new StringBuilder();
            sb.Append(CsvCodec.FormatRow(Header)).Append("\r\n");
            foreach (var c in board.Cards)
                sb.Append(CsvCodec.FormatRow(new[] { c.Number, c.Title, c.Column, c.Owner, c.Risk, c.Approver, c.Link, c.Effort, c.Notes })).Append("\r\n");
            return sb.ToString();
        }

        public static ImportResult Import(Board board, string csv, DateTime now)
        {
            var result = new ImportResult();
            var rows = CsvCodec.Parse(csv.TrimStart('﻿'));
            if (rows.Count == 0) return result;
            var index = new Dictionary<string, int>(StringComparer.OrdinalIgnoreCase);
            for (int h = 0; h < rows[0].Count; h++)
            {
                string name = rows[0][h].Trim();
                if (name.Length > 0) index.TryAdd(name, h);
            }
            string Get(List<string> row, string name) => index.TryGetValue(name, out int i) && i < row.Count ? row[i] : "";

            foreach (var row in rows.Skip(1))
            {
                string number = Get(row, "Number").Trim();
                if (number.Length == 0) { result.Skipped++; continue; }

                var card = BoardOps.Find(board, number);
                bool isNew = card == null;
                if (isNew)
                {
                    string? error = BoardOps.Add(board, number, Get(row, "Title"), now, out card);
                    if (error != null) { result.Refused.Add(number + ": " + error); continue; }
                }

                var changed = new List<string>();
                void Set(string name, string value, Action<string> assign, string current)
                {
                    if (!index.ContainsKey(name) || value == current) return;
                    assign(value);
                    changed.Add(name);
                }
                var c = card!;
                if (Get(row, "Title").Trim().Length > 0) Set("Title", Get(row, "Title"), v => c.Title = v, c.Title);
                Set("Owner", Get(row, "Owner"), v => c.Owner = v, c.Owner);
                Set("Risk", Get(row, "Risk"), v => c.Risk = v, c.Risk);
                Set("Approver", Get(row, "Approver"), v => c.Approver = v, c.Approver);
                Set("Link", Get(row, "Link"), v => c.Link = v, c.Link);
                Set("Effort", Get(row, "Effort"), v => c.Effort = v, c.Effort);
                Set("Notes", Get(row, "Notes"), v => c.Notes = v, c.Notes);

                string column = Get(row, "Column").Trim();
                string before = c.Column;
                if (column.Length > 0)
                {
                    string? refused = BoardOps.Move(c, column, now);
                    if (refused != null) result.Refused.Add(number + ": " + refused);
                }

                if (changed.Count > 0) BoardOps.Log(c, now, "Changed by CSV import: " + string.Join(", ", changed));
                if (isNew) result.Added++;
                else if (changed.Count > 0 || c.Column != before) result.Updated++;
            }
            return result;
        }
    }
}
