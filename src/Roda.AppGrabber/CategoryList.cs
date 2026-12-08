using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Xml;
using ManagedShell.Common.Helpers;
using ManagedShell.Common.Logging;

namespace Roda.AppGrabber {

    public class CategoryList : ObservableCollection<Category> {

        public const int MIN_CATEGORIES = 3;
        public event EventHandler<EventArgs> CategoryChanged;

        /// <summary>
        /// Simple wrapper around an ObservableCollection of Category objects.
        /// </summary>
        public CategoryList(bool firstStart = false) {
            // add default categories
            Add(new Category("All", true, AppCategoryType.All));

            if (firstStart)
            {
                Add(new Category("Uncategorized", false, AppCategoryType.Uncategorized));
                Add(new Category("Quick Launch", false, AppCategoryType.QuickLaunch));
            }
        }

        /// <summary>
        /// Returns the category with the specified name.
        /// </summary>
        public Category GetCategory(string categoryName) {
            foreach (Category c in this) {
                if (c.Name == categoryName) {
                    return c;
                }
            }
            return null;
        }

        /// <summary>
        /// Returns the category with the specified name.
        /// </summary>
        public Category GetSpecialCategory(AppCategoryType type)
        {
            foreach (Category c in this)
            {
                if (c.Type == type)
                {
                    return c;
                }
            }

            // category wasn't found
            Category cat;
            switch (type)
            {
                case AppCategoryType.All:
                    cat = new Category("All", true, AppCategoryType.All);
                    Add(cat);
                    return cat;
                case AppCategoryType.Uncategorized:
                    cat = new Category("Uncategorized", true, AppCategoryType.Uncategorized);
                    Add(cat);
                    return cat;
                case AppCategoryType.QuickLaunch:
                    cat = new Category("Quick Launch", true, AppCategoryType.QuickLaunch);
                    Add(cat);
                    return cat;
                default:
                    return null;
            }
        }

        /// <summary>
        /// Add a Category object to this CategoryList.
        /// </summary>
        /// <param name="category">Category to add.</param>
        public new void Add(Category category) {
            base.Add(category);
            category.ParentCategoryList = this;
            category.CollectionChanged += Category_CollectionChanged;
        }

        /// <summary>Roda addition (8 Dec 2026): adds a category at a place in the list (as Add does, at an index).</summary>
        public void InsertCategory(int index, Category category)
        {
            index = Math.Max(0, Math.Min(index, Count));
            base.InsertItem(index, category);
            category.ParentCategoryList = this;
            category.CollectionChanged += Category_CollectionChanged;
        }

        /// <summary>
        /// Removes a Category object from this CategoryList.
        /// </summary>
        /// <param name="category">Category to remove.</param>
        public new void Remove(Category category)
        {
            // Don't allow removal of special categories
            if (category.Type > 0) return;

            // Move apps to uncategorized
            Category uncategorized = GetSpecialCategory(AppCategoryType.Uncategorized);
            for (int i = category.Count - 1; i >= 0; i--)
            {
                ApplicationInfo app = category[i];
                category.RemoveAt(i);
                uncategorized.Add(app);
            }
            // RodaPE change (2 Dec 2026, card 424): the hidden missing entries move along, so they are not lost
            uncategorized.MissingApps.AddRange(category.MissingApps);
            category.MissingApps.Clear();

            category.CollectionChanged -= Category_CollectionChanged;
            base.Remove(category);
        }

        private void Category_CollectionChanged(object sender, System.Collections.Specialized.NotifyCollectionChangedEventArgs e)
        {
            OnCategoryChanged(sender, new EventArgs());
        }

        /// <summary>
        /// Changes the index of the specified Category by the specified amount.
        /// Returns false if the index is outside the bounds of the list. Otherwise, true.
        /// </summary>
        /// <param name="category">Category to move.</param>
        /// <param name="delta">Number of places to move relative to starting index.</param>
        public bool MoveCategory(Category category, int delta) {
            int currentIndex = IndexOf(category);
            int requestedIndex = currentIndex + delta;
            if (requestedIndex < MIN_CATEGORIES || requestedIndex > Count - 1) {
                return false;
            } else {
                Move(currentIndex, requestedIndex);
            }
            return true;
        }

        public ObservableCollection<ApplicationInfo> FlatList {
            get {
                ObservableCollection<ApplicationInfo> rval = new ObservableCollection<ApplicationInfo>();
                foreach (Category cat in this) {
                    if (cat.Type == AppCategoryType.QuickLaunch || cat.Type == AppCategoryType.All) continue;
                    foreach (ApplicationInfo app in cat) {
                        rval.Add(app);
                    }
                }
                return rval;
            }
        }

        public void Serialize(string ConfigFile) {
            XmlDocument doc = new XmlDocument();
            XmlElement root = doc.CreateElement("CategoryList");
            doc.AppendChild(root);
            foreach (Category cat in this) {
                if (cat.Type != AppCategoryType.All)
                {
                    XmlElement catElement = doc.CreateElement("Category");
                    XmlAttribute catNameAttribute = doc.CreateAttribute("Name");
                    catNameAttribute.Value = cat.Name;
                    catElement.Attributes.Append(catNameAttribute);

                    XmlAttribute catShowInMenuAttribute = doc.CreateAttribute("ShowInMenu");
                    catShowInMenuAttribute.Value = cat.ShowInMenu.ToString();
                    catElement.Attributes.Append(catShowInMenuAttribute);

                    XmlAttribute catTypeAttribute = doc.CreateAttribute("Type");
                    catTypeAttribute.Value = ((int)cat.Type).ToString();
                    catElement.Attributes.Append(catTypeAttribute);

                    // Roda addition (8 Dec 2026, 2385A): a hidden group, and the finer categories hidden inside it
                    if (cat.IsHidden)
                    {
                        XmlAttribute hiddenAttribute = doc.CreateAttribute("Hidden");
                        hiddenAttribute.Value = "True";
                        catElement.Attributes.Append(hiddenAttribute);
                    }
                    if (cat.HiddenFiner.Count > 0)
                    {
                        XmlAttribute hiddenSubAttribute = doc.CreateAttribute("HiddenSub");
                        hiddenSubAttribute.Value = string.Join(";", cat.HiddenFiner.OrderBy(h => h, StringComparer.OrdinalIgnoreCase));
                        catElement.Attributes.Append(hiddenSubAttribute);
                    }

                    root.AppendChild(catElement);
                    // RodaPE change (2 Dec 2026, card 424): the entries hidden because their program was missing at
                    // start are written back too, so a save never deletes them.
                    foreach (ApplicationInfo app in cat.Concat(cat.MissingApps))
                    {
                        XmlElement appElement = doc.CreateElement("Application");
                        catElement.AppendChild(appElement);

                        XmlAttribute appAskAlwaysAdminAttribute = doc.CreateAttribute("AskAlwaysAdmin");
                        appAskAlwaysAdminAttribute.Value = app.AskAlwaysAdmin.ToString();
                        appElement.Attributes.Append(appAskAlwaysAdminAttribute);

                        XmlAttribute appAlwaysAdminAttribute = doc.CreateAttribute("AlwaysAdmin");
                        appAlwaysAdminAttribute.Value = app.AlwaysAdmin.ToString();
                        appElement.Attributes.Append(appAlwaysAdminAttribute);

                        XmlAttribute appAllowRunAsAdminAttribute = doc.CreateAttribute("AllowRunAsAdmin");
                        appAllowRunAsAdminAttribute.Value = app.AllowRunAsAdmin.ToString();
                        appElement.Attributes.Append(appAllowRunAsAdminAttribute);

                        // Roda addition (8 Dec 2026, 2376C 2378B): the finer category and the blue "new" dot
                        if (!string.IsNullOrEmpty(app.SubCategory))
                        {
                            XmlAttribute subAttribute = doc.CreateAttribute("Sub");
                            subAttribute.Value = app.SubCategory;
                            appElement.Attributes.Append(subAttribute);
                        }
                        if (app.IsHidden)
                        {
                            // Roda addition (8 Dec 2026, 2383A)
                            XmlAttribute appHiddenAttribute = doc.CreateAttribute("Hidden");
                            appHiddenAttribute.Value = "True";
                            appElement.Attributes.Append(appHiddenAttribute);
                        }
                        if (app.IsNew)
                        {
                            XmlAttribute newAttribute = doc.CreateAttribute("New");
                            newAttribute.Value = "True";
                            appElement.Attributes.Append(newAttribute);
                        }

                        XmlElement appNameElement = doc.CreateElement("Name");
                        appNameElement.InnerText = app.Name;
                        appElement.AppendChild(appNameElement);

                        XmlElement pathElement = doc.CreateElement("Path");
                        pathElement.InnerText = app.Path;
                        appElement.AppendChild(pathElement);

                        XmlElement targetElement = doc.CreateElement("Target");
                        targetElement.InnerText = app.Target ?? "";
                        appElement.AppendChild(targetElement);
                    }
                }
            }
            // RodaPE change (2 Dec 2026, card 425): written to .tmp, then swapped in (one .bak kept), never in place
            Roda.Common.Helpers.AtomicFile.Write(ConfigFile, tmp => doc.Save(tmp));
        }

        public static CategoryList Deserialize(string ConfigFile) {
            XmlDocument doc = new XmlDocument();
            doc.Load(ConfigFile);
            // RodaPE change (2 Dec 2026, card 424): the root and the children are found as elements (an XML declaration or
            // comment no longer breaks the read); one bad entry is skipped and logged instead of failing the whole file;
            // a missing <Target> reads as "". A file that cannot be read at all throws, and AppGrabberService.Load
            // renames it to .bad.
            XmlElement root = doc.DocumentElement;
            if (root == null) throw new XmlException("no root element");
            CategoryList catList = new CategoryList();
            foreach (XmlElement catElement in root.ChildNodes.OfType<XmlElement>()) {
                // get category
                Category cat = new Category();
                cat.Name = catElement.Attributes["Name"]?.Value ?? "Unknown";
                if (catElement.Attributes["Type"] != null)
                    cat.Type = (AppCategoryType)Convert.ToInt32(catElement.Attributes["Type"].Value);
                else
                {
                    // migration
                    if (cat.Name == "Uncategorized")
                        cat.Type = AppCategoryType.Uncategorized;
                    else if (cat.Name == "Quick Launch")
                        cat.Type = AppCategoryType.QuickLaunch;
                }
                if (catElement.Attributes["ShowInMenu"] != null)
                    cat.ShowInMenu = Convert.ToBoolean(catElement.Attributes["ShowInMenu"].Value);
                else
                {
                    // force hide quick launch and uncategorized
                    if (cat.Type == AppCategoryType.Uncategorized || cat.Type == AppCategoryType.QuickLaunch)
                        cat.ShowInMenu = false;
                }

                // Roda addition (8 Dec 2026, 2385A)
                if (catElement.Attributes["Hidden"] != null)
                    cat.IsHidden = string.Equals(catElement.Attributes["Hidden"].Value, "True", StringComparison.OrdinalIgnoreCase);
                if (catElement.Attributes["HiddenSub"] != null)
                    foreach (string sub in catElement.Attributes["HiddenSub"].Value.Split(';', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries))
                        cat.HiddenFiner.Add(sub);

                catList.Add(cat);

                foreach (XmlElement appElement in catElement.ChildNodes.OfType<XmlElement>()) {
                  try {
                    // get application
                    XmlElement[] parts = appElement.ChildNodes.OfType<XmlElement>().ToArray();
                    string Part(string name, int index) =>
                        (appElement[name] ?? (index < parts.Length ? parts[index] : null))?.InnerText;

                    ApplicationInfo app = new ApplicationInfo
                    {
                        Name = Part("Name", 0) ?? "",
                        Path = Part("Path", 1) ?? "",
                        Target = Part("Target", 2) ?? ""
                    };

                    if (appElement.Attributes["AskAlwaysAdmin"] != null)
                        app.AskAlwaysAdmin = Convert.ToBoolean(appElement.Attributes["AskAlwaysAdmin"].Value);

                    if (appElement.Attributes["AlwaysAdmin"] != null)
                        app.AlwaysAdmin = Convert.ToBoolean(appElement.Attributes["AlwaysAdmin"].Value);

                    // Roda addition (8 Dec 2026, 2376C 2378B)
                    if (appElement.Attributes["Sub"] != null)
                        app.SubCategory = appElement.Attributes["Sub"].Value;
                    if (appElement.Attributes["Hidden"] != null)
                        app.IsHidden = string.Equals(appElement.Attributes["Hidden"].Value, "True", StringComparison.OrdinalIgnoreCase);
                    if (appElement.Attributes["New"] != null)
                        app.IsNew = string.Equals(appElement.Attributes["New"].Value, "True", StringComparison.OrdinalIgnoreCase);

                    bool missing = !app.IsStoreApp && !ShellHelper.Exists(app.Path) && (!app.Path.EndsWith(".lnk") || string.IsNullOrEmpty(app.Target) || !ShellHelper.Exists(app.Target));

                    if (appElement.Attributes["AllowRunAsAdmin"] != null)
                        app.AllowRunAsAdmin = Convert.ToBoolean(appElement.Attributes["AllowRunAsAdmin"].Value);
                    else
                    {
                        // migration
                        if (app.IsStoreApp && EnvironmentHelper.IsWindows8OrBetter)
                        {
                            ManagedShell.UWPInterop.StoreApp storeApp = ManagedShell.UWPInterop.StoreAppHelper.AppList.GetAppByAumid(app.Target);

                            if (storeApp != null)
                            {
                                app.AllowRunAsAdmin = storeApp.EntryPoint == "Windows.FullTrustApplication";
                            }
                            else
                            {
                                app.AllowRunAsAdmin = false;
                            }
                        }
                        else
                        {
                            app.AllowRunAsAdmin = true;
                        }
                    }

                    if (missing)
                    {
                        // RodaPE change (2 Dec 2026, card 424): kept (hidden), not dropped, so the next save keeps it
                        ShellLogger.Debug($"[AppGrabber] {app.Path} does not exist; kept in the file, not shown");
                        cat.MissingApps.Add(app);
                        continue;
                    }

                    cat.Add(app);
                  } catch (Exception ex) {
                    ShellLogger.Warning($"[AppGrabber] skipped a damaged entry in category {cat.Name}: {ex.Message}");
                  }
                }
            }
            return catList;
        }

        protected virtual void OnCategoryChanged(object sender, EventArgs e)
        {
            CategoryChanged?.Invoke(sender, e);
        }
    }
}
