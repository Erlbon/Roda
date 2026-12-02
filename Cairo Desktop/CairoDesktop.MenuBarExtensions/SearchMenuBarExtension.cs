using CairoDesktop.Application.Interfaces;
using CairoDesktop.Common;
using CairoDesktop.Infrastructure.ObjectModel;
using ManagedShell.Common.Helpers;
using ManagedShell.Interop;
using System;
using System.Collections.Generic;
using System.Threading;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Threading;
using CairoDesktop.Common.Helpers;

namespace CairoDesktop.MenuBarExtensions
{
    class SearchMenuBarExtension : UserControlMenuBarExtension
    {
        private readonly ICairoApplication _cairoApplication;
        private readonly Settings _settings;
        private readonly List<Search> _searchList = new List<Search>();
        private ObjectDataProvider _odp;
        private DispatcherTimer _searchCheck;

        internal SearchMenuBarExtension(ICairoApplication cairoApplication, Settings settings)
        {
            _cairoApplication = cairoApplication;
            _settings = settings;

            if (_settings.EnableMenuExtraSearch)
            {
                SetupSearch();
            }
            _settings.PropertyChanged += Settings_PropertyChanged;
        }

        private void Settings_PropertyChanged(object sender, System.ComponentModel.PropertyChangedEventArgs e)
        {
            if (e?.PropertyName == nameof(_settings.EnableMenuExtraSearch))
            {
                if (_odp == null && _settings.EnableMenuExtraSearch)
                {
                    SetupSearch();
                }
            }
        }

        public override UserControl StartControl(IMenuBar host)
        {
            if (!_settings.EnableMenuExtraSearch) 
                return null;

            Search search = new Search(host, _odp);
            _searchList.Add(search);
            return search;
        }

        public override void StopControl(IMenuBar host, UserControl control)
        {
            if (control is Search search && _searchList.Contains(search))
            {
                search.Host = null;
                _searchList.Remove(search);
            }
        }

        private void SetupSearch()
        {
            // Show the search button only if the service is running
            if (WindowsServices.QueryStatus("WSearch") == ServiceStatus.Running)
            {
                SetSearchProvider();
            }
            else if (_searchCheck == null)
            {
                // RodaPE change (2 Dec 2026, card 418): back off instead of asking every 5 s for ever:
                // the first check after 5 s, the second after 30 s, then every 5 minutes.
                _searchChecks = 0;
                _searchCheck = new DispatcherTimer(DispatcherPriority.Background, Dispatcher.CurrentDispatcher)
                {
                    Interval = TimeSpan.FromSeconds(5)
                };
                _searchCheck.Tick += searchCheck_Tick;
                _searchCheck.Start();
            }
        }

        private int _searchChecks;

        private void searchCheck_Tick(object sender, EventArgs e)
        {
            if (WindowsServices.QueryStatus("WSearch") == ServiceStatus.Running)
            {
                SetSearchProvider();
                _searchCheck?.Stop();
                _searchCheck = null;
                return;
            }

            _searchChecks++;
            if (_searchCheck != null)
            {
                _searchCheck.Interval = _searchChecks == 1 ? TimeSpan.FromSeconds(30) : TimeSpan.FromMinutes(5);
            }
        }

        private void SetSearchProvider()
        {
            if (_odp != null)
            {
                return;
            }

            var thread = new Thread(() =>
            {
                // this sometimes takes a while
                Type provider = typeof(SearchHelper);

                _cairoApplication.Dispatch(() =>
                {
                    _odp = new ObjectDataProvider
                    {
                        ObjectType = provider
                    };

                    foreach (var search in _searchList)
                    {
                        search.SetSearchProvider(_odp);
                    }
                });
            })
            {
                IsBackground = true
            };

            thread.SetApartmentState(ApartmentState.STA);
            thread.Start();
        }

        internal void OnShowSearch()
        {
            foreach (Search search in _searchList)
            {
                if (_settings.EnableMenuBarMultiMon)
                {
                    if (CursorHelper.IsCursorOnScreen(System.Windows.Forms.Screen.FromHandle(search.Host.GetHandle())))
                    {
                        search.ToggleSearch();
                        return;
                    }

                    continue;
                }

                search.ToggleSearch();
            }
        }
    }
}