// Roda addition (13 Dec 2026, ROADMAP 1643A, 2923A-2926A). Licensed under the Apache License 2.0.
using System;
using System.Collections.Generic;

namespace Roda.Clipboard
{
    /// <summary>The kind of payload stored in one clipboard history entry (2923A).</summary>
    public enum ClipboardItemKind
    {
        Text,
        Image,
        Files
    }

    /// <summary>Filter tabs for the clipboard history pop-up.</summary>
    public enum ClipboardFilter
    {
        All,
        Pinned,
        Images,
        Text,
        Files
    }

    /// <summary>One row in history.csv (2924A).</summary>
    public sealed class ClipboardEntry
    {
        public string Id { get; init; } = "";
        public ClipboardItemKind Kind { get; init; }
        public string Hash { get; init; } = "";
        public DateTimeOffset CreatedUtc { get; init; }
        public DateTimeOffset LastAccessedUtc { get; set; }
        public bool Pinned { get; set; }
        public string SourceApp { get; set; } = "";
        /// <summary>UTF-8 byte length for Text, PNG byte length for Image, or item count for Files.</summary>
        public long Size { get; init; }
        /// <summary>Optional filename under blobs/ (e.g. img_abc.png, txt_abc.txt, files_abc.txt).</summary>
        public string BlobFile { get; init; } = "";
        /// <summary>Full text when small enough to stay inline in CSV, summary for spilled text/images, or newline-separated paths for Files.</summary>
        public string Preview { get; init; } = "";
    }

    /// <summary>Raw snapshot captured from the OS clipboard before hashing, filtering, and persistence.</summary>
    public sealed class ClipboardCapture
    {
        public ClipboardItemKind Kind { get; init; }
        public string? Text { get; init; }
        public byte[]? PngBytes { get; init; }
        public int ImageWidth { get; init; }
        public int ImageHeight { get; init; }
        /// <summary>Optional deterministic pixel-buffer SHA-256 hex computed by the platform image codec.</summary>
        public string? PixelHash { get; init; }
        public IReadOnlyList<string>? FilePaths { get; init; }
        public string SourceApp { get; init; } = "";
        public string SourceExePath { get; init; } = "";
        /// <summary>True when the clipboard contains ExcludeClipboardContentFromMonitorProcessing.</summary>
        public bool ExcludeFromMonitor { get; init; }
        /// <summary>False when CanIncludeInClipboardHistory is explicitly 0.</summary>
        public bool CanIncludeInHistory { get; init; } = true;
    }

    /// <summary>User-configurable retention and privacy options (2925A, 2926A).</summary>
    public sealed class ClipboardHistoryOptions
    {
        public const int DefaultMaxItems = 200;
        public const int DefaultRetentionDays = 30;
        public const int DefaultLargeTextThresholdChars = 8192;

        public static readonly string[] DefaultExcludedApps =
        {
            "KeePass",
            "KeePassXC",
            "Bitwarden",
            "1Password"
        };

        public int MaxItems { get; set; } = DefaultMaxItems;
        public int RetentionDays { get; set; } = DefaultRetentionDays;
        public int LargeTextThresholdChars { get; set; } = DefaultLargeTextThresholdChars;
        public bool HonorWindowsPrivacyFlags { get; set; } = true;
        public IReadOnlyList<string> ExcludedApps { get; set; } = DefaultExcludedApps;
    }
}
