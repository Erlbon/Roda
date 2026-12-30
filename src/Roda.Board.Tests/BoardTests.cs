using System;
using System.IO;
using System.Linq;
using Roda.Board;
using Xunit;

namespace Roda.Board.Tests
{
    public class BoardTests
    {
        private static readonly DateTime Now = new DateTime(2026, 12, 16, 14, 0, 0);

        private static Card NewCard(Board board, string number = "3190A", string title = "A card")
        {
            Assert.Null(BoardOps.Add(board, number, title, Now, out var card));
            return card!;
        }

        [Fact]
        public void Released_is_refused_until_approver_and_link_are_filled_in()
        {
            var card = NewCard(new Board());
            Assert.Null(BoardOps.Move(card, BoardColumns.Built, Now));

            Assert.NotNull(BoardOps.Move(card, BoardColumns.Released, Now));
            Assert.Equal(BoardColumns.Built, card.Column);

            card.Approver = "Erlbon";
            Assert.NotNull(BoardOps.Move(card, BoardColumns.Released, Now));
            card.Link = "PR 123";
            Assert.Null(BoardOps.Move(card, BoardColumns.Released, Now));
            Assert.Equal(BoardColumns.Released, card.Column);
            Assert.Equal("Built to Released", card.History.Last().Text);
        }

        [Fact]
        public void The_next_number_follows_the_highest_and_the_find_box_reads_number_title_owner_and_notes()
        {
            var board = new Board();
            Assert.Equal("1", BoardOps.NextNumber(board));
            NewCard(board, "3190B-3197B");
            var card = NewCard(board, "4401A", "Due dates");
            NewCard(board, "NEW-1");
            Assert.Equal("4402A", BoardOps.NextNumber(board));
            NewCard(board, "4402A-4410B");   // a range counts to its end
            Assert.Equal("4411A", BoardOps.NextNumber(board));

            card.Notes = "Ask Kim";
            Assert.True(BoardOps.Matches(card, " kim "));
            Assert.True(BoardOps.Matches(card, "due"));
            Assert.False(BoardOps.Matches(card, "3190"));
        }

        [Fact]
        public void A_number_is_used_once()
        {
            var board = new Board();
            NewCard(board, "3190A");
            Assert.NotNull(BoardOps.Add(board, "3190a", "Again", Now, out _));
            Assert.Single(board.Cards);
        }

        [Fact]
        public void The_file_round_trips_and_a_missing_file_is_an_empty_board()
        {
            string dir = Path.Combine(Path.GetTempPath(), "RodaBoardTests-" + Guid.NewGuid().ToString("N"));
            try
            {
                string path = Path.Combine(dir, "board.json");
                Assert.Empty(BoardStore.Load(path).Cards);

                var board = new Board { Name = "Roda" };
                var card = NewCard(board);
                card.Notes = "line one\nline two";
                BoardOps.Move(card, BoardColumns.Decided, Now);
                BoardStore.Save(path, board);

                var back = BoardStore.Load(path);
                Assert.Equal("Roda", back.Name);
                Assert.Equal("line one\nline two", back.Cards[0].Notes);
                Assert.Equal(2, back.Cards[0].History.Count);
                Assert.False(File.Exists(path + ".tmp"));
            }
            finally
            {
                if (Directory.Exists(dir)) Directory.Delete(dir, true);
            }
        }

        [Fact]
        public void Csv_export_then_import_keeps_commas_quotes_and_line_breaks()
        {
            var board = new Board();
            var card = NewCard(board);
            card.Notes = "a, \"b\"\nc";
            string csv = BoardCsv.Export(board);

            var other = new Board();
            var result = BoardCsv.Import(other, csv, Now);
            Assert.Equal(1, result.Added);
            Assert.Equal("a, \"b\"\nc", other.Cards[0].Notes);
        }

        [Fact]
        public void Csv_import_adds_updates_and_writes_history()
        {
            var board = new Board();
            NewCard(board, "3190A", "Old title");
            string csv = "Number,Title,Column,Owner\r\n3190A,New title,Decided,Erlbon\r\n3191A,Second,,\r\n,No number,,\r\n";

            var result = BoardCsv.Import(board, csv, Now);

            Assert.Equal(1, result.Added);
            Assert.Equal(1, result.Updated);
            Assert.Equal(1, result.Skipped);
            var first = BoardOps.Find(board, "3190A")!;
            Assert.Equal("New title", first.Title);
            Assert.Equal(BoardColumns.Decided, first.Column);
            Assert.Contains(first.History, h => h.Text.StartsWith("Changed by CSV import"));
        }

        [Fact]
        public void Csv_import_survives_empty_and_repeated_headers_and_keeps_a_title_when_the_cell_is_empty()
        {
            var board = new Board();
            NewCard(board, "3190A", "Old title");

            var result = BoardCsv.Import(board, "Number,Title,Title,Owner,,\r\n3190A,,Other,Erlbon,,\r\n", Now);

            Assert.Equal(1, result.Updated);
            Assert.Equal("Old title", board.Cards[0].Title);
            Assert.Equal("Erlbon", board.Cards[0].Owner);
        }

        [Fact]
        public void Csv_import_cannot_skip_the_Released_rule()
        {
            var board = new Board();
            NewCard(board);
            var result = BoardCsv.Import(board, "Number,Column\r\n3190A,Released\r\n", Now);

            Assert.Single(result.Refused);
            Assert.Equal(BoardColumns.Idea, board.Cards[0].Column);

            result = BoardCsv.Import(board, "Number,Column,Approver,Link\r\n3190A,Released,Erlbon,PR 1\r\n", Now);
            Assert.Empty(result.Refused);
            Assert.Equal(BoardColumns.Released, board.Cards[0].Column);
        }
    }
}
