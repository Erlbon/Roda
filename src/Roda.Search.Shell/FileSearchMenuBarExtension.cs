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

        /// <summary>Opens or closes the search in the centre of the screen (Alt+Space, 1629B).</summary>
        void OnShowCentreSearch();
    }

    /// <summary>
    /// The desktop build's search box in the menu bar (825B, 826A): replaces the old Windows Search box. Shown when
    /// Settings.EnableMenuExtraSearch is on, like the old one; it does not depend on the Windows Search service.
    /// </summary>
    public sealed class FileSearchMenuBarExtension : UserControlMenuBarExtension, ISearchToggle
    {
        private readonly IAppGrabber _appGrabber;
        private readonly Settings _settings;
        private readonly ManagedShell.ShellManager _shell;   // its window list: switching to a window by name (1629B)
        private readonly List<FileSearchBox> _boxes = new List<FileSearchBox>();
        private CentreSearchWindow _centre;

        public FileSearchMenuBarExtension(IAppGrabber appGrabber, Settings settings, ManagedShell.ShellManager shell)
        {
            _appGrabber = appGrabber;
            _settings = settings;
            _shell = shell;
        }

        // 1901C (6 Dec 2026): the id in the saved order (MenuBarItemOrder)
        public override string ItemId => MenuBarItemOrder.Search;

        public override UserControl StartControl(IMenuBar host)
        {
            if (!RodaShellRole.FileSearchOn(_settings))   // 861A: always in the PE
                return null;
            if (Roda.ActionCentre.Placements.InPanel(_settings, Roda.ActionCentre.BarObject.Search))
                return null;   // 12 Dec 2026: search sits in the status panel's rail and opens in the centre

            var box = new FileSearchBox(host, _appGrabber, _shell);
            _boxes.Add(box);
            // 13 Dec 2026: moved here from the status panel, it moves back the same two ways, from the magnifier only, so
            // a drag in the search text stays a text selection
            if (Roda.ActionCentre.Placements.PanelOn(_settings))
                Roda.ActionCentre.BarObjectUi.AttachMoving(box.SearchHeader, Roda.ActionCentre.BarObject.Search, () => Roda.ActionCentre.BarPlace.MenuBar,
                    (o, place) => Roda.ActionCentre.ActionCentreHost.Instance?.MoveObject(o, place));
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

        /// <summary>13 Dec 2026: search in the status panel's rail is this same box, opening beside the rail (it had
        /// opened the search in the centre, and the box was gone). Win+S opens it while it is on screen.</summary>
        public FileSearchBox RailBox()
        {
            var box = new FileSearchBox(null, _appGrabber, _shell);
            box.ForRail();
            box.Loaded += (s, e) => { if (!_boxes.Contains(box)) _boxes.Add(box); };
            box.Unloaded += (s, e) => _boxes.Remove(box);
            return box;
        }

        public void OnShowSearch()
        {
            // 12 Dec 2026: with search in the status panel's rail there is no box in the menu bar; the key opens the
            // search in the centre instead
            if (_boxes.Count == 0)
            {
                OnShowCentreSearch();
                return;
            }

            foreach (var box in _boxes)
            {
                if (_settings.EnableMenuBarMultiMon)
                {
                    // the rail's box has no menu bar (Host is null) and is the only one, whichever screen the mouse is on
                    if (box.Host != null &&
                        !CursorHelper.IsCursorOnScreen(System.Windows.Forms.Screen.FromHandle(box.Host.GetHandle())))
                        continue;
                    box.ToggleSearch();
                    return;
                }

                box.ToggleSearch();
            }
        }

        // Roda addition (11 Dec 2026, 1629B): Alt+Space. The search opens in the centre of the screen with the mouse
        // on it, zooming out of that screen's menu-bar box, or closes if it is open. A menu-bar box that is open with
        // text in it grows into it: the text moves over and the box closes.
        public void OnShowCentreSearch()
        {
            if (_centre != null && _centre.IsOpen)
            {
                _centre.HideView();
                return;
            }

            var screen = System.Windows.Forms.Screen.FromPoint(System.Windows.Forms.Cursor.Position);
            string text = null;
            System.Drawing.Rectangle? from = null;
            foreach (var box in _boxes)
            {
                if (box.IsOpen)
                {
                    if (!string.IsNullOrWhiteSpace(box.Text)) text = box.Text;
                    box.Close();
                }
                if (from == null && box.Host != null &&
                    System.Windows.Forms.Screen.FromHandle(box.Host.GetHandle()).DeviceName == screen.DeviceName)
                {
                    from = box.ScreenRect();
                }
            }

            _centre ??= new CentreSearchWindow(_appGrabber, _shell);
            _centre.ShowOn(screen, text, from);
        }
    }
}
