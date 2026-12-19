namespace Gitunia.Platform.Watching;

/// <summary>A subscription an event goes to, with its path of the directory the event happened in.</summary>
internal readonly record struct InotifyTarget(InotifySubscription Subscription, string Directory);
