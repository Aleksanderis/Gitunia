using System.Collections.Immutable;

namespace Gitunia.Core.Editing;

/// <summary>What an event did to a text editor.</summary>
/// <param name="Effects">Clipboard and notices.</param>
/// <param name="FirstChangedRow">The first line the event can have changed.</param>
/// <param name="CopiedText">The text copied or cut, null for none.</param>
public sealed record TextEditResult(ImmutableArray<AppEffect> Effects, int FirstChangedRow, string? CopiedText = null);
