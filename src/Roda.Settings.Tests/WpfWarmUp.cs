using System.Runtime.CompilerServices;
using System.Threading;
using System.Windows;

namespace Roda.Settings.Tests
{
    // WPF's controls set themselves up the first time they are used, and that set-up can stop on itself when several threads
    // do it at once: one thread holds the XAML schema lock and waits for a control's static constructor, while another thread
    // runs that constructor and waits for the lock. The window tests start a thread each, so every test run did it at once.
    // Running every control's static constructor here, on one thread, before the first test, leaves nothing to set up later.
    internal static class WpfWarmUp
    {
        [ModuleInitializer]
        internal static void Run()
        {
            var warm = new Thread(() =>
            {
                foreach (var assembly in new[] { typeof(FrameworkElement).Assembly, typeof(UIElement).Assembly })
                {
                    foreach (var type in assembly.GetTypes())
                    {
                        if (!type.ContainsGenericParameters && (typeof(UIElement).IsAssignableFrom(type) || type.Name is "StyleHelper" or "FrameworkElementFactory"))
                        {
                            RuntimeHelpers.RunClassConstructor(type.TypeHandle);
                        }
                    }
                }
            });
            warm.SetApartmentState(ApartmentState.STA);
            warm.Start();
            warm.Join();
        }
    }
}
