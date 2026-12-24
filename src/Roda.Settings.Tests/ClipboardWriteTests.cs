using System;
using System.Collections.Generic;
using System.Runtime.InteropServices;
using System.Windows;
using Roda.Common;
using Xunit;

namespace Roda.Settings.Tests
{
    /// <summary>Card 2833 (B6): a clipboard write is tried again while another program holds the clipboard, then
    /// given up without an error.</summary>
    public class ClipboardWriteTests
    {
        [Fact]
        public void A_write_that_goes_through_is_done_once()
        {
            int writes = 0;
            Assert.True(ClipboardWrite.Try(() => writes++, wait: _ => throw new InvalidOperationException("no wait expected")));
            Assert.Equal(1, writes);
        }

        [Fact]
        public void A_busy_clipboard_is_tried_again_after_a_wait()
        {
            int writes = 0;
            var waits = new List<int>();
            bool ok = ClipboardWrite.Try(() =>
            {
                if (++writes < 3) throw new ExternalException("CLIPBRD_E_CANT_OPEN", unchecked((int)0x800401D0));
            }, tries: 10, waitMs: 100, wait: waits.Add);

            Assert.True(ok);
            Assert.Equal(3, writes);
            Assert.Equal(new[] { 100, 100 }, waits);
        }

        [Fact]
        public void A_clipboard_that_stays_busy_gives_false_and_no_error()
        {
            int writes = 0, waits = 0;
            bool ok = ClipboardWrite.Try(() => { writes++; throw new COMException("busy"); }, tries: 4, waitMs: 1, wait: _ => waits++);

            Assert.False(ok);
            Assert.Equal(4, writes);
            Assert.Equal(3, waits);   // no wait after the last try
        }

        [Fact]
        public void Another_error_is_the_callers_to_see()
        {
            Assert.Throws<ArgumentException>(() => ClipboardWrite.Try(() => throw new ArgumentException("not the clipboard's doing"), wait: _ => { }));
        }

        // 24 Dec 2026: "New password" copied a password that stayed in the clipboard history
        [Fact]
        public void A_copied_password_asks_every_clipboard_history_to_leave_it_alone()
        {
            DataObject data = ClipboardWrite.SecretData("a made-up password");
            Assert.Equal("a made-up password", data.GetText());
            foreach (string format in new[] { "ExcludeClipboardContentFromMonitorProcessing", "CanIncludeInClipboardHistory", "CanUploadToCloudClipboard" })
                Assert.Equal(new byte[4], ((System.IO.MemoryStream)data.GetData(format)).ToArray());
        }
    }
}
