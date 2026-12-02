using CairoDesktop.AppGrabber;
using CairoDesktop.Common;
using CairoDesktop.Common.Localization;
using System;
using System.Collections.Generic;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Input;
using System.Windows.Media;

namespace CairoDesktop.MenuBar
{
    /// <summary>
    /// Interaction logic for ProgramsMenu.xaml
    /// </summary>
    public partial class ProgramsMenu : UserControl
    {
        public MenuBar MenuBar;
        
        bool hasLoaded;

        public ProgramsMenu()
        {
            InitializeComponent();
        }

        // RodaPE change (1 Dec 2026, Programs menu B): the menu is one grouped list, rebuilt from the category list
        // every time it opens and whenever a category is added, removed or moved. See ProgramsMenu.xaml.
        private void UserControl_Loaded(object sender, RoutedEventArgs e)
        {
            if (MenuBar == null)
            {
                return;
            }

            if (!hasLoaded)
            {
                MenuBar._appGrabber.CategoryList.CollectionChanged += (s, args) => RebuildGroups();
                hasLoaded = true;
            }

            RebuildGroups();
        }

        public sealed class ProgramsMenuGroup
        {
            public string Title { get; set; }
            public Geometry Icon { get; set; }
            public Category Category { get; set; }
            public Visibility TitleVisibility { get; set; }
        }

        public sealed class ProgramsMenuSection
        {
            public string Heading { get; set; }
            public Geometry Icon { get; set; }
            public Thickness Divider { get; set; }
            public List<ProgramsMenuGroup> Groups { get; } = new List<ProgramsMenuGroup>();
        }

        // Drawn icons (16 x 16, stroke only, the RodaBar style), chosen by the heading's words.
        private static readonly Dictionary<string, string> IconPaths = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase)
        {
            // sections
            { "rescue", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M8,5 v6 M5,8 h6" },
            { "temp work", "M1.5,5.5 h13 v8 h-13 z M5.5,5.5 v-2.5 h5 v2.5 M1.5,9 h13" },
            { "install", "M8,1.5 v8 M4.5,6.5 L8,10 L11.5,6.5 M1.5,11 v3 h13 v-3" },
            // groups
            { "component and os testing", "M1,8.5 h3 l2,-5 l3,9 l2,-4 h4" },
            { "data retrieval", "M2.5,3.5 h11 v9 h-11 z M2.5,9.5 h11 M11,11 h0.5" },
            { "repair", "M10.5,1.5 a3.5,3.5 0 0 0 -3,5 L2,12 l2,2 l5.5,-5.5 a3.5,3.5 0 0 0 5,-3 l-2,2 l-2,-0.5 l-0.5,-2 z" },
            { "files", "M1.5,3.5 h5 l1.5,1.5 h6.5 v8.5 h-13 z" },
            { "remote", "M1.5,2.5 h13 v8 h-13 z M5,14 h6 M8,10.5 v3.5 M5.5,7 l2.5,-2.5 l2.5,2.5" },
            { "internet", "M8,1.5 A6.5,6.5 0 1 1 7.99,1.5 z M1.5,8 h13 M8,1.5 c-3,3.5 -3,9.5 0,13 M8,1.5 c3,3.5 3,9.5 0,13" },
            { "", "M1.5,2.5 h13 v11 h-13 z M1.5,5.5 h13" }
        };

        private static Geometry IconFor(string words)
        {
            if (!IconPaths.TryGetValue(words ?? "", out string data))
            {
                data = IconPaths[""];
            }

            Geometry g = Geometry.Parse(data);
            g.Freeze();
            return g;
        }

        private const double WorkAreaMargin = 40; // room below the menu inside the work area

        private void SetMaxHeight()
        {
            try
            {
                double workHeight = SystemParameters.WorkArea.Height;
                if (MenuBar?.Screen != null && MenuBar.DpiScale > 0)
                {
                    workHeight = MenuBar.Screen.WorkingArea.Height / MenuBar.DpiScale;
                }
                programsScroller.MaxHeight = Math.Max(200, workHeight - WorkAreaMargin);
            }
            catch
            {
                programsScroller.MaxHeight = 700;
            }
        }

        private void RebuildGroups()
        {
            var sections = new List<ProgramsMenuSection>();

            // RodaPE change (2 Dec 2026, card 429): the menu's height follows the screen's work area (was a fixed 700 px,
            // taller than the room on a 768 px screen)
            SetMaxHeight();

            Category uncategorized = null;
            foreach (Category cat in MenuBar._appGrabber.CategoryList)
            {
                // RodaPE change (2 Dec 2026, card 429): a program dropped on Programs goes to Uncategorized, which the
                // grouped menu never showed; it is now its own section (last) whenever it has entries.
                if (cat.Type == AppCategoryType.Uncategorized && cat.Count > 0)
                {
                    uncategorized = cat;
                    continue;
                }

                if (cat.Type != AppCategoryType.Standard || !cat.ShowInMenu || cat.Count == 0)
                {
                    continue;
                }

                string name = cat.Name ?? "";
                string heading = name;
                string title = "";
                int split = name.IndexOf(": ", StringComparison.Ordinal);
                if (split > 0)
                {
                    heading = name.Substring(0, split).Trim();
                    title = name.Substring(split + 2).Trim();
                }

                ProgramsMenuSection section = sections.Find(x => x.Heading == heading);
                if (section == null)
                {
                    section = new ProgramsMenuSection
                    {
                        Heading = heading,
                        Icon = IconFor(heading),
                        Divider = new Thickness(sections.Count == 0 ? 0 : 1, 0, 0, 0)
                    };
                    sections.Add(section);
                }

                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = title,
                    Icon = IconFor(title),
                    Category = cat,
                    TitleVisibility = title.Length > 0 ? Visibility.Visible : Visibility.Collapsed
                });
            }

            if (uncategorized != null)
            {
                var section = new ProgramsMenuSection
                {
                    Heading = uncategorized.DisplayName,
                    Icon = IconFor(""),
                    Divider = new Thickness(sections.Count == 0 ? 0 : 1, 0, 0, 0)
                };
                section.Groups.Add(new ProgramsMenuGroup
                {
                    Title = "",
                    Icon = IconFor(""),
                    Category = uncategorized,
                    TitleVisibility = Visibility.Collapsed
                });
                sections.Add(section);
            }

            groupedProgramsList.ItemsSource = sections;
            txtNoPrograms.Visibility = sections.Count == 0 ? Visibility.Visible : Visibility.Collapsed;
            programsScroller.Visibility = sections.Count == 0 ? Visibility.Collapsed : Visibility.Visible;
        }

        #region Context menu
        private void ctxProgramsItem_Opened(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = sender as ContextMenu;

            foreach (Control item in menu.Items)
            {
                ApplicationInfo app = item.DataContext as ApplicationInfo;

#if RODAPE
                // RodaPE change (2 Dec 2026, card 443): "Open as administrator", "Run as different user" and "Properties"
                // need UAC and shell dialogs a PE does not have (everything already runs as SYSTEM): hidden in the PE build.
                if (item.Name == "miProgramsItemAdmin" || item.Name == "miProgramsItemRunAs" ||
                    item.Name == "miProgramsItemProperties" || item.Name == "sepProgramsItemProperties")
                {
                    item.Visibility = Visibility.Collapsed;
                    continue;
                }
#endif
                switch (item.Name)
                {
                    case "miProgramsItemAdmin":
                        item.Visibility = app.AllowRunAsAdmin ? Visibility.Visible : Visibility.Collapsed;
                        break;
                    case "miProgramsItemRunAs":
                        item.Visibility = KeyboardUtilities.IsKeyDown(System.Windows.Forms.Keys.ShiftKey) && !app.IsStoreApp ? Visibility.Visible : Visibility.Collapsed;
                        break;
                    default:
                        break;
                }
            }
        }

        private void programsMenu_Open(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgram(app);
        }

        private void programsMenu_OpenAsAdmin(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgramAdmin(app);
        }

        private void programsMenu_OpenRunAs(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.LaunchProgramVerb(app, "runasuser");
        }

        // RodaPE change (2 Dec 2026, card 413): programsMenu_AddToQuickLaunch removed with its menu item

        private void programsMenu_Rename(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.RenameAppDialog(app, (bool? result) =>
            {
                MenuBar.OpenProgramsMenu();
            });
        }

        private void programsMenu_Remove(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.RemoveAppConfirm(app, (bool? result) =>
            {
                MenuBar.OpenProgramsMenu();
            });
        }

        private void programsMenu_Properties(object sender, RoutedEventArgs e)
        {
            MenuItem item = (MenuItem)sender;
            ApplicationInfo app = item.DataContext as ApplicationInfo;

            MenuBar._appGrabber.ShowAppProperties(app);
        }

        private void miProgramsChangeCategory_SubmenuOpened(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            ApplicationInfo ai = mi.DataContext as ApplicationInfo;
            mi.Items.Clear();

            // Dynamically add existing categories
            foreach (Category cat in MenuBar._appGrabber.CategoryList)
            {
                if (cat.Type == 0 && cat != ai.Category)
                {
                    MenuItem newItem = new MenuItem();
                    newItem.Header = cat.DisplayName;

                    object[] appNewCat = new object[] { ai, cat };
                    newItem.DataContext = appNewCat;

                    newItem.Click += new RoutedEventHandler(miProgramsChangeCategory_Click);
                    mi.Items.Add(newItem);
                }
            }

            // Add separated option to add new category
            if (mi.Items.Count > 0)
            {
                mi.Items.Add(new Separator());
            }

            MenuItem addCategoryItem = new MenuItem();
            addCategoryItem.Header = DisplayString.sProgramsMenu_AddToNewCategory;
            addCategoryItem.Click += miProgramsAddCategory_Click;
            addCategoryItem.DataContext = ai;

            mi.Items.Add(addCategoryItem);
        }

        private void miProgramsChangeCategory_Click(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            object[] appNewCat = mi.DataContext as object[];
            ApplicationInfo ai = appNewCat[0] as ApplicationInfo;
            Category newCat = appNewCat[1] as Category;

            ai.Category.Remove(ai);
            newCat.Add(ai);

            MenuBar._appGrabber.Save();
        }

        private void miProgramsAddCategory_Click(object sender, RoutedEventArgs e)
        {
            MenuItem mi = sender as MenuItem;
            ApplicationInfo ai = mi.DataContext as ApplicationInfo;

            Common.MessageControls.Input inputControl = new Common.MessageControls.Input();
            inputControl.Initialize(DisplayString.sAppGrabber_Untitled);

            CairoMessage.ShowControl(DisplayString.sProgramsMenu_AddCategoryInfo,
                DisplayString.sProgramsMenu_AddCategoryTitle,
                CairoMessageImage.Default,
                inputControl,
                DisplayString.sInterface_OK,
                DisplayString.sInterface_Cancel,
                (bool? result) => {
                    if (result == true)
                    {
                        Category newCat = new Category(inputControl.Text);
                        MenuBar._appGrabber.CategoryList.Add(newCat);

                        ai.Category.Remove(ai);
                        newCat.Add(ai);

                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }
        #endregion

        #region Category context menu
        private void ContextMenu_Opened(object sender, RoutedEventArgs e)
        {
            ContextMenu menu = sender as ContextMenu;
            Category category = menu.DataContext as Category;

            bool enableItems = category.Type <= 0;

            foreach (Control item in menu.Items)
            {
                item.IsEnabled = enableItems;

                if (item is MenuItem mi)
                {
                    if ((string)mi.CommandParameter == "MoveUp" && category.ParentCategoryList.IndexOf(category) <= CategoryList.MIN_CATEGORIES)
                    {
                        item.IsEnabled = false;
                    }
                    else if ((string)mi.CommandParameter == "MoveDown" && category.ParentCategoryList.IndexOf(category) >= category.ParentCategoryList.Count - 1)
                    {
                        item.IsEnabled = false;
                    }
                }
            }
        }
        
        private void categoryMenu_Rename(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;

            Common.MessageControls.Input inputControl = new Common.MessageControls.Input();
            inputControl.Initialize(category.Name);

            CairoMessage.ShowControl(string.Format(DisplayString.sProgramsMenu_RenameCategoryInfo, category.DisplayName),
                string.Format(DisplayString.sProgramsMenu_RenameTitle, category.DisplayName),
                CairoMessageImage.Default,
                inputControl,
                DisplayString.sInterface_Rename,
                DisplayString.sInterface_Cancel,
                (bool? result) => {
                    if (result == true)
                    {
                        category.Name = inputControl.Text;
                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }

        private void categoryMenu_Delete(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            CairoMessage.ShowOkCancel(string.Format(DisplayString.sProgramsMenu_DeleteCategoryInfo, category.DisplayName, MenuBar._appGrabber.CategoryList.GetSpecialCategory(AppCategoryType.All)),
                string.Format(DisplayString.sProgramsMenu_DeleteCategoryTitle, category.DisplayName),
                CairoMessageImage.Warning,
                DisplayString.sInterface_Yes,
                DisplayString.sInterface_No,
                (bool? result) => {
                    if (result == true)
                    {
                        catList.Remove(category);
                        MenuBar._appGrabber.Save();
                    }

                    MenuBar.OpenProgramsMenu();
                });
        }

        private void categoryMenu_MoveUp(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            catList.MoveCategory(category, -1);
            MenuBar._appGrabber.Save();
        }

        private void categoryMenu_MoveDown(object sender, RoutedEventArgs e)
        {
            MenuItem menuItem = sender as MenuItem;
            Category category = menuItem.DataContext as Category;
            CategoryList catList = category.ParentCategoryList;

            catList.MoveCategory(category, 1);
            MenuBar._appGrabber.Save();
        }
        #endregion
    }
}
