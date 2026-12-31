// Licensed under the Apache License 2.0, like the rest of this tree.
using System.Windows;
using Roda.Common.Localization;

namespace Roda.Common
{
    /// <summary>The names of the window buttons (Roda-Look, Window.xaml) in Roda's language.</summary>
    public sealed class FrameWords : ResourceDictionary
    {
        public FrameWords()
        {
            this["RodaKeepOnTop"] = DisplayString.Translate("Keep on top");
            this["RodaStopKeepOnTop"] = DisplayString.Translate("Stop keeping on top");
            this["RodaMinimise"] = DisplayString.Translate("Minimise");
            this["RodaMaximise"] = DisplayString.Translate("Maximise");
            this["RodaRestore"] = DisplayString.Translate("Restore");
            this["RodaClose"] = DisplayString.Translate("Close");
        }
    }
}
