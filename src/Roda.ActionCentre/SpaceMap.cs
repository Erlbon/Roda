// Roda addition (16 Dec 2026; from Spoke-Vigil since 22 Dec 2026). Licensed under the Apache License 2.0, like the rest of
// this tree. The space map's data: gdu's export read into a tree, and the tree laid out as boxes. SpaceMapView draws it.
#if !RODAPE
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text.Json;

namespace Roda.ActionCentre
{
    public enum SpaceKind { Folder, File, SmallFiles }

    /// <summary>A folder or file on a disk, with what it takes up. <see cref="SpaceKind.SmallFiles"/> stands for files too small to list one by one.</summary>
    public sealed class SpaceItem
    {
        public required string Name { get; init; }
        public long Size { get; init; }
        public SpaceKind Kind { get; init; }
        /// <summary>Biggest first.</summary>
        public List<SpaceItem> Children { get; } = new();
    }

    /// <summary>Reads the lean export of gdu (Erlbon/gdu, docs/lean-export.md): [1, 2, {meta}, [{root}, entries...]], where a
    /// folder is [ {its line}, entries... ] and a file is {its line}.</summary>
    public static class GduExport
    {
        /// <summary>Null when the text is not such an export.</summary>
        public static SpaceItem Read(string json)
        {
            try
            {
                using var doc = JsonDocument.Parse(json, new JsonDocumentOptions { MaxDepth = 1024 });
                var r = doc.RootElement;
                if (r.ValueKind != JsonValueKind.Array || r.GetArrayLength() < 4) return null;
                var root = r[3];
                if (root.ValueKind != JsonValueKind.Array || root.GetArrayLength() == 0) return null;
                return ReadFolder(root);
            }
            catch (JsonException)
            {
                return null;
            }
        }

        private static SpaceItem ReadFolder(JsonElement folder)
        {
            var line = folder[0];
            var item = new SpaceItem { Name = Str(line, "name") ?? "", Kind = SpaceKind.Folder, Size = Num(line, "gdu_dsize") ?? Num(line, "dsize") ?? 0 };
            for (int i = 1; i < folder.GetArrayLength(); i++)
            {
                var child = folder[i];
                if (child.ValueKind == JsonValueKind.Array && child.GetArrayLength() > 0)
                    item.Children.Add(ReadFolder(child));
                else if (child.ValueKind == JsonValueKind.Object)
                {
                    bool lump = child.TryGetProperty("ianitor_lump", out var l) && l.ValueKind == JsonValueKind.True;
                    item.Children.Add(new SpaceItem { Name = Str(child, "name") ?? "", Size = Num(child, "dsize") ?? 0, Kind = lump ? SpaceKind.SmallFiles : SpaceKind.File });
                }
            }
            item.Children.Sort((a, b) => b.Size.CompareTo(a.Size));
            return item;
        }

        private static string Str(JsonElement e, string name) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.String ? v.GetString() : null;

        private static long? Num(JsonElement e, string name) =>
            e.ValueKind == JsonValueKind.Object && e.TryGetProperty(name, out var v) && v.ValueKind == JsonValueKind.Number && v.TryGetInt64(out long n) ? n : null;
    }

    public readonly record struct MapRect(double X, double Y, double W, double H);

    /// <summary>One box of the space map. X, Y, W and H are shares (0 to 1) of the folder it lies in, so the map scales to any window.</summary>
    public sealed class MapNode
    {
        public required string Name { get; init; }
        public long Size { get; init; }
        public SpaceKind Kind { get; init; }
        public MapRect Rect { get; init; }
        /// <summary>Empty for files, small items, and folders too small to open on the map.</summary>
        public List<MapNode> Children { get; } = new();
    }

    /// <summary>The space map: a squarified treemap (Bruls, Huizing and van Wijk, 2000) of a folder tree.</summary>
    public static class SpaceMap
    {
        public const string SmallItemsName = "Small items";

        /// <summary>Lays out the tree. Anything under <paramref name="minShare"/> of the whole is put together as one
        /// "Small items" box in its folder, so the map stays a few hundred boxes on a disk of millions of files.
        /// <paramref name="aspect"/> is the map's width over its height, so the boxes come out square on screen.</summary>
        public static MapNode Build(SpaceItem root, double aspect, double minShare = 0.001)
        {
            double floor = root.Size * minShare;
            return Layout(root, new MapRect(0, 0, 1, 1), aspect, floor);
        }

        private static MapNode Layout(SpaceItem item, MapRect rect, double aspect, double floor)
        {
            var node = new MapNode { Name = item.Name, Size = item.Size, Kind = item.Kind, Rect = rect };
            if (item.Kind != SpaceKind.Folder) return node;

            var shown = new List<SpaceItem>();
            long rest = 0;
            foreach (var c in item.Children)
            {
                if (c.Size <= 0) continue;
                if (c.Kind != SpaceKind.SmallFiles && c.Size >= floor) shown.Add(c);
                else rest += c.Size;
            }
            if (rest > 0) shown.Add(new SpaceItem { Name = SmallItemsName, Size = rest, Kind = SpaceKind.SmallFiles });
            if (shown.Count == 0) return node;
            shown.Sort((a, b) => b.Size.CompareTo(a.Size));

            var boxes = Treemap.Squarify(shown.Select(s => (double)s.Size).ToList(), aspect, 1);
            for (int i = 0; i < shown.Count; i++)
            {
                var b = boxes[i];
                var rel = new MapRect(b.X / aspect, b.Y, b.W / aspect, b.H);
                double childAspect = rel.H > 0 ? aspect * rel.W / rel.H : aspect;
                node.Children.Add(Layout(shown[i], rel, childAspect, floor));
            }
            return node;
        }
    }

    public static class Treemap
    {
        /// <summary>Boxes filling a width x height rectangle, one per size (biggest first, all above 0), each with an area
        /// in proportion to its size and as close to square as the order allows.</summary>
        public static MapRect[] Squarify(IReadOnlyList<double> sizes, double width, double height)
        {
            int n = sizes.Count;
            var boxes = new MapRect[n];
            double total = sizes.Sum();
            if (n == 0 || total <= 0) return boxes;
            double scale = width * height / total;
            double x = 0, y = 0, w = width, h = height;
            int i = 0;
            while (i < n)
            {
                double side = Math.Min(w, h);
                int j = i;
                double sum = 0, worst = double.MaxValue;
                while (j < n)
                {
                    double s = sum + sizes[j] * scale;
                    double next = Math.Max(side * side * sizes[i] * scale / (s * s), s * s / (side * side * sizes[j] * scale));
                    if (j > i && next > worst) break;
                    worst = next;
                    sum = s;
                    j++;
                }
                if (w >= h)
                {
                    double stripW = sum / h, top = y;
                    for (int k = i; k < j; k++)
                    {
                        double boxH = sizes[k] * scale / stripW;
                        boxes[k] = new MapRect(x, top, stripW, boxH);
                        top += boxH;
                    }
                    x += stripW;
                    w -= stripW;
                }
                else
                {
                    double stripH = sum / w, left = x;
                    for (int k = i; k < j; k++)
                    {
                        double boxW = sizes[k] * scale / stripH;
                        boxes[k] = new MapRect(left, y, boxW, stripH);
                        left += boxW;
                    }
                    y += stripH;
                    h -= stripH;
                }
                i = j;
            }
            return boxes;
        }
    }
}
#endif
