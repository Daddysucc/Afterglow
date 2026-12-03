using System;
using System.Diagnostics;

namespace Afterglow.PlatformInterop.Internal;

internal class WndProcBroadcaster
{
    public event EventHandler<WndProcMessage>? MessageBroadcasted;

    public void BroadcastMessage(uint message, nint wParam, nint lParam)
    {
        var handlers = MessageBroadcasted?.GetInvocationList();
        if (handlers is null)
            return;

        var msg = new WndProcMessage(message, wParam, lParam);
        foreach (var handler in handlers)
        {
            try
            {
                ((EventHandler<WndProcMessage>)handler)(this, msg);
            }
            catch (Exception ex)
            {
                Debug.WriteLine($"WndProc listener failed: {ex}");
            }
        }
    }
}
