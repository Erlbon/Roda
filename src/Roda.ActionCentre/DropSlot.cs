// Roda addition (25 Dec 2026, card 4257A). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Collections.Generic;
using System.Collections.Specialized;
using System.IO;
using System.Linq;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Windows;
using ManagedShell.Common.Logging;

namespace Roda.ActionCentre
{
    public enum DropKind { File, Text, Link }

    /// <summary>One thing in the slot. A file (or folder) is its path only: nothing is copied or moved.</summary>
    public sealed record DropItem(DropKind Kind, string Value);

    /// <summary>
    /// The drop edge's one slot (4257A): files, text and links dropped at the status panel's edge, kept until they are dragged
    /// out or cleared, also over a restart. Dropped text can be private, so the file is locked to the user's Windows account.
    /// </summary>
    public sealed class DropSlot
    {
        private const string LinkFormat = "UniformResourceLocatorW";

        private readonly string _path;
        private readonly List<DropItem> _items = new List<DropItem>();

        public DropSlot(string path)
        {
            _path = path;
            if (!File.Exists(path)) return;
            try
            {
                byte[] plain = ProtectedData.Unprotect(File.ReadAllBytes(path), null, DataProtectionScope.CurrentUser);
                _items.AddRange(JsonSerializer.Deserialize<List<DropItem>>(plain));
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException or JsonException)
            {
                ShellLogger.Warning($"Drop slot: what was kept could not be read ({ex.GetType().Name}).");   // the message could quote the text
            }
        }

        public IReadOnlyList<DropItem> Items => _items;

        public event Action Changed;

        /// <summary>Adds what is not there already.</summary>
        public void Add(IEnumerable<DropItem> items)
        {
            _items.AddRange(items.Except(_items).ToList());
            Save();
        }

        public void Remove(IEnumerable<DropItem> items)
        {
            foreach (DropItem item in items) _items.Remove(item);
            Save();
        }

        public void Clear()
        {
            _items.Clear();
            Save();
        }

        private void Save()
        {
            try
            {
                if (_items.Count == 0) File.Delete(_path);
                else
                {
                    string temp = _path + ".tmp";
                    File.WriteAllBytes(temp, ProtectedData.Protect(JsonSerializer.SerializeToUtf8Bytes(_items), null, DataProtectionScope.CurrentUser));
                    File.Move(temp, _path, true);
                }
            }
            catch (Exception ex) when (ex is IOException or UnauthorizedAccessException or CryptographicException)
            {
                ShellLogger.Warning($"Drop slot: not saved ({ex.GetType().Name}); it is kept until Roda ends.");
            }
            Changed?.Invoke();
        }

        /// <summary>A file on a disk or a share, text, or a link. Not a picture or a mail attachment that is no file yet, and not
        /// Roda's own bar icons.</summary>
        public static bool Takes(IDataObject data) =>
            data.GetDataPresent(DataFormats.FileDrop) || data.GetDataPresent(LinkFormat) || data.GetDataPresent(DataFormats.UnicodeText);

        /// <summary>What to answer the program the drag comes from. Never Move: that program would then delete its own.</summary>
        public static DragDropEffects Answer(DragDropEffects allowed) =>
            allowed.HasFlag(DragDropEffects.Link) ? DragDropEffects.Link : allowed & DragDropEffects.Copy;

        /// <summary>A dragged file or link often carries its name as text too, so text comes last.</summary>
        public static IReadOnlyList<DropItem> Read(IDataObject data)
        {
            if (data.GetData(DataFormats.FileDrop) is string[] files) return files.Select(f => new DropItem(DropKind.File, f)).ToList();
            if (data.GetData(LinkFormat) is MemoryStream link)
                return new[] { new DropItem(DropKind.Link, Encoding.Unicode.GetString(link.ToArray()).Split('\0')[0]) };
            return data.GetData(DataFormats.UnicodeText) is string text && text.Trim().Length > 0
                ? new[] { new DropItem(DropKind.Text, text) }
                : Array.Empty<DropItem>();
        }

        /// <summary>The data for dragging out: files together, or one text or link.</summary>
        public static DataObject ToDrag(IReadOnlyList<DropItem> items)
        {
            var data = new DataObject();
            DropItem first = items[0];
            if (first.Kind == DropKind.File)
            {
                var paths = new StringCollection();
                paths.AddRange(items.Select(i => i.Value).ToArray());
                data.SetFileDropList(paths);
                return data;
            }
            data.SetText(first.Value);
            if (first.Kind == DropKind.Link) data.SetData(LinkFormat, new MemoryStream(Encoding.Unicode.GetBytes(first.Value + '\0')));
            return data;
        }
    }
}
