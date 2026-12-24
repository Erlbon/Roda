using System;
using Roda.Application.Structs;

namespace Roda.Application.Interfaces
{
    public interface IMenuBar
    {
        event EventHandler PositionChanged;

        IntPtr GetHandle();
        
        bool GetIsPrimaryDisplay();

        MenuBarDimensions GetDimensions();

        void PeekDuringAutoHide(int msToPeek = 1000);
    }
}
