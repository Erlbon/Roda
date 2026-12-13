// Roda addition (10 Dec 2026, worklist W2). Licensed under the Apache License 2.0, like the rest of this tree.
using System;
using System.Windows;
using System.Windows.Automation.Peers;
using System.Windows.Automation.Provider;
using System.Windows.Controls;
using System.Windows.Input;
using Roda.Common;

namespace Roda.Taskbar
{
    /// <summary>The box of a window-bar entry, a list row or a tile. A plain Border is invisible to a screen reader, and
    /// these boxes are the window bar: they act on a mouse click only. This one is a button to Narrator and other
    /// readers: it has a name (AutomationProperties.Name, the window's title) and can be invoked, which does what a
    /// left click does. A mouse still works the same way. Since 11 Dec 2026 (2722) it is Roda's DecoBorder, so its corners
    /// are cut like every other box on the bars.</summary>
    public class AccessibleBorder : DecoBorder
    {
        // 2880A (13 Dec 2026): lets window-bar entries and tiles take the sunken pressed look on mouse-down.
        public static readonly DependencyProperty IsPressedProperty =
            DependencyProperty.Register(nameof(IsPressed), typeof(bool), typeof(AccessibleBorder), new PropertyMetadata(false));

        public bool IsPressed
        {
            get => (bool)GetValue(IsPressedProperty);
            private set => SetValue(IsPressedProperty, value);
        }

        protected override void OnMouseLeftButtonDown(MouseButtonEventArgs e)
        {
            IsPressed = true;
            base.OnMouseLeftButtonDown(e);
        }

        protected override void OnMouseLeftButtonUp(MouseButtonEventArgs e)
        {
            IsPressed = false;
            base.OnMouseLeftButtonUp(e);
        }

        protected override void OnMouseLeave(MouseEventArgs e)
        {
            IsPressed = false;
            base.OnMouseLeave(e);
        }

        protected override void OnLostMouseCapture(MouseEventArgs e)
        {
            IsPressed = false;
            base.OnLostMouseCapture(e);
        }

        protected override AutomationPeer OnCreateAutomationPeer() => new AccessibleBorderPeer(this);

        /// <summary>What a screen reader's "activate" does: the same as a click of the left button.</summary>
        internal void Invoke()
        {
            var args = new MouseButtonEventArgs(Mouse.PrimaryDevice, Environment.TickCount, MouseButton.Left)
            {
                RoutedEvent = MouseLeftButtonUpEvent,
                Source = this
            };
            RaiseEvent(args);
        }

        private sealed class AccessibleBorderPeer : FrameworkElementAutomationPeer, IInvokeProvider
        {
            private readonly AccessibleBorder _owner;

            public AccessibleBorderPeer(AccessibleBorder owner) : base(owner) => _owner = owner;

            protected override string GetClassNameCore() => "AccessibleBorder";

            protected override AutomationControlType GetAutomationControlTypeCore() => AutomationControlType.Button;

            protected override bool IsControlElementCore() => true;

            protected override bool IsContentElementCore() => true;

            public override object GetPattern(PatternInterface patternInterface) =>
                patternInterface == PatternInterface.Invoke ? this : base.GetPattern(patternInterface);

            void IInvokeProvider.Invoke()
            {
                if (!IsEnabled()) throw new System.Windows.Automation.ElementNotEnabledException();
                _owner.Dispatcher.BeginInvoke(new Action(_owner.Invoke));
            }
        }
    }
}
