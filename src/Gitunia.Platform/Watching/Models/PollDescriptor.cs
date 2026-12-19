using System.Runtime.InteropServices;

namespace Gitunia.Platform.Watching.Models;

/// <summary>The <c>pollfd</c> structure of <c>poll(2)</c>.</summary>
[StructLayout(LayoutKind.Sequential)]
internal struct PollDescriptor
{
    public int Descriptor;
    public short Events;
    public short ReturnedEvents;
}
