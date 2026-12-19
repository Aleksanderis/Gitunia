using System.Runtime.InteropServices;
using System.Text;
using Gitunia.Platform.Watching.Models;

namespace Gitunia.Platform.Watching;

/// <summary>
/// One inotify descriptor and the event descriptor that wakes its reader. Not thread safe: the owner locks around
/// everything but <see cref="Read"/>, and only the reading thread closes it.
/// </summary>
internal sealed class InotifyInstance
{
    private const int EventSize = 8;

    private readonly int _descriptor;
    private readonly int _wake;

    private InotifyInstance(int descriptor, int wake)
    {
        _descriptor = descriptor;
        _wake = wake;
    }

    public static InotifyInstance Open()
    {
        var descriptor = InotifyNative.Initialize(InotifyNative.CloseOnExec);
        if (descriptor < 0)
        {
            throw Failure("create an inotify instance");
        }

        var wake = InotifyNative.CreateEvent(0, InotifyNative.CloseOnExec);
        if (wake < 0)
        {
            var failure = Failure("create an event descriptor");
            _ = InotifyNative.Close(descriptor);
            throw failure;
        }

        return new InotifyInstance(descriptor, wake);
    }

    /// <summary>The watch descriptor, or -1 with the error in <see cref="Marshal.GetLastPInvokeError"/>.</summary>
    public int AddWatch(string path, uint mask) =>
        InotifyNative.AddWatch(_descriptor, Encoding.UTF8.GetBytes($"{path}\0"), mask);

    public void RemoveWatch(int watch) => _ = InotifyNative.RemoveWatch(_descriptor, watch);

    /// <summary>Makes the running or next <see cref="Read"/> return 0.</summary>
    public void Wake()
    {
        var one = BitConverter.GetBytes(1L);
        _ = InotifyNative.Write(_wake, one, EventSize);
    }

    /// <summary>Blocks until events arrive and returns their length, or 0 when woken.</summary>
    public int Read(byte[] buffer)
    {
        var descriptors = new[]
        {
            new PollDescriptor { Descriptor = _descriptor, Events = InotifyNative.PollReadable },
            new PollDescriptor { Descriptor = _wake, Events = InotifyNative.PollReadable },
        };

        while (true)
        {
            if (InotifyNative.Poll(descriptors, (nuint)descriptors.Length, -1) < 0)
            {
                ThrowUnlessTransient("wait for file events");
                continue;
            }

            if (descriptors[1].ReturnedEvents != 0)
            {
                return 0;
            }

            var length = (int)InotifyNative.Read(_descriptor, buffer, buffer.Length);
            if (length > 0)
            {
                return length;
            }

            ThrowUnlessTransient("read file events");
        }
    }

    public void Close()
    {
        _ = InotifyNative.Close(_descriptor);
        _ = InotifyNative.Close(_wake);
    }

    private static void ThrowUnlessTransient(string action)
    {
        if (Marshal.GetLastPInvokeError() is not (InotifyNative.Interrupted or InotifyNative.TryAgain))
        {
            throw Failure(action);
        }
    }

    private static IOException Failure(string action) =>
        new($"Could not {action} (errno {Marshal.GetLastPInvokeError()}).");
}
