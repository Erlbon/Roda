// Roda addition (12 Dec 2026). Licensed under the Apache License 2.0, like the rest of this tree. The owner: "We are
// going to build a second set." The icons are named resources, each a DataTemplate; a set is a resource dictionary of
// them. The thin set (Icons/Thin.xaml) lies underneath, so a set may draw some icons and leave the rest, and a set
// that is missing or broken leaves Roda with its icons. The coloured set is built in beside the thin one, with a second
// file of colours for dark themes. RodaPE has the thin set only.
using System;
using System.Collections.Generic;
using System.IO;
using System.Windows;
using System.Windows.Controls;
using ManagedShell.Common.Logging;

namespace Roda.Common
{
    public static class IconSets
    {
        /// <summary>The set Roda starts with, built in.</summary>
        public const string Thin = "Thin";

        /// <summary>The coloured set, also built in.</summary>
        public const string Colour = "Colour";

        /// <summary>The folder a set's file is in, beside the themes' folder.</summary>
        public const string Folder = "IconSets";

        /// <summary>The names of the icons: each set answers to "Icon." and one of these.</summary>
        public const string Programs = "Programs", Places = "Places", Machines = "Machines", Settings = "Settings",
            Sleep = "Sleep", SignOut = "SignOut", Restart = "Restart", ShutDown = "ShutDown", LightDark = "LightDark",
            LightDarkBar = "LightDarkBar",   // the same sign on the menu bar, where it is smaller
            PowerRail = "PowerRail",   // the power sign at the size of the rail's button: the coloured set's brass fills the box
            PowerPlan = "PowerPlan",   // the power plan item's dial and knob (PowerDial): the thin set's K1, the coloured set's K3 (3833)
            PinIn = "PinIn", PinOut = "PinOut",   // the pushpin pinned (stuck in, with its shadow) and not pinned (the whole needle)
            GroupAll = "GroupAll", GroupHome = "GroupHome", GroupWork = "GroupWork", GroupPlay = "GroupPlay", GroupPeople = "GroupPeople",   // Garrio's strip
            GroupHeart = "GroupHeart", GroupStar = "GroupStar", GroupMusic = "GroupMusic", GroupMask = "GroupMask", GroupEdit = "GroupEdit",
            Attach = "Attach",   // the paperclip in SoMe's reply field (3940B)
            Stick = "Stick",   // the bar, while a USB stick is in (4319C)
            RemoteWindow = "RemoteWindow", RemoteSignOut = "RemoteSignOut", RemoteDisconnect = "RemoteDisconnect";   // the bar, in a remote session

        public static string Key(string icon) => "Icon." + icon;

        /// <summary>An icon from the set in use. It follows a change of set by itself, and takes the colour of the
        /// text where it stands.</summary>
        public static ContentControl Icon(string icon)
        {
            var host = new ContentControl
            {
                Content = icon,
                Focusable = false,
                IsTabStop = false,
                HorizontalAlignment = HorizontalAlignment.Center,
                VerticalAlignment = VerticalAlignment.Center,
            };
            host.SetResourceReference(ContentControl.ContentTemplateProperty, Key(icon));
            return host;
        }

        /// <summary>The file of the chosen set in the first of <paramref name="locations"/> that has it; null for the
        /// built-in set, a set found nowhere, or a name that is not a plain file name.</summary>
        public static string FileFor(string set, IEnumerable<string> locations)
        {
            if (string.IsNullOrWhiteSpace(set) || IsBuiltIn(set)) return null;
            if (set.IndexOfAny(Path.GetInvalidFileNameChars()) >= 0) return null;
            foreach (string location in locations)
            {
                if (string.IsNullOrEmpty(location)) continue;
                string file = Path.Combine(location, Folder, set + ".xaml");
                if (File.Exists(file)) return file;
            }
            return null;
        }

        private static bool IsBuiltIn(string set) =>
            string.Equals(set, Thin, StringComparison.OrdinalIgnoreCase) || string.Equals(set, Colour, StringComparison.OrdinalIgnoreCase);

        private static ResourceDictionary BuiltIn(string file) =>
            new ResourceDictionary { Source = new Uri($"pack://application:,,,/Roda.Common;component/Icons/{file}.xaml") };

        /// <summary>Adds the thin set to <paramref name="resources"/>, and the chosen set over it.</summary>
        public static void Load(ResourceDictionary resources, string set, IEnumerable<string> locations, bool dark)
        {
            resources.MergedDictionaries.Add(BuiltIn(Thin));
            if (string.Equals(set, Colour, StringComparison.OrdinalIgnoreCase))
            {
                resources.MergedDictionaries.Add(BuiltIn(Colour));
                if (dark) resources.MergedDictionaries.Add(BuiltIn(Colour + ".Dark"));
                return;
            }
            string file = FileFor(set, locations);
            if (file == null)
            {
                if (!string.IsNullOrWhiteSpace(set) && !IsBuiltIn(set))
                    ShellLogger.Warning($"IconSets: set {set} not found; the thin set is shown");
                return;
            }
            try
            {
                resources.MergedDictionaries.Add(new ResourceDictionary { Source = new Uri(file) });
            }
            catch (Exception e)
            {
                ShellLogger.Error($"IconSets: unable to load {set}: {e.Message}");
            }
        }
    }
}
