// Licensed under the Apache License 2.0, like the rest of this tree. The wheel picture list (card 3614).
using System;
using System.Collections.Generic;
using System.IO;
using System.Text.Json;
using Roda.DynamicDesktop.Wallpaper;
using Xunit;

namespace Roda.Settings.Tests
{
    // WheelPictureFiles reads the Wallpapers folder next to the running program, so the test makes and removes that one.
    [Collection("Wheel pictures")]
    public class WheelPictureFilesTests
    {
        [Fact]
        public void A_list_entry_is_a_file_name_in_the_folder_and_cannot_point_outside_it()
        {
            string outside = Path.Combine(AppContext.BaseDirectory, "wheel-test-outside.jpg");
            try
            {
                Directory.CreateDirectory(WheelPictureFiles.Folder);
                File.WriteAllText(Path.Combine(WheelPictureFiles.Folder, "dark.jpg"), "");
                File.WriteAllText(outside, "");
                File.WriteAllText(Path.Combine(WheelPictureFiles.Folder, WheelPictureFiles.ListName), JsonSerializer.Serialize(new Dictionary<string, string>
                {
                    ["dark"] = "dark.jpg",
                    ["escape"] = "..\\wheel-test-outside.jpg",
                    ["slash"] = "../wheel-test-outside.jpg",
                    ["absolute"] = outside
                }));
                WheelPictureFiles.Reset();

                Assert.Equal(Path.Combine(WheelPictureFiles.Folder, "dark.jpg"), WheelPictureFiles.PathFor("dark"));
                Assert.Null(WheelPictureFiles.PathFor("escape"));
                Assert.Null(WheelPictureFiles.PathFor("slash"));
                Assert.Null(WheelPictureFiles.PathFor("absolute"));
            }
            finally
            {
                if (Directory.Exists(WheelPictureFiles.Folder)) Directory.Delete(WheelPictureFiles.Folder, true);
                File.Delete(outside);
                WheelPictureFiles.Reset();
            }
        }
    }
}
