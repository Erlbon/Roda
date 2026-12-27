// Roda addition (16 Dec 2026, card 3192A). Licensed under the Apache License 2.0.
// Reads and writes one board.json. The file is written to a temporary file first and swapped in, so a crash
// never leaves half a board.
using System.IO;
using System.Text.Json;

namespace Roda.Board
{
    public static class BoardStore
    {
        private static readonly JsonSerializerOptions Options = new JsonSerializerOptions
        {
            WriteIndented = true,
            PropertyNamingPolicy = JsonNamingPolicy.CamelCase,
            PropertyNameCaseInsensitive = true,
        };

        /// <summary>The board in the file, or a new empty one when the file does not exist yet.</summary>
        public static Board Load(string path)
        {
            if (!File.Exists(path)) return new Board { Name = Path.GetFileNameWithoutExtension(path) };
            return JsonSerializer.Deserialize<Board>(File.ReadAllText(path), Options) ?? new Board();
        }

        public static void Save(string path, Board board)
        {
            string dir = Path.GetDirectoryName(path) ?? "";
            if (dir.Length > 0) Directory.CreateDirectory(dir);
            string temp = path + ".tmp";
            using (FileStream file = File.Create(temp))
            {
                JsonSerializer.Serialize(file, board, Options);
                file.Flush(flushToDisk: true);   // on the disk before the move, or a power cut can leave an empty board
            }
            File.Move(temp, path, overwrite: true);
        }
    }
}
