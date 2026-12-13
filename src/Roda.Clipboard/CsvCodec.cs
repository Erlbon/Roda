// Roda addition (13 Dec 2026, ROADMAP 1643A, 2924A). Licensed under the Apache License 2.0.
// Strict RFC-4180 CSV encoder and decoder for history.csv: preserves embedded CR/LF, commas, double quotes,
// Unicode, and empty trailing fields so every copy round-trips losslessly while remaining human-readable.
using System;
using System.Collections.Generic;
using System.Text;

namespace Roda.Clipboard
{
    public static class CsvCodec
    {
        public static string FormatRow(IReadOnlyList<string?> fields)
        {
            if (fields == null) throw new ArgumentNullException(nameof(fields));
            var sb = new StringBuilder(fields.Count * 16);
            for (int i = 0; i < fields.Count; i++)
            {
                if (i > 0) sb.Append(',');
                AppendField(sb, fields[i] ?? "");
            }
            return sb.ToString();
        }

        private static void AppendField(StringBuilder sb, string value)
        {
            bool needsQuotes = false;
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == ',' || c == '"' || c == '\r' || c == '\n')
                {
                    needsQuotes = true;
                    break;
                }
            }

            if (!needsQuotes)
            {
                sb.Append(value);
                return;
            }

            sb.Append('"');
            for (int i = 0; i < value.Length; i++)
            {
                char c = value[i];
                if (c == '"') sb.Append("\"\"");
                else sb.Append(c);
            }
            sb.Append('"');
        }

        public static List<List<string>> Parse(string content)
        {
            var rows = new List<List<string>>();
            if (string.IsNullOrEmpty(content)) return rows;

            int index = content[0] == '\uFEFF' ? 1 : 0;
            int length = content.Length;

            while (index < length)
            {
                var row = new List<string>();
                while (true)
                {
                    if (index < length && content[index] == '"')
                    {
                        index++; // opening quote
                        var sb = new StringBuilder();
                        while (index < length)
                        {
                            char c = content[index++];
                            if (c == '"')
                            {
                                if (index < length && content[index] == '"')
                                {
                                    sb.Append('"');
                                    index++;
                                }
                                else
                                {
                                    break; // closing quote
                                }
                            }
                            else
                            {
                                sb.Append(c);
                            }
                        }
                        row.Add(sb.ToString());

                        // Skip any stray characters up to delimiter/newline for robustness on hand-edited CSVs
                        while (index < length && content[index] != ',' && content[index] != '\r' && content[index] != '\n')
                        {
                            index++;
                        }
                    }
                    else
                    {
                        int start = index;
                        while (index < length && content[index] != ',' && content[index] != '\r' && content[index] != '\n')
                        {
                            index++;
                        }
                        row.Add(content.Substring(start, index - start));
                    }

                    if (index < length && content[index] == ',')
                    {
                        index++;
                        // Trailing comma at EOF/EOL means one empty field follows
                        if (index >= length || content[index] == '\r' || content[index] == '\n')
                        {
                            row.Add("");
                            break;
                        }
                        continue;
                    }

                    break;
                }

                if (index < length && content[index] == '\r') index++;
                if (index < length && content[index] == '\n') index++;

                // Ignore completely blank trailing line
                if (row.Count == 1 && row[0].Length == 0 && index >= length)
                {
                    break;
                }
                rows.Add(row);
            }

            return rows;
        }
    }
}
