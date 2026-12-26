// Roda addition (26 Dec 2026, 2596A): the list and the search the Programs menu and the program panel's launcher share.
using System.Collections.Generic;
using System.Linq;
using Roda.AppGrabber;
using Xunit;

namespace Roda.AppGrabber.Tests
{
    public class ProgramListTests
    {
        private static ApplicationInfo App(string name, bool helper = false) =>
            new ApplicationInfo { Name = name, Path = @"C:\Start Menu\Programs\" + name + ".lnk", Target = @"C:\" + name + ".exe", IsHelper = helper };

        [Fact]
        public void Every_program_is_listed_once_the_menus_own_entry_first_and_what_is_left_out_is_not()
        {
            var list = new CategoryList(true);
            var office = new Category("Office", true);
            list.Add(office);
            ApplicationInfo menuEntry = App("Excel");
            office.Add(menuEntry);

            List<ApplicationInfo> every = ProgramList.Every(list, new[] { App("Excel"), App("Paint"), App("Readme", helper: true), App("Old") },
                new HashSet<string> { ProgramSorter.KeyOf(App("Old")) });

            Assert.Equal(new[] { "Excel", "Paint" }, every.Select(a => a.Name));
            Assert.Same(menuEntry, every[0]);
        }

        [Fact]
        public void The_search_wants_each_typed_word_to_start_a_word_and_puts_names_that_start_with_it_first_and_helpers_last()
        {
            var list = new CategoryList(true);
            var found = ProgramList.Find(list, new[] { App("Firefox Developer Edition"), App("Dev Fire Tool", helper: true), App("Notepad"), App("Developer Tools for Fire") }, "dev fire", 10);
            Assert.Equal(new[] { "Developer Tools for Fire", "Firefox Developer Edition", "Dev Fire Tool" }, found.Select(a => a.Name));

            found = ProgramList.Find(list, new[] { App("Aardvark Pad"), App("Pad Zed") }, "pad", 10);
            Assert.Equal(new[] { "Pad Zed", "Aardvark Pad" }, found.Select(a => a.Name));

            Assert.Empty(ProgramList.Find(list, new[] { App("Firefox") }, "ox", 10));
            Assert.Empty(ProgramList.Find(list, new[] { App("Firefox") }, "  ", 10));
        }
    }
}
