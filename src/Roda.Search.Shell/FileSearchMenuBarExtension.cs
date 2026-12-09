using Roda.AppGrabber;
using Roda.Application.Interfaces;
using Roda.Common;
using Roda.Common.Helpers;
using Roda.Infrastructure.ObjectModel;
using System.Collections.Generic;
using System.Windows.Controls;

namespace Roda.Search.Shell
{
    /// <summary>A menu-bar search box that Win+S (the ToggleSearch command) can open and close.</summary>
    public interface ISearchToggle
    {
        void OnShowSearch();
    }

    /// <summary>
    /// The desktop build's search box in the menu bar (825B, 826A): replaces the old Windows Search box. Shown when
    /// Settings.EnableMenuExtraSearch is on, like the old one; it does not depend on the Windows Search service.
    /// </summary>
    public sealed class FileSearchMenuBarExtension : UserControlMenuBarExtension, ISearchToggle
    {
        private readonly IAppGrabber _appGrabber;
        private readonly Settings _settings;
        private readonly List<FileSearchBox> _boxes = new List<FileSearchBox>();

        public FileSearchMenuBarExtension(IAppGrabber appGrabber, Settings settings)
        {
            _appGrabber = appGrabber;
            _settings = settings;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.Search;

        public override UserControl StartControl(IMenuBar host)
        {
            if (!RodaShellRole.FileSearchOn(_settings))   // 861A: always in the PE
                return null;

            var box = new FileSearchBox(host, _appGrabber);
            _boxes.Add(box);
            return box;
        }

        public override void StopControl(IMenuBar host, UserControl control)
        {
            if (control is FileSearchBox box && _boxes.Contains(box))
            {
                box.Host = null;
                _boxes.Remove(box);
            }
        }

        public void OnShowSearch()
        {
            foreach (var box in _boxes)
            {
                if (_settings.EnableMenuBarMultiMon)
                {
                    if (box.Host != null &&
                        CursorHelper.IsCursorOnScreen(System.Windows.Forms.Screen.FromHandle(box.Host.GetHandle())))
                    {
                        box.ToggleSearch();
                        return;
                    }

                    continue;
                }

                box.ToggleSearch();
            }
        }
    }
}
