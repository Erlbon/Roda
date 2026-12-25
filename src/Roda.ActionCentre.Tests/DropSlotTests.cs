using System;
using System.IO;
using System.Linq;
using System.Text;
using System.Windows;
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
    }
}
