// Roda addition (2 Dec 2026, card 425). Licensed under the Apache License 2.0, like the rest of this tree.
// Saves a file without ever leaving it half-written: the new content goes to <file>.tmp, which then replaces the file
// in one step (File.Replace), keeping the previous version as <file>.bak. A power cut mid-save (the usual way a PE
// ends) leaves either the old file or the new one, never a broken one. In Roda.Places since 27 Dec 2026, so that
// Roda.Machines, which knows nothing of Roda.Common, can use it too; its name stayed.

using System;
using System.IO;

namespace Roda.Common.Helpers
{
    public static class AtomicFile
    {
        /// <summary>Writes the file through <paramref name="write"/>, which gets the temporary path to write to.
        /// Throws when the content could not be written (the original file is then untouched).</summary>
        public static void Write(string path, Action<string> write)
        {
            string dir = Path.GetDirectoryName(Path.GetFullPath(path));
            if (!string.IsNullOrEmpty(dir)) Directory.CreateDirectory(dir);

            string tmp = path + "." + Guid.NewGuid().ToString("N") + ".tmp";
            string bak = path + ".bak";

            bool keepTmp = false;
            try
            {
                write(tmp);
                FlushToDisk(tmp);

                if (!File.Exists(path))
                {
                    File.Move(tmp, path, true);
                    return;
                }

                try
                {
                    File.Replace(tmp, path, bak, true);
                }
                catch (Exception ex) when (ex is IOException || ex is PlatformNotSupportedException || ex is UnauthorizedAccessException)
                {
                    // Some file systems do not support ReplaceFile: copy the old one to .bak, then move the new one over it.
                    // A failed Replace may already have moved the old file to .bak, so there may be nothing at path to copy (card 3433).
                    if (File.Exists(path)) File.Copy(path, bak, true);
                    try
                    {
                        File.Move(tmp, path, true);
                    }
                    catch
                    {
                        if (!File.Exists(path) && File.Exists(bak)) File.Copy(bak, path);
                        keepTmp = !File.Exists(path);   // the new content is then the only copy
                        throw;
                    }
                }
            }
            catch
            {
                try { if (!keepTmp && File.Exists(tmp)) File.Delete(tmp); } catch { }
                throw;
            }
        }

        public static void WriteAllText(string path, string text) => Write(path, tmp => File.WriteAllText(tmp, text));

        private static void FlushToDisk(string file)
        {
            try
            {
                using (var fs = new FileStream(file, FileMode.Open, FileAccess.ReadWrite, FileShare.Read))
                    fs.Flush(true);
            }
            catch
            {
                // best effort: the replace below still never leaves a half-written file under the real name
            }
        }
    }
}
