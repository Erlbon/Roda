// Roda addition (25 Dec 2026, 1853A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Windows.Media.Imaging;

namespace Roda.Common
{
    /// <summary>The pictures of a slideshow's folder: the folder itself only, no subfolders.</summary>
    public static class SlideshowFolder
    {
        private static readonly string[] Extensions = { ".jpg", ".jpeg", ".png", ".bmp" };

        /// <summary>The pictures in the folder, by file name. Empty when the folder is not set, empty, or not there (a stick that was taken out).</summary>
        public static IReadOnlyList<string> Pictures(string folder)
        {
            if (string.IsNullOrWhiteSpace(folder)) return Array.Empty<string>();
            try
            {
                return Directory.EnumerateFiles(folder)
                    .Where(f => Extensions.Contains(Path.GetExtension(f), StringComparer.OrdinalIgnoreCase))
                    .OrderBy(f => f, StringComparer.OrdinalIgnoreCase)
                    .ToList();
            }
            catch (Exception e) when (e is IOException or UnauthorizedAccessException)
            {
                return Array.Empty<string>();
            }
        }

        /// <summary>Whether the file reads as a picture: decoded once, small, so a cut-off file is found out too.</summary>
        public static bool CanRead(string path)
        {
            try
            {
                using var stream = File.OpenRead(path);
                var small = new BitmapImage();
                small.BeginInit();
                small.CacheOption = BitmapCacheOption.OnLoad;
                small.DecodePixelWidth = 64;
                small.StreamSource = stream;
                small.EndInit();
                return small.PixelWidth > 0;
            }
            catch (Exception)   // whatever a file in a user's folder does to the decoder: it is not a picture Windows can show
            {
                return false;
            }
        }
    }

    /// <summary>Which pictures come next: in the order of the file names, or shuffled so that each is shown once before any comes again.
    /// The folder is read again for every change, so pictures that were added or taken away count at once (in order) or from the next round (shuffled).</summary>
    public sealed class SlideshowOrder
    {
        private readonly bool _shuffle;
        private readonly Random _random;
        private int _position;
        private readonly Stack<string> _round = new();
        private string _last;

        public SlideshowOrder(bool shuffle, Random random = null)
        {
            _shuffle = shuffle;
            _random = random ?? new Random();
        }

        /// <summary>One picture for each screen, all different while the folder has enough readable ones; with more screens than
        /// pictures they come round again. A picture that cannot be read is skipped. An entry is null (and the screen keeps the
        /// picture it has) only when no picture can be read at all.</summary>
        public string[] Next(IReadOnlyList<string> pictures, int screens, Func<string, bool> canRead)
        {
            var distinct = new List<string>();
            for (int screen = 0; screen < screens && pictures.Count > 0; screen++)
            {
                string found = null;
                for (int tries = 0; tries < pictures.Count && found == null; tries++)
                {
                    string candidate = Take(pictures);
                    if (!distinct.Contains(candidate) && canRead(candidate)) found = candidate;
                }
                if (found == null) break;
                distinct.Add(found);
            }

            var result = new string[screens];
            for (int screen = 0; screen < screens && distinct.Count > 0; screen++)
                result[screen] = distinct[screen % distinct.Count];
            return result;
        }

        private string Take(IReadOnlyList<string> pictures)
        {
            if (!_shuffle) return pictures[_position++ % pictures.Count];

            while (true)
            {
                if (_round.Count == 0)
                {
                    var next = pictures.OrderBy(_ => _random.Next()).ToList();
                    if (next.Count > 1 && next[0] == _last) (next[0], next[^1]) = (next[^1], next[0]);   // not the one just shown, twice in a row
                    for (int i = next.Count - 1; i >= 0; i--) _round.Push(next[i]);
                }
                string picture = _round.Pop();
                if (pictures.Contains(picture))
                {
                    _last = picture;
                    return picture;
                }
            }
        }
    }
}
