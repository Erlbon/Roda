using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;

namespace Roda.Clock
{
    /// <summary>The tasks file (2550A, 9 Dec 2026): reads tasks.md, writes it after every change made here, and reads
    /// it again when it changes on disk (an editor, a synced folder). Editors write in several steps, so the read
    /// waits until the file has been quiet for a moment. <see cref="Changed"/> is raised on the caller's thread for
    /// a change made here, and through <see cref="Post"/> for a change on disk.</summary>
    public sealed class TaskStore : IDisposable
    {
        private FileSystemWatcher _watcher;
        private Timer _quiet;
        private string _onDisk;     // the file's text as last read or written; null = no file
        private bool _bom;
        private int _retries;
        private int _saves;         // writes made here, so a read that was out during one is not taken for newer

        /// <summary>Runs the read after a change on disk on the owner's thread (Roda sets its dispatcher here). Null
        /// (the tests): it runs on the timer's pool thread.</summary>
        public Action<Action> Post { get; set; }

        /// <summary>How long the file must be quiet before it is read again.</summary>
        public int QuietMs { get; set; } = 400;

        /// <summary>The file in use; null while closed.</summary>
        public string FilePath { get; private set; }

        public bool IsOpen => FilePath != null;

        public TaskList List { get; private set; } = TaskList.Parse(null);

        /// <summary>Why the last write or read failed; null when it went well.</summary>
        public string Problem { get; private set; }

        /// <summary>The list changed: here, or in the file.</summary>
        public event EventHandler Changed;

        /// <summary>Starts using a file (it need not exist yet: it is made when the first task is added).</summary>
        public void Open(string path)
        {
            Close();
            if (string.IsNullOrWhiteSpace(path)) return;
            FilePath = path;
            Read();
            Watch();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        public void Close()
        {
            _watcher?.Dispose();
            _watcher = null;
            _quiet?.Dispose();
            _quiet = null;
            FilePath = null;
            _onDisk = null;
            Problem = null;
            _undo = null;
            List = TaskList.Parse(null);
        }

        public void Dispose() => Close();

        // ---- changes made here: read what is on disk first, change, write ----

        public ClockTask Add(string text, DateTime? due)
        {
            if (!IsOpen) return null;
            Read();
            ClockTask task = List.Add(text, due);
            if (task != null) Written();
            return task;
        }

        public bool SetDone(ClockTask task, bool done, DateTime today)
        {
            if (!IsOpen) return false;
            Read();
            bool changed = List.SetDone(task, done, today);
            if (changed) Written();
            return changed;
        }

        public bool Edit(ClockTask task, string text, DateTime? due)
        {
            if (!IsOpen) return false;
            Read();
            bool changed = List.Edit(task, text, due);
            if (changed) Written();
            return changed;
        }

        /// <summary>Removes a task; <see cref="Undo"/> puts it back.</summary>
        public bool Remove(ClockTask task)
        {
            if (!IsOpen) return false;
            Read();
            ClockTask found = List.Find(task);   // the file may have been read again: the task as it is now
            int line = List.Take(found);
            if (line < 0) return false;
            _undo = new List<(ClockTask, int)> { (found, line) };
            Written(keepUndo: true);
            return true;
        }

        /// <summary>Removes every done task at once (10 Dec 2026); <see cref="Undo"/> puts them all back. The count
        /// removed.</summary>
        public int RemoveDone()
        {
            if (!IsOpen) return 0;
            Read();
            var taken = new List<(ClockTask, int)>();
            foreach (ClockTask done in List.Tasks.Where(t => t.Done).ToList())
            {
                int line = List.Take(done);
                if (line >= 0) taken.Add((done, line));
            }
            if (taken.Count == 0) return 0;
            _undo = taken;
            Written(keepUndo: true);
            return taken.Count;
        }

        /// <summary>What the last removal took (10 Dec 2026): the task's words, or "3 done tasks"; null when there is
        /// nothing to undo. Any other change ends the chance to undo.</summary>
        public string UndoText => _undo == null ? null
            : _undo.Count == 1 ? _undo[0].Task.Text
            : $"{_undo.Count} done tasks";

        /// <summary>Puts back what the last removal took, each on the line it stood on.</summary>
        public bool Undo()
        {
            if (!IsOpen || _undo == null) return false;
            Read();
            // the last taken first: each line number was counted with the ones before it already gone
            for (int i = _undo.Count - 1; i >= 0; i--) List.Restore(_undo[i].Task, _undo[i].Line);
            Written();
            return true;
        }

        /// <summary>The chance to undo ends (the panel closed).</summary>
        public void ForgetUndo() => _undo = null;

        private List<(ClockTask Task, int Line)> _undo;

        private void Written(bool keepUndo = false)
        {
            if (!keepUndo) _undo = null;
            Save();
            Changed?.Invoke(this, EventArgs.Empty);
        }

        /// <summary>Reads the file now if it differs from what is known; true (and <see cref="Changed"/>) when it did.</summary>
        public bool Refresh()
        {
            if (!IsOpen || !Read()) return false;
            Changed?.Invoke(this, EventArgs.Empty);
            return true;
        }

        // ---- the file ----

        /// <summary>True when the file's text differed from what was known and the list was read anew.</summary>
        private bool Read() => Take(ReadFile(FilePath, _onDisk != null));

        /// <summary>The file as it is on disk: its text (null = no file) and whether it starts with a byte order mark, or
        /// why it could not be read. Touches nothing of the store, so the watcher's read runs off the owner's thread.</summary>
        private static (string Text, bool Bom, string Problem) ReadFile(string path, bool wasThere)
        {
            try
            {
                // an editor that saves by delete-then-rename leaves a gap: look once more before taking the list as empty (card 3431)
                if (wasThere && !File.Exists(path)) Thread.Sleep(200);
                if (!File.Exists(path)) return (null, false, null);
                using (var stream = new FileStream(path, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete))
                {
                    var bytes = new byte[stream.Length];
                    int read = 0;
                    while (read < bytes.Length)
                    {
                        int n = stream.Read(bytes, read, bytes.Length - read);
                        if (n <= 0) break;
                        read += n;
                    }
                    bool bom = read >= 3 && bytes[0] == 0xEF && bytes[1] == 0xBB && bytes[2] == 0xBF;
                    return (new UTF8Encoding(false).GetString(bytes, bom ? 3 : 0, read - (bom ? 3 : 0)), bom, null);
                }
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                return (null, false, ex.Message);   // being written right now: what is known stays, the watcher tries again
            }
        }

        private bool Take((string Text, bool Bom, string Problem) file)
        {
            Problem = file.Problem;
            if (file.Problem != null) return false;
            if (file.Text != null) _bom = file.Bom;
            if (file.Text == _onDisk) return false;
            _onDisk = file.Text;
            List = TaskList.Parse(file.Text);
            return true;
        }

        private void Save()
        {
            string text = List.ToText();
            try
            {
                string folder = Path.GetDirectoryName(FilePath);
                if (!string.IsNullOrEmpty(folder)) Directory.CreateDirectory(folder);
                string temp = FilePath + ".tmp";   // written whole first, then moved over: a crash or a sync client never meets half a file
                using (var file = new StreamWriter(temp, false, new UTF8Encoding(_bom)))
                {
                    file.Write(text);
                    file.Flush();
                    ((FileStream)file.BaseStream).Flush(flushToDisk: true);   // on the disk before the move, or a power cut can leave an empty list
                }
                File.Move(temp, FilePath, true);
                _onDisk = text;   // so the watcher's echo of our own write changes nothing
                _saves++;
                Problem = null;
                if (_watcher == null) Watch();
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException)
            {
                Problem = ex.Message;
            }
        }

        private void Watch()
        {
            try
            {
                string folder = Path.GetDirectoryName(FilePath);
                if (string.IsNullOrEmpty(folder) || !Directory.Exists(folder)) return;
                _quiet = _quiet ?? new Timer(QuietPassed, null, Timeout.Infinite, Timeout.Infinite);
                _watcher = new FileSystemWatcher(folder, Path.GetFileName(FilePath))
                {
                    NotifyFilter = NotifyFilters.LastWrite | NotifyFilters.FileName | NotifyFilters.Size | NotifyFilters.CreationTime
                };
                FileSystemEventHandler touched = (s, e) => Touched();
                _watcher.Changed += touched;
                _watcher.Created += touched;
                _watcher.Deleted += touched;
                _watcher.Renamed += (s, e) => Touched();
                _watcher.EnableRaisingEvents = true;
            }
            catch (Exception ex) when (ex is IOException || ex is UnauthorizedAccessException || ex is ArgumentException)
            {
                Problem = ex.Message;
                _watcher?.Dispose();
                _watcher = null;
            }
        }

        // every touch pushes the read further off, so a save in several steps is read once, when it is over
        private void Touched()
        {
            _retries = 0;
            try { _quiet?.Change(QuietMs, Timeout.Infinite); }
            catch (ObjectDisposedException) { }
        }

        // On the timer's thread, and the file is read here (2 Jan 2027): the file can lie on a drive that does not
        // answer, and the owner's thread is Roda's window thread. That thread only takes what was read.
        private void QuietPassed(object state)
        {
            string path = FilePath;
            if (path == null) return;
            int saves = Volatile.Read(ref _saves);
            var file = ReadFile(path, _onDisk != null);
            Action<Action> post = Post;
            if (post != null) post(() => AfterQuiet(path, saves, file));
            else AfterQuiet(path, saves, file);
        }

        private void AfterQuiet(string path, int saves, (string Text, bool Bom, string Problem) file)
        {
            if (path != FilePath) return;   // closed, or another file was opened meanwhile
            if (saves != _saves) return;    // written here while the read was out: the watcher reads again after that write
            bool changed = Take(file);
            if (Problem != null && _retries++ < 5)
            {
                // still locked by whoever writes it: try again shortly
                try { _quiet?.Change(QuietMs, Timeout.Infinite); }
                catch (ObjectDisposedException) { }
                return;
            }
            if (changed) Changed?.Invoke(this, EventArgs.Empty);
        }
    }
}
