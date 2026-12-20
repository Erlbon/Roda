// Roda addition (20 Dec 2026, Milestone A phone backups, Slice 2, cards 3873A-3876A). Licensed under the Apache License 2.0.
// Pure parsers and exporters for Android structured backup data:
// - Contacts -> vCard 3.0 (Contacts/contacts.vcf) + CSV
// - Messages (SMS & MMS) -> browsable HTML (Messages/messages.html) + CSV
// - Call history -> CSV (Calls/call-history.csv)
// - Installed app list -> CSV (Apps/installed-apps.csv)
// Also detects OEM / Android permission blocks cleanly so partial backups report exact skipped categories honestly.
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Net;
using System.Text;
using System.Text.RegularExpressions;

namespace Roda.Machines
{
    /// <summary>One structured category export returned by an <see cref="IPhoneBackupProvider"/>.</summary>
    public sealed class PhoneStructuredExport
    {
        public PhoneBackupCategory Category { get; init; }

        /// <summary>True when the phone/OEM refused to share this category (never fails the whole backup).</summary>
        public bool Blocked { get; init; }

        /// <summary>Plain-English reason shown in summary.html when Blocked is true.</summary>
        public string Note { get; init; }

        /// <summary>Files to save into the snapshot folder (relative path -> UTF-8 bytes).</summary>
        public List<(string RelativePath, byte[] Content)> Artifacts { get; init; } = new List<(string, byte[])>();
    }

    public sealed class PhoneContactRecord
    {
        public string Id { get; init; }
        public string Name { get; set; }
        public List<string> Phones { get; } = new List<string>();
        public List<string> Emails { get; } = new List<string>();
        public string Organization { get; set; }
    }

    public sealed class PhoneMessageRecord
    {
        public string Address { get; init; }
        public DateTime TimestampUtc { get; init; }
        public string Direction { get; init; }   // "Received" or "Sent"
        public string Kind { get; init; }        // "SMS" or "MMS"
        public string Body { get; init; }
    }

    public sealed class PhoneCallRecord
    {
        public string Number { get; init; }
        public string Name { get; init; }
        public DateTime TimestampUtc { get; init; }
        public int DurationSeconds { get; init; }
        public string Direction { get; init; }
    }

    /// <summary>Pure parsers and exporters for Android content-provider queries and app lists.</summary>
    public static class PhoneStructuredParse
    {
        private static readonly Regex RowStart = new Regex(@"^Row:\s+\d+\s+", RegexOptions.Compiled);

        /// <summary>True when "adb shell content query" failed because Android/OEM blocked shell access.</summary>
        public static bool IsBlockedOutput(string output)
        {
            if (string.IsNullOrWhiteSpace(output)) return false;
            return output.Contains("SecurityException", StringComparison.OrdinalIgnoreCase)
                || output.Contains("Permission Denial", StringComparison.OrdinalIgnoreCase)
                || output.Contains("requires android.permission.", StringComparison.OrdinalIgnoreCase)
                || output.Contains("Could not find provider", StringComparison.OrdinalIgnoreCase)
                || output.Contains("Error while accessing provider", StringComparison.OrdinalIgnoreCase)
                || output.Contains("Unknown URL", StringComparison.OrdinalIgnoreCase);
        }

        /// <summary>
        /// Parses "adb shell content query --projection k1:k2:k3" rows.
        /// Handles commas and newlines inside values (especially when free-text fields such as "body" are projected last).
        /// </summary>
        public static IReadOnlyList<Dictionary<string, string>> ParseContentQuery(string output, IReadOnlyList<string> projectedKeys)
        {
            var rows = new List<Dictionary<string, string>>();
            if (string.IsNullOrWhiteSpace(output) || projectedKeys == null || projectedKeys.Count == 0)
                return rows;

            // Group multi-line values onto their owning "Row: N ..." record.
            var rawRecords = new List<string>();
            var current = new StringBuilder();
            foreach (string line in output.Replace("\r\n", "\n").Split('\n'))
            {
                if (RowStart.IsMatch(line))
                {
                    if (current.Length > 0) rawRecords.Add(current.ToString());
                    current.Clear();
                    current.Append(RowStart.Replace(line, "", 1));
                }
                else if (current.Length > 0)
                {
                    current.Append('\n').Append(line);
                }
            }
            if (current.Length > 0) rawRecords.Add(current.ToString());

            foreach (string record in rawRecords)
            {
                var map = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
                // Find the position of each projected key in order.
                var positions = new List<(string Key, int Start, int ValueStart)>();
                int searchFrom = 0;
                foreach (string key in projectedKeys)
                {
                    string marker = positions.Count == 0 ? key + "=" : ", " + key + "=";
                    int idx = record.IndexOf(marker, searchFrom, StringComparison.Ordinal);
                    if (idx < 0 && positions.Count > 0)
                    {
                        // Also tolerate missing space or re-ordered key.
                        string bare = key + "=";
                        if (record.StartsWith(bare, StringComparison.Ordinal)) idx = 0;
                    }
                    if (idx >= 0)
                    {
                        int valStart = idx + marker.Length;
                        positions.Add((key, idx, valStart));
                        searchFrom = valStart;
                    }
                }

                for (int i = 0; i < positions.Count; i++)
                {
                    int valStart = positions[i].ValueStart;
                    int valEnd = i + 1 < positions.Count ? positions[i + 1].Start : record.Length;
                    string val = record.Substring(valStart, Math.Max(0, valEnd - valStart)).TrimEnd('\r', '\n');
                    map[positions[i].Key] = string.Equals(val, "NULL", StringComparison.Ordinal) ? "" : val;
                }
                if (map.Count > 0) rows.Add(map);
            }
            return rows;
        }

        /// <summary>Builds contact records from "content://com.android.contacts/data".</summary>
        public static IReadOnlyList<PhoneContactRecord> ParseContacts(string output)
        {
            var rows = ParseContentQuery(output, new[] { "contact_id", "display_name", "mimetype", "data1" });
            var byId = new Dictionary<string, PhoneContactRecord>(StringComparer.Ordinal);
            var order = new List<PhoneContactRecord>();

            foreach (var row in rows)
            {
                row.TryGetValue("contact_id", out string id);
                if (string.IsNullOrWhiteSpace(id)) continue;
                if (!byId.TryGetValue(id, out var contact))
                {
                    contact = new PhoneContactRecord { Id = id };
                    byId[id] = contact;
                    order.Add(contact);
                }

                if (row.TryGetValue("display_name", out string name) && !string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(contact.Name))
                    contact.Name = name.Trim();

                row.TryGetValue("mimetype", out string mime);
                row.TryGetValue("data1", out string val);
                val = val?.Trim();
                if (string.IsNullOrEmpty(val)) continue;

                if (string.Equals(mime, "vnd.android.cursor.item/phone_v2", StringComparison.Ordinal))
                {
                    if (!contact.Phones.Contains(val, StringComparer.Ordinal)) contact.Phones.Add(val);
                }
                else if (string.Equals(mime, "vnd.android.cursor.item/email_v2", StringComparison.Ordinal))
                {
                    if (!contact.Emails.Contains(val, StringComparer.OrdinalIgnoreCase)) contact.Emails.Add(val);
                }
                else if (string.Equals(mime, "vnd.android.cursor.item/organization", StringComparison.Ordinal))
                {
                    if (string.IsNullOrWhiteSpace(contact.Organization)) contact.Organization = val;
                }
            }
            return order;
        }

        /// <summary>Renders contacts as standard vCard 3.0 (.vcf), importable by Android, iOS, and desktop clients.</summary>
        public static string RenderVCard(IReadOnlyList<PhoneContactRecord> contacts)
        {
            var sb = new StringBuilder();
            foreach (var c in contacts ?? Array.Empty<PhoneContactRecord>())
            {
                string fn = string.IsNullOrWhiteSpace(c.Name)
                    ? (c.Phones.FirstOrDefault() ?? c.Emails.FirstOrDefault() ?? "Unnamed")
                    : c.Name;
                sb.Append("BEGIN:VCARD\r\n");
                sb.Append("VERSION:3.0\r\n");
                sb.Append("FN:").Append(EscapeVCard(fn)).Append("\r\n");
                if (!string.IsNullOrWhiteSpace(c.Organization))
                    sb.Append("ORG:").Append(EscapeVCard(c.Organization)).Append("\r\n");
                foreach (string tel in c.Phones)
                    sb.Append("TEL;TYPE=CELL:").Append(EscapeVCard(tel)).Append("\r\n");
                foreach (string email in c.Emails)
                    sb.Append("EMAIL:").Append(EscapeVCard(email)).Append("\r\n");
                sb.Append("END:VCARD\r\n");
            }
            return sb.ToString();
        }

        public static string RenderContactsCsv(IReadOnlyList<PhoneContactRecord> contacts)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Name,Phones,Emails,Organization");
            foreach (var c in contacts ?? Array.Empty<PhoneContactRecord>())
            {
                sb.Append(Csv(c.Name)).Append(',')
                  .Append(Csv(string.Join("; ", c.Phones))).Append(',')
                  .Append(Csv(string.Join("; ", c.Emails))).Append(',')
                  .AppendLine(Csv(c.Organization));
            }
            return sb.ToString();
        }

        /// <summary>Parses SMS rows from "content://sms" (projection: address:date:type:body).</summary>
        public static IReadOnlyList<PhoneMessageRecord> ParseSms(string output)
        {
            var rows = ParseContentQuery(output, new[] { "address", "date", "type", "body" });
            var list = new List<PhoneMessageRecord>(rows.Count);
            foreach (var row in rows)
            {
                row.TryGetValue("address", out string addr);
                row.TryGetValue("date", out string dateStr);
                row.TryGetValue("type", out string typeStr);
                row.TryGetValue("body", out string body);
                DateTime ts = ParseMillis(dateStr);
                string dir = typeStr == "2" ? "Sent" : "Received";
                list.Add(new PhoneMessageRecord
                {
                    Address = string.IsNullOrWhiteSpace(addr) ? "Unknown" : addr.Trim(),
                    TimestampUtc = ts,
                    Direction = dir,
                    Kind = "SMS",
                    Body = body ?? "",
                });
            }
            return list;
        }

        /// <summary>Parses MMS metadata + text/plain parts into message records.</summary>
        public static IReadOnlyList<PhoneMessageRecord> ParseMms(string mmsOutput, string partsOutput)
        {
            var mmsRows = ParseContentQuery(mmsOutput, new[] { "_id", "date", "msg_box", "sub" });
            var partRows = ParseContentQuery(partsOutput, new[] { "mid", "ct", "text" });

            var textByMid = new Dictionary<string, List<string>>(StringComparer.Ordinal);
            foreach (var p in partRows)
            {
                p.TryGetValue("mid", out string mid);
                p.TryGetValue("ct", out string ct);
                p.TryGetValue("text", out string text);
                if (string.IsNullOrWhiteSpace(mid) || string.IsNullOrWhiteSpace(text)) continue;
                if (!string.Equals(ct, "text/plain", StringComparison.OrdinalIgnoreCase)) continue;
                if (!textByMid.TryGetValue(mid, out var parts)) { parts = new List<string>(); textByMid[mid] = parts; }
                parts.Add(text);
            }

            var list = new List<PhoneMessageRecord>();
            foreach (var m in mmsRows)
            {
                m.TryGetValue("_id", out string id);
                m.TryGetValue("date", out string dateStr);
                m.TryGetValue("msg_box", out string box);
                m.TryGetValue("sub", out string sub);
                if (string.IsNullOrWhiteSpace(id)) continue;

                textByMid.TryGetValue(id, out var parts);
                string body = parts != null && parts.Count > 0 ? string.Join("\n", parts) : (sub ?? "");
                if (string.IsNullOrWhiteSpace(body)) body = "(Attachment)";

                // Android MMS date column is in Unix seconds (unlike SMS which is milliseconds).
                DateTime ts = long.TryParse(dateStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out long sec) && sec > 0
                    ? DateTimeOffset.FromUnixTimeSeconds(sec).UtcDateTime
                    : DateTime.UnixEpoch;

                list.Add(new PhoneMessageRecord
                {
                    Address = "MMS #" + id,
                    TimestampUtc = ts,
                    Direction = box == "2" ? "Sent" : "Received",
                    Kind = "MMS",
                    Body = body,
                });
            }
            return list;
        }

        public static string RenderMessagesCsv(IReadOnlyList<PhoneMessageRecord> messages)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Date,Direction,Kind,Contact,Message");
            foreach (var m in (messages ?? Array.Empty<PhoneMessageRecord>()).OrderBy(x => x.TimestampUtc))
            {
                sb.Append(Csv(FormatTimestamp(m.TimestampUtc))).Append(',')
                  .Append(Csv(m.Direction)).Append(',')
                  .Append(Csv(m.Kind)).Append(',')
                  .Append(Csv(m.Address)).Append(',')
                  .AppendLine(Csv(m.Body));
            }
            return sb.ToString();
        }

        public static string RenderMessagesHtml(string phoneName, IReadOnlyList<PhoneMessageRecord> messages)
        {
            string phone = WebUtility.HtmlEncode(string.IsNullOrWhiteSpace(phoneName) ? "Your phone" : phoneName);
            var ordered = (messages ?? Array.Empty<PhoneMessageRecord>()).OrderBy(x => x.TimestampUtc).ToList();
            var sb = new StringBuilder();
            sb.AppendLine("<!DOCTYPE html>");
            sb.AppendLine("<html lang=\"en\"><head><meta charset=\"utf-8\">");
            sb.AppendLine($"<title>Messages — {phone}</title>");
            sb.AppendLine("<style>");
            sb.AppendLine("body{margin:0;padding:24px;background:#E2E4E8;color:#1D2330;font-family:'Jost','Segoe UI',system-ui,sans-serif;font-size:14px;line-height:1.45;}");
            sb.AppendLine(".wrap{max-width:780px;margin:0 auto;background:#F2F3F5;border:1px solid #8E949C;padding:20px 24px;}");
            sb.AppendLine("h1{margin:0 0 4px;font-size:22px;}.meta{color:#5A616C;font-size:12px;margin-bottom:14px;}");
            sb.AppendLine(".msg{padding:8px 10px;border-bottom:1px solid #CFD2D7;}.msg-head{font-size:12px;color:#5A616C;margin-bottom:2px;}.msg-body{white-space:pre-wrap;}");
            sb.AppendLine("</style></head><body><div class=\"wrap\">");
            sb.AppendLine($"<h1>Messages: {phone}</h1>");
            sb.AppendLine($"<div class=\"meta\">{ordered.Count.ToString(CultureInfo.InvariantCulture)} messages saved</div>");
            foreach (var m in ordered)
            {
                sb.AppendLine("<div class=\"msg\">");
                sb.AppendLine($"<div class=\"msg-head\"><strong>{WebUtility.HtmlEncode(m.Address)}</strong> · {WebUtility.HtmlEncode(m.Direction)} · {WebUtility.HtmlEncode(m.Kind)} · {WebUtility.HtmlEncode(FormatTimestamp(m.TimestampUtc))}</div>");
                sb.AppendLine($"<div class=\"msg-body\">{WebUtility.HtmlEncode(m.Body)}</div>");
                sb.AppendLine("</div>");
            }
            sb.AppendLine("</div></body></html>");
            return sb.ToString();
        }

        /// <summary>Parses call history from "content://call_log/calls" (projection: number:name:date:duration:type).</summary>
        public static IReadOnlyList<PhoneCallRecord> ParseCallLog(string output)
        {
            var rows = ParseContentQuery(output, new[] { "number", "name", "date", "duration", "type" });
            var list = new List<PhoneCallRecord>(rows.Count);
            foreach (var row in rows)
            {
                row.TryGetValue("number", out string number);
                row.TryGetValue("name", out string name);
                row.TryGetValue("date", out string dateStr);
                row.TryGetValue("duration", out string durStr);
                row.TryGetValue("type", out string typeStr);
                int.TryParse(durStr, NumberStyles.Integer, CultureInfo.InvariantCulture, out int dur);

                string dir = typeStr switch
                {
                    "1" => "Incoming",
                    "2" => "Outgoing",
                    "3" => "Missed",
                    "4" => "Voicemail",
                    "5" => "Rejected",
                    "6" => "Blocked",
                    _ => "Other",
                };

                list.Add(new PhoneCallRecord
                {
                    Number = string.IsNullOrWhiteSpace(number) ? "Unknown" : number.Trim(),
                    Name = name?.Trim() ?? "",
                    TimestampUtc = ParseMillis(dateStr),
                    DurationSeconds = Math.Max(0, dur),
                    Direction = dir,
                });
            }
            return list;
        }

        public static string RenderCallLogCsv(IReadOnlyList<PhoneCallRecord> calls)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Date,Direction,Number,Name,DurationSeconds");
            foreach (var c in (calls ?? Array.Empty<PhoneCallRecord>()).OrderByDescending(x => x.TimestampUtc))
            {
                sb.Append(Csv(FormatTimestamp(c.TimestampUtc))).Append(',')
                  .Append(Csv(c.Direction)).Append(',')
                  .Append(Csv(c.Number)).Append(',')
                  .Append(Csv(c.Name)).Append(',')
                  .AppendLine(c.DurationSeconds.ToString(CultureInfo.InvariantCulture));
            }
            return sb.ToString();
        }

        /// <summary>Renders the installed app list as RFC-4180 CSV (names, package IDs, user vs built-in).</summary>
        public static string RenderAppListCsv(IReadOnlyList<PhoneApp> apps)
        {
            var sb = new StringBuilder();
            sb.AppendLine("Name,Package,Kind");
            foreach (var app in (apps ?? Array.Empty<PhoneApp>()).OrderBy(a => a.Name ?? a.Package, StringComparer.OrdinalIgnoreCase))
            {
                sb.Append(Csv(string.IsNullOrWhiteSpace(app.Name) ? app.Package : app.Name)).Append(',')
                  .Append(Csv(app.Package)).Append(',')
                  .AppendLine(app.System ? "Built-in" : "Installed");
            }
            return sb.ToString();
        }

        private static DateTime ParseMillis(string value) =>
            long.TryParse(value, NumberStyles.Integer, CultureInfo.InvariantCulture, out long ms) && ms > 0
                ? DateTimeOffset.FromUnixTimeMilliseconds(ms).UtcDateTime
                : DateTime.UnixEpoch;

        private static string FormatTimestamp(DateTime utc) =>
            utc > DateTime.UnixEpoch
                ? utc.ToLocalTime().ToString("yyyy-MM-dd HH:mm:ss", CultureInfo.InvariantCulture)
                : "";

        private static string EscapeVCard(string text) =>
            (text ?? "").Replace("\\", "\\\\").Replace("\r\n", "\\n").Replace("\n", "\\n").Replace(";", "\\;").Replace(",", "\\,");

        private static string Csv(string value)
        {
            string s = value ?? "";
            if (s.IndexOfAny(new[] { ',', '"', '\r', '\n' }) < 0) return s;
            return "\"" + s.Replace("\"", "\"\"") + "\"";
        }
    }
}
