// Roda addition (new file, not part of Cairo Shell v0.4.434). Licensed under the Apache License 2.0.
// 12 Dec 2026, card 2833 (finding B5 in docs/shell-robustness.md).
namespace Roda.Common
{
    public static class PathNames
    {
        /// <summary>The last part of a path ("Music" for C:\Users\a\Music, "share" for \\server\share\), or the path
        /// itself when it has none (C:\). What a folder is shown as when it did not answer for its own name.</summary>
        public static string LastPart(string path)
        {
            if (string.IsNullOrEmpty(path)) return "";
            string trimmed = path.TrimEnd('\\', '/');
            int cut = trimmed.LastIndexOfAny(new[] { '\\', '/' });
            string last = cut >= 0 ? trimmed.Substring(cut + 1) : trimmed;
            return last.Length > 0 && !last.EndsWith(":") ? last : path;
        }
    }
}
