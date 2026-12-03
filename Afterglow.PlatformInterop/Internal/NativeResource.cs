using System;
using System.Diagnostics.CodeAnalysis;
using System.Threading;

namespace Afterglow.PlatformInterop.Internal;

public abstract class NativeResource<T>(T handle) : IDisposable
{
    private int _isDisposed;

    public T Handle { get; } = handle;

    [ExcludeFromCodeCoverage]
    ~NativeResource()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) == 0)
            Dispose(false);
    }

    protected abstract void Dispose(bool disposing);

    public void Dispose()
    {
        if (Interlocked.Exchange(ref _isDisposed, 1) != 0)
            return;

        Dispose(true);
        GC.SuppressFinalize(this);
    }
}

public abstract class NativeResource(nint handle) : NativeResource<nint>(handle);
