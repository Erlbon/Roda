// Roda addition (13 Dec 2026, ROADMAP 1643A, 2926A). Licensed under the Apache License 2.0.
// Process-name exclusion logic modeled on Jeric-X/SyncClipboard ClipboardOwnerFilterHelper
// (Copyright (c) 2022 JericX, MIT License; see THIRD-PARTY-NOTICES.md).
using System;
using System.Collections.Generic;
using System.IO;

namespace Roda.Clipboard
{
    public static class ClipboardPrivacyFilter
    {
        public static bool ShouldExclude(ClipboardCapture capture, ClipboardHistoryOptions options, out string reason)
        {
            if (capture == null)
            {
                reason = "null";
                return true;
            }
            options ??= new ClipboardHistoryOptions();

            if (options.HonorWindowsPrivacyFlags)
            {
                if (capture.ExcludeFromMonitor)
                {
                    reason = "ExcludeClipboardContentFromMonitorProcessing";
                    return true;
                }
                if (!capture.CanIncludeInHistory)
                {
                    reason = "CanIncludeInClipboardHistory=0";
                    return true;
                }
            }

            if (options.ExcludedApps != null && options.ExcludedApps.Count > 0)
            {
                string appStem = NormalizeProcessName(capture.SourceApp);
                string exeStem = NormalizeProcessName(capture.SourceExePath);

                foreach (string raw in options.ExcludedApps)
                {
                    string rule = NormalizeProcessName(raw);
                    if (string.IsNullOrEmpty(rule)) continue;
                    if ((!string.IsNullOrEmpty(appStem) && string.Equals(appStem, rule, StringComparison.OrdinalIgnoreCase))
                        || (!string.IsNullOrEmpty(exeStem) && string.Equals(exeStem, rule, StringComparison.OrdinalIgnoreCase)))
                    {
                        reason = $"excluded-app:{rule}";
                        return true;
                    }
                }
            }

            reason = "";
            return false;
        }

        public static string NormalizeProcessName(string? nameOrPath)
        {
            if (string.IsNullOrWhiteSpace(nameOrPath)) return "";
            string trimmed = nameOrPath.Trim();
            string file = trimmed;
            int slash = trimmed.LastIndexOfAny(new[] { '\\', '/' });
            if (slash >= 0 && slash < trimmed.Length - 1)
            {
                file = trimmed.Substring(slash + 1);
            }
            if (file.EndsWith(".exe", StringComparison.OrdinalIgnoreCase))
            {
                file = file.Substring(0, file.Length - 4);
            }
            return file.Trim();
        }

        public static string[] ParseAppList(string? text)
        {
            if (string.IsNullOrWhiteSpace(text)) return Array.Empty<string>();
            var list = new List<string>();
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);
            foreach (string part in text.Split(new[] { ',', ';', '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
            {
                string norm = NormalizeProcessName(part);
                if (!string.IsNullOrEmpty(norm) && seen.Add(norm))
                {
                    list.Add(norm);
                }
            }
            return list.ToArray();
        }
    }
}
