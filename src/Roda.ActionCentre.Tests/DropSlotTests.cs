using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Media;
using System.Windows.Threading;
using Roda.Common;
using Xunit;

namespace Roda.ActionCentre.Tests
{
    public sealed class DropSlotTests : IDisposable
    {
        private readonly string _file = Path.Combine(Directory.CreateTempSubdirectory("roda-drop-slot").FullName, "drop-slot.dat");

        public void Dispose() => Directory.Delete(Path.GetDirectoryName(_file), true);

        [Fact]
        public void What_is_kept_is_there_after_a_restart_and_unreadable_on_disk_until_it_is_cleared()
        {
            var kept = new[] { new DropItem(DropKind.File, @"D:\Photos\IMG_0412.jpg"), new DropItem(DropKind.Text, "a private note") };
            var slot = new DropSlot(_file);
            slot.Add(kept);
            slot.Add(kept.Take(1));   // dropped once more

            string onDisk = Encoding.UTF8.GetString(File.ReadAllBytes(_file));
            Assert.DoesNotContain("private", onDisk);
            Assert.DoesNotContain("IMG_0412", onDisk);
            var again = new DropSlot(_file);
            Assert.Equal(kept, again.Items);

            again.Remove(kept.Take(1));
            Assert.Equal(kept.Skip(1), new DropSlot(_file).Items);
            again.Clear();
            Assert.False(File.Exists(_file));
        }

        [Fact]
        public void What_is_dragged_out_reads_as_what_was_dropped_in()
        {
            var files = new[] { new DropItem(DropKind.File, @"D:\Photos\IMG_0412.jpg"), new DropItem(DropKind.File, @"D:\Receipts") };
            var link = new[] { new DropItem(DropKind.Link, "https://example.org/a?b=1") };
            var text = new[] { new DropItem(DropKind.Text, "two\r\nlines") };
            foreach (DropItem[] items in new[] { files, link, text })
            {
                DataObject data = DropSlot.ToDrag(items);
                Assert.True(DropSlot.Takes(data));
                Assert.Equal(items, DropSlot.Read(data));
            }
            Assert.Equal(link[0].Value, DropSlot.ToDrag(link).GetText());   // for a program that only takes text
        }

        [Fact]
        public void The_slot_opens_at_its_full_width_beside_the_rail()
        {
            double width = 0;
            Exception error = null;
            var thread = new Thread(() =>
            {
                try
                {
                    // off the screen: nothing shows to the person at the PC
                    var icon = new Button();
                    var rail = new Window
                    {
                        Content = icon, Left = -20000, Top = -20000, Width = 60, Height = 900, WindowStyle = WindowStyle.None,
                        AllowsTransparency = true, Opacity = 0, ShowActivated = false, ShowInTaskbar = false
                    };
                    PanelColumn.Rail = rail;
                    rail.Show();
                    var slot = new DropSlotWindow(new DropSlot(_file), icon) { Left = -20000, Top = -20000 };
                    slot.Show();
                    width = slot.ActualWidth;
                    slot.End();
                    rail.Close();
                }
                catch (Exception ex) { error = ex; }
                finally { PanelColumn.Rail = null; Dispatcher.CurrentDispatcher.InvokeShutdown(); }
            });
            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
            thread.Join();
            Assert.Null(error);
            Assert.Equal(PanelColumn.WidthDip, width);
        }

        [Fact]
        public void A_bar_icon_is_left_to_the_rail()
        {
            Assert.False(DropSlot.Takes(new DataObject(BarObjectUi.DragFormat, "WiFi")));
        }

        [Fact]
        public void The_program_dragged_from_is_never_told_to_delete_its_own()
        {
            Assert.Equal(DragDropEffects.Link, DropSlot.Answer(DragDropEffects.Copy | DragDropEffects.Move | DragDropEffects.Link));
            Assert.Equal(DragDropEffects.Copy, DropSlot.Answer(DragDropEffects.Copy | DragDropEffects.Move));
            Assert.Equal(DragDropEffects.None, DropSlot.Answer(DragDropEffects.Move));
        }

        // ---- Send to a place (4258A) ----

        private string[] Files(params string[] names)
        {
            string[] files = names.Select(n => Path.Combine(Path.GetDirectoryName(_file), n)).ToArray();
            foreach (string file in files) File.WriteAllText(file, "x");
            return files;
        }

        private static SendPlace Place(List<string> tried, Func<string, (string name, string error)> answer, bool takesFolders = false) => new SendPlace
        {
            Name = "My phone", Where = "in Downloads", TakesFolders = takesFolders,
            Send = (path, cancel) => { tried.Add(Path.GetFileName(path)); cancel.ThrowIfCancellationRequested(); return Task.FromResult(answer(Path.GetFileName(path))); },
        };

        private static Task<string> Send(SendPlace place, string[] files, CancellationToken cancel = default) => SendPlaces.SendAsync(place, files, _ => { }, cancel);

        [Fact]
        public async Task A_sent_file_is_said_to_be_there_under_the_name_it_got()
        {
            string[] letter = Files("Letter.pdf");
            Assert.Equal("Letter.pdf is on My phone, in Downloads", await Send(Place(new List<string>(), n => (n, null)), letter));
            Assert.Equal("Letter.pdf is on My phone, in Downloads, as Letter (2).pdf", await Send(Place(new List<string>(), n => ("Letter (2).pdf", null)), letter));
            Assert.True(File.Exists(letter[0]));
        }

        [Fact]
        public async Task The_first_failure_stops_the_rest_and_only_what_arrived_is_said_to_be_there()
        {
            var tried = new List<string>();
            string said = await Send(Place(tried, n => n == "b.txt" ? (null, "no space left") : (n, null)), Files("a.txt", "b.txt", "c.txt"));
            Assert.Equal(new[] { "a.txt", "b.txt" }, tried);
            Assert.Equal("On My phone, in Downloads: 1 of 3\nb.txt was not sent to My phone: no space left\nIt is still where it was.\nNot tried: 1", said);
        }

        [Fact]
        public async Task A_folder_or_a_file_that_is_gone_is_refused_before_anything_is_sent()
        {
            string[] files = Files("a.txt");
            string folder = Directory.CreateDirectory(Path.Combine(Path.GetDirectoryName(_file), "Photos")).FullName;
            var tried = new List<string>();
            Assert.EndsWith("Nothing was sent.", await Send(Place(tried, n => (n, null)), new[] { files[0], folder }));
            Assert.Equal("gone.txt is gone. Nothing was sent.", await Send(Place(tried, n => (n, null)), new[] { files[0], Path.Combine(folder, "gone.txt") }));
            Assert.Empty(tried);
            Assert.Equal("Photos is on My phone, in Downloads", await Send(Place(tried, n => (n, null), takesFolders: true), new[] { folder }));
        }

        [Fact]
        public async Task A_cancelled_send_is_never_said_to_have_arrived()
        {
            using var cancel = new CancellationTokenSource();
            var place = new SendPlace { Name = "Laptop", Where = "there", Send = (path, token) => { cancel.Cancel(); return Task.FromCanceled<(string, string)>(token); } };
            Assert.StartsWith("a.txt was not sent to Laptop: you cancelled it", await Send(place, Files("a.txt"), cancel.Token));
        }
    }
}
