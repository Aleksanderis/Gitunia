using Gitunia.Core.Effects;
using Gitunia.Core.Clipboard;
using Gitunia.Core.Config.Models;
using Gitunia.Core.Conflicts;
using Gitunia.Core.FileTree;
using Gitunia.Core.ExternalTools;
using Gitunia.Core.Input;
using Gitunia.Core.FileHistory;
using Gitunia.Core.Reflog;
using Gitunia.Core.Sidebar;
using Gitunia.Core.Staging;
using Gitunia.Core.Visual;
using Gitunia.Core.Workspaces.Tabs;

namespace Gitunia.App.Tests.Fakes;

/// <summary>A shell that records what the runner asked of the terminal layer.</summary>
public sealed class RecordingShell : IShellEffects
{
    public List<string> Retries { get; } = [];

    public List<ReflogEntryActionEffect> EntryActions { get; } = [];

    public List<FileHistoryJumpEffect> FileHistoryJumps { get; } = [];

    public List<StageResolvedConflictEffect> StagedConflicts { get; } = [];

    public List<ConfigOptions> AppliedOptions { get; } = [];

    public List<ThemeChoice> AppliedThemes { get; } = [];

    public List<ContrastLevel> AppliedContrasts { get; } = [];

    public List<RouteActionEffect> Routed { get; } = [];

    public int EditorOpened { get; private set; }

    public List<LaunchExternalToolEffect> Tools { get; } = [];

    public List<MoveDiffCursorEffect> DiffCursorMoves { get; } = [];

    public int Flushed { get; private set; }

    public bool FlushSucceeds { get; set; } = true;

    public int Quits { get; private set; }

    public List<int> Jumps { get; } = [];

    public List<int> SelectedGraphIndexes { get; } = [];

    public List<SidebarRow> ShownStashes { get; } = [];

    public int StashLeft { get; private set; }

    public int StashFollowed { get; private set; }

    public List<int> CursorMoves { get; } = [];

    public List<string> OpenedFiles { get; } = [];

    public void RouteAction(RouteActionEffect effect) => Routed.Add(effect);

    public void CopyToClipboard(CopyToClipboardEffect effect)
    {
    }

    public void ReadClipboard(ReadClipboardEffect effect)
    {
    }

    public List<CopyVisualRangeEffect> RangeCopies { get; } = [];

    public void CopyVisualRange(CopyVisualRangeEffect effect) => RangeCopies.Add(effect);

    public void OfferTerminalRetry(TabId tabId, string noun, IReadOnlyList<string> arguments) =>
        Retries.Add($"{noun}|{string.Join(' ', arguments)}");

    public Exception? RunRetryFailure { get; set; }

    public List<RunTerminalRetryEffect> RunRetries { get; } = [];

    public void RunTerminalRetry(TabId tabId, string noun, IReadOnlyList<string> arguments)
    {
        RunRetries.Add(new RunTerminalRetryEffect(tabId, noun, arguments));
        if (RunRetryFailure is not null)
        {
            throw RunRetryFailure;
        }
    }

    public void StartReflogEntryAction(ReflogEntryActionEffect effect) => EntryActions.Add(effect);

    public void JumpToFileHistoryCommit(FileHistoryJumpEffect effect) => FileHistoryJumps.Add(effect);

    public void StageResolvedConflict(StageResolvedConflictEffect effect) => StagedConflicts.Add(effect);

    public void ApplyOptions(ConfigOptions options) => AppliedOptions.Add(options);

    public void ApplyContrast(ContrastLevel contrast) => AppliedContrasts.Add(contrast);

    public void ApplyTheme(ThemeChoice theme) => AppliedThemes.Add(theme);

    public void OpenConfigEditor() => EditorOpened++;

    public void MoveDiffCursor(MoveDiffCursorEffect effect) => DiffCursorMoves.Add(effect);

    public void LaunchExternalTool(LaunchExternalToolEffect effect) => Tools.Add(effect);

    public bool FlushSession()
    {
        Flushed++;

        return FlushSucceeds;
    }

    public void MoveDetailCursor(int row) => CursorMoves.Add(row);

    public void OpenFileContent(FileTreeRow row) => OpenedFiles.Add(row.Path);

    public void Quit() => Quits++;

    public void JumpToRow(int row) => Jumps.Add(row);

    public void SelectGraphIndex(int index) => SelectedGraphIndexes.Add(index);

    public void ShowStash(SidebarRow row) => ShownStashes.Add(row);

    public void LeaveStash() => StashLeft++;

    public void FollowStashCursor() => StashFollowed++;
}
