using System;
using System.Windows;

namespace Roda.Find
{
    public partial class App : Application
    {
        protected override void OnStartup(StartupEventArgs e)
        {
            base.OnStartup(e);
            string query = null;
            for (int i = 0; i < e.Args.Length - 1; i++)
            {
                if (string.Equals(e.Args[i], "--query", StringComparison.OrdinalIgnoreCase)) query = e.Args[i + 1];
                if (string.Equals(e.Args[i], "--walk", StringComparison.OrdinalIgnoreCase)) Find.MainWindow.WalkFolder = e.Args[i + 1];
            }
            var window = new MainWindow(query);
            MainWindow = window;
            window.Show();
        }
    }
}
