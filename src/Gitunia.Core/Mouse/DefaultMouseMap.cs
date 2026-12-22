using Gitunia.Core.Hints;
using Gitunia.Core.Keymap;
using Gitunia.Core.Keymap.Models;

namespace Gitunia.Core.Mouse;

/// <summary>The default mouse map, written as data. It mirrors the mouse table in <c>docs/internal/ux-mouse.md</c> (a test checks that).</summary>
public static class DefaultMouseMap
{
    /// <summary>The view of the tab row.</summary>
    public const string TabsView = "Tabs";

    /// <summary>The <c>*</c> of a dirty tab chip; a click activates that tab and opens its Changes view (#331).</summary>
    public const string TabDirtyMarker = "TabDirtyMarker";

    /// <summary>The commands button at the right end of the tab row; a click opens the command palette, the menu of every action.</summary>
    public const string CommandsButton = "CommandsButton";
    /// <summary>The "+" button after the last tab; a click opens the repository picker for a new tab, like <c>Ctrl-t</c>.</summary>
    public const string NewTabButton = "NewTabButton";

    /// <summary>The chips of the in-progress operation banner (#37): each is a view of its own, a click runs the
    /// action its keys run.</summary>
    public const string BannerContinueButton = "BannerButton.Continue";

    public const string BannerAbortButton = "BannerButton.Abort";

    public const string BannerSkipButton = "BannerButton.Skip";

    /// <summary>The resolve hint of the conflict banner.</summary>
    public const string BannerResolveButton = "BannerButton.Resolve";

    /// <summary>The same hint when the editor takes none of the files.</summary>
    public const string BannerMergetoolButton = "BannerButton.Mergetool";

    /// <summary>The graph's conflicts row: one click opens the editor (#1592).</summary>
    public const string GraphConflictsRow = "GraphRow.Conflicts";

    /// <summary>The same row when the editor takes none of the files.</summary>
    public const string GraphMergetoolRow = "GraphRow.Mergetool";

    /// <summary>
    /// The <c>...</c> marker at the right edge of the selected graph or sidebar row;
    /// a click opens the row's actions menu (#479).
    /// </summary>
    public const string RowMenuButton = "RowMenuButton";

    /// <summary>
    /// The fetch, pull and push chips of the tab row, and the cancel chip that replaces them while one runs (#456).
    /// </summary>
    public const string RemoteFetchButton = "RemoteButton.Fetch";

    public const string RemotePullButton = "RemoteButton.Pull";

    public const string RemotePushButton = "RemoteButton.Push";

    public const string RemoteCancelButton = "RemoteButton.Cancel";

    /// <summary>The view of everything outside an open overlay: a click there closes the overlay.</summary>
    public const string BackdropView = "Backdrop";

    /// <summary>The buttons in the diff pane's title row: each is a view of its own so the map can bind a click to its action.</summary>
    public const string DiffPreviousFileButton = "DiffButton.PreviousFile";

    public const string DiffNextFileButton = "DiffButton.NextFile";

    public const string DiffPreviousHunkButton = "DiffButton.PreviousHunk";

    public const string DiffNextHunkButton = "DiffButton.NextHunk";

    public const string DiffWrapButton = "DiffButton.Wrap";

    public const string DiffZoomButton = "DiffButton.Zoom";

    /// <summary>The <c>view ▾</c> dropdown: context, whole file, ignore space, split and wrap (#645).</summary>
    public const string DiffViewButton = "DiffButton.View";

    /// <summary>The staging buttons of the Changes view diff's title row (#343): stage or unstage the hunk, discard it.</summary>
    public const string DiffStageButton = "DiffButton.Stage";

    /// <summary>The <c>resolve</c> button of a conflicted file's diff (#1592).</summary>
    public const string DiffResolveButton = "DiffButton.Resolve";

    public const string DiffUnstageButton = "DiffButton.Unstage";

    public const string DiffDiscardButton = "DiffButton.Discard";

    /// <summary>The tab labels in the detail pane's title row: each is a view of its own so the map can bind a click to its action.</summary>
    public const string DetailDetailsTab = "DetailTab.Details";

    public const string DetailChangesTab = "DetailTab.Changes";

    public const string DetailFilesTab = "DetailTab.Files";

    /// <summary>The <c>view ▾</c> dropdown of the Changes and Files tabs' title row (#646).</summary>
    public const string DetailViewButton = "DetailTab.View";

    /// <summary>Picker row buttons, shown on the highlighted row.</summary>
    public const string PickerPinButton = "PickerButton.Pin";

    public const string PickerRemoveButton = "PickerButton.Remove";

    /// <summary>Picker buttons on the hint line: clone a repository, initialise a directory.</summary>
    public const string PickerCloneButton = "PickerButton.Clone";

    public const string PickerInitButton = "PickerButton.Init";

    /// <summary>Picker footer chips for the keys every picker has: open the highlighted row, close the picker.</summary>
    public const string PickerAcceptButton = "PickerButton.Accept";

    public const string PickerCloseButton = "PickerButton.Close";

    /// <summary>The checkboxes and the Commit button in the option row of the working-tree message box.</summary>
    public const string MessageSignOffButton = "MessageButton.SignOff";

    public const string MessageNoVerifyButton = "MessageButton.NoVerify";

    public const string MessageAmendButton = "MessageButton.Amend";

    public const string MessageCommitButton = "MessageButton.Commit";

    /// <summary>The buttons in the title rows of the two Changes view file lists: <c>stage all</c> (Unstaged) and <c>unstage all</c> (Staged).</summary>
    public const string StageAllButton = "ListButton.StageAll";

    public const string UnstageAllButton = "ListButton.UnstageAll";

    /// <summary>The <c>view ▾</c> dropdown in the title row of both Changes view file lists (#646).</summary>
    public const string ListViewButton = "ListButton.View";

    /// <summary>The <c>diff ›</c> chip in the title row of both Changes view file lists, shown on screens under 80
    /// columns where the diff is not beside the list (#376).</summary>
    public const string ListDiffButton = "ListButton.Diff";

    /// <summary>The <c>resolve</c> chip in the Unstaged list's title row, shown while the cursor is on a conflicted
    /// file (#701).</summary>
    public const string ListResolveButton = "ListButton.Resolve";

    /// <summary>The chips under the reflog list (#442) and a row of its ref picker (#441): each is a view of
    /// its own, a click runs the action its key runs on the highlighted entry.</summary>
    public const string ReflogSelectButton = "ReflogButton.Select";

    public const string ReflogResetButton = "ReflogButton.Reset";

    public const string ReflogBranchButton = "ReflogButton.Branch";

    public const string ReflogCheckoutButton = "ReflogButton.Checkout";

    public const string ReflogPickerRow = "ReflogPicker";

    /// <summary>The row under the file history that selects the highlighted commit in the graph (#1115).</summary>
    public const string FileHistorySelectButton = "FileHistoryButton.Select";
    /// <summary>The chip under the blame view: a click runs the action its key runs on the highlighted line.</summary>
    public const string BlameShowButton = "BlameButton.Show";

    /// <summary>The chip `Alt-p` under the blame view: blame at the parent of the highlighted line's commit.</summary>
    public const string BlameParentButton = "BlameButton.Parent";

    /// <summary>The chip `space H` under the blame view: the history of the blamed file.</summary>
    public const string BlameHistoryButton = "BlameButton.History";

    /// <summary>The chip of the blame view that opens the history of the highlighted line.</summary>
    public const string BlameLineHistoryButton = "BlameButton.LineHistory";

    /// <summary>The <c>view ▾</c> button in the blame view's title row: its view options dropdown.</summary>
    public const string BlameViewButton = "BlameButton.View";

    /// <summary>The chips under the rebase todo editor (#458): each is a view of its own, a click runs the action
    /// its key runs on the highlighted commit.</summary>
    public const string RebasePickButton = "RebaseButton.Pick";

    public const string RebaseRewordButton = "RebaseButton.Reword";

    public const string RebaseSquashButton = "RebaseButton.Squash";

    public const string RebaseFixupButton = "RebaseButton.Fixup";

    public const string RebaseDropButton = "RebaseButton.Drop";

    public const string RebaseMoveUpButton = "RebaseButton.Up";

    public const string RebaseMoveDownButton = "RebaseButton.Down";

    public const string RebaseStartButton = "RebaseButton.Start";

    public const string RebaseCancelButton = "RebaseButton.Cancel";

    /// <summary>The chips under the conflict editor (#689): each is a view of its own, a click runs the action its
    /// key runs on the hunk under the cursor.</summary>
    public const string ConflictOursButton = "ConflictButton.Ours";

    public const string ConflictTheirsButton = "ConflictButton.Theirs";

    public const string ConflictBothButton = "ConflictButton.Both";

    public const string ConflictAllOursButton = "ConflictButton.AllOurs";

    public const string ConflictAllTheirsButton = "ConflictButton.AllTheirs";

    public const string ConflictUndoButton = "ConflictButton.Undo";

    public const string ConflictNextButton = "ConflictButton.Next";

    public const string ConflictPreviousButton = "ConflictButton.Previous";

    public const string ConflictSaveButton = "ConflictButton.Save";

    public const string ConflictCancelButton = "ConflictButton.Cancel";

    public const string ConflictRedoButton = "ConflictButton.Redo";

    public const string ConflictUntakeButton = "ConflictButton.Untake";

    public const string ConflictEditButton = "ConflictButton.Edit";

    public const string ConflictBaseButton = "ConflictButton.Base";

    public const string ConflictRecreateButton = "ConflictButton.Recreate";

    public const string ConflictEditDoneButton = "ConflictButton.EditDone";

    public const string ConflictTakeButton = "ConflictButton.Take";

    public const string ConflictPaneButton = "ConflictButton.Pane";

    public const string ConflictSelectButton = "ConflictButton.Select";

    public const string ConflictScrollLeftButton = "ConflictButton.ScrollLeft";

    public const string ConflictScrollRightButton = "ConflictButton.ScrollRight";

    /// <summary>The setting row, the <c>[+]</c> marker and the <c>[x]</c> marker of the settings screen (#523):
    /// each is a view of its own, a click runs the action its key runs on the row the click selected.</summary>
    public const string SettingsEditButton = "SettingsButton.Edit";

    public const string SettingsAddButton = "SettingsButton.Add";

    public const string SettingsRemoveButton = "SettingsButton.Remove";

    /// <summary>A tab label of the help overlay (#652); the click target is the tab's number, from 1.</summary>
    public const string HelpTabLabel = "HelpTab";

    /// <summary>A parent row of the mainline overlay of a cherry-pick or revert of a merge commit (#449); the click
    /// target is the parent's number.</summary>
    public const string MainlineParentRow = "MainlineParent";

    /// <summary>The two answer rows of a confirm dialog: each is a view of its own so a click on it answers like <c>y</c> or <c>n</c>.</summary>
    public const string ConfirmYesButton = "ConfirmButton.Yes";

    public const string ConfirmNoButton = "ConfirmButton.No";

    /// <summary>
    /// The rows a wheel notch moves in a pane or a long list (the graph, the details, the settings, the reflog), and the
    /// lines the message box scrolls: the one step of the wheel outside the popups (docs/internal/ui-consistency.md,
    /// decision 4). Nothing else holds a wheel step.
    /// </summary>
    public const int WheelLines = 3;

    /// <summary>The rows a wheel notch moves in a popup of at most a screen of entries: the palette, the menus, the pickers and the prompt popup.</summary>
    public const int PopupWheelLines = 1;

    /// <summary>The prompt popup (a text, filter or choice prompt); the wheel moves its highlighted row.</summary>
    public const string PromptPopupView = "PromptPopup";

    /// <summary>A row of the prompt popup's list; the click target says which one (see <see cref="ActionIds.PromptRow"/>).</summary>
    public const string PromptRowButton = "PromptRow";

    /// <summary>Views that inherit from <c>Lists</c>; the others stand alone.</summary>
    public static IReadOnlyDictionary<string, string> ViewParents { get; } = new Dictionary<string, string>
    {
        [DefaultKeymap.GraphView] = DefaultKeymap.ListsView,
        [DefaultKeymap.DetailView] = DefaultKeymap.ListsView,
        [DefaultKeymap.DetailChangesView] = DefaultKeymap.DetailView,
        [DefaultKeymap.DetailFilesView] = DefaultKeymap.DetailView,
        [DefaultKeymap.SidebarView] = DefaultKeymap.ListsView,
        [DefaultKeymap.DiffView] = DefaultKeymap.ListsView,
        [DefaultKeymap.WorkingUnstagedView] = DefaultKeymap.ListsView,
        [DefaultKeymap.WorkingStagedView] = DefaultKeymap.ListsView,
        [DefaultKeymap.WorkingUnstagedDiffView] = DefaultKeymap.ListsView,
        [DefaultKeymap.WorkingStagedDiffView] = DefaultKeymap.ListsView,
    };

    /// <summary>The views of the overlays: their gestures run even though an open overlay otherwise suppresses the panes behind it.</summary>
    public static IReadOnlyList<string> OverlayViews { get; } =
    [
        DefaultKeymap.HelpView,
        DefaultKeymap.MessagesView,
        DefaultKeymap.ReflogView,
        DefaultKeymap.FileHistoryView,
        FileHistorySelectButton,
        DefaultKeymap.BlameView,
        BlameShowButton,
        BlameParentButton,
        BlameHistoryButton,
        BlameLineHistoryButton,
        BlameViewButton,
        DefaultKeymap.RebaseEditorView,
        RebasePickButton,
        RebaseRewordButton,
        RebaseSquashButton,
        RebaseFixupButton,
        RebaseDropButton,
        RebaseMoveUpButton,
        RebaseMoveDownButton,
        RebaseStartButton,
        RebaseCancelButton,
        DefaultKeymap.ConflictSideView,
        DefaultKeymap.ConflictResultView,
        ConflictOursButton,
        ConflictTheirsButton,
        ConflictBothButton,
        ConflictAllOursButton,
        ConflictAllTheirsButton,
        ConflictUndoButton,
        ConflictNextButton,
        ConflictPreviousButton,
        ConflictSaveButton,
        ConflictCancelButton,
        ConflictRedoButton,
        ConflictUntakeButton,
        ConflictEditButton,
        ConflictBaseButton,
        ConflictRecreateButton,
        ConflictEditDoneButton,
        ConflictTakeButton,
        ConflictPaneButton,
        ConflictScrollLeftButton,
        ConflictScrollRightButton,
        ConflictSelectButton,
        DefaultKeymap.SettingsView,
        SettingsEditButton,
        SettingsAddButton,
        SettingsRemoveButton,
        DefaultKeymap.PaletteView,
        DefaultKeymap.ContextMenuView,
        BackdropView,
        ReflogSelectButton,
        ReflogResetButton,
        ReflogBranchButton,
        ReflogCheckoutButton,
        ReflogPickerRow,
        MainlineParentRow,
        PromptPopupView,
        PromptRowButton,
        HelpTabLabel,
        ConfirmYesButton,
        ConfirmNoButton,
    ];

    /// <summary>
    /// The mouse view of the overlay row or button whose click runs <paramref name="action"/>, null when none does: the
    /// chips of the reflog, the blame view and the file history name their action (<see cref="KeyHint"/>) and
    /// the click is resolved here.
    /// </summary>
    /// <param name="action">The action.</param>
    public static string? ClickViewOf(ActionId action) =>
        CreateBindings()
            .Where(binding => binding.Gesture == MouseGesture.Click
                && binding.Action == action
                && OverlayViews.Contains(binding.View))
            .Select(binding => binding.View)
            .FirstOrDefault();

    public static MouseMap Create() => new(CreateBindings(), ViewParents);

    public static IReadOnlyList<MouseBinding> CreateBindings() =>
    [
        new(DefaultKeymap.ListsView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.ListsView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(DefaultKeymap.GraphView, MouseGesture.DoubleClick, ActionIds.MenuOpenForRow),
        new(DefaultKeymap.DetailView, MouseGesture.DoubleClick, ActionIds.DetailOpenDiff),
        new(DefaultKeymap.DetailView, MouseGesture.Click, ActionIds.DetailToggleFolder),
        new(DefaultKeymap.SidebarView, MouseGesture.Click, ActionIds.SidebarActivate),
        new(TabsView, MouseGesture.Click, ActionIds.TabNext, UsesTarget: true),
        new(TabsView, MouseGesture.DragBack, ActionIds.TabMoveLeft, UsesTarget: true),
        new(TabsView, MouseGesture.DragForward, ActionIds.TabMoveRight, UsesTarget: true),
        new(TabDirtyMarker, MouseGesture.Click, ActionIds.WorkingTreeOpen),
        new(DefaultKeymap.PickerView, MouseGesture.DoubleClick, ActionIds.PickerAccept),
        new(DefaultKeymap.PickerView, MouseGesture.WheelUp, ActionIds.PickerPrevious, PopupWheelLines),
        new(DefaultKeymap.PickerView, MouseGesture.WheelDown, ActionIds.PickerNext, PopupWheelLines),
        new(DefaultKeymap.WorkingUnstagedView, MouseGesture.Click, ActionIds.WorkingTreeToggleFolder),
        new(DefaultKeymap.WorkingStagedView, MouseGesture.Click, ActionIds.WorkingTreeToggleFolder),
        new(DefaultKeymap.WorkingUnstagedView, MouseGesture.DoubleClick, ActionIds.WorkingTreeStage),
        new(DefaultKeymap.WorkingStagedView, MouseGesture.DoubleClick, ActionIds.WorkingTreeUnstage),
        new(DefaultKeymap.WorkingMessageView, MouseGesture.Click, ActionIds.WorkingTreeEditMessage),
        new(DefaultKeymap.WorkingMessageView, MouseGesture.DoubleClick, ActionIds.WorkingTreeMessageSelectWord),
        new(
            DefaultKeymap.WorkingMessageView,
            MouseGesture.WheelUp,
            ActionIds.WorkingTreeMessageScrollUp,
            WheelLines),
        new(
            DefaultKeymap.WorkingMessageView,
            MouseGesture.WheelDown,
            ActionIds.WorkingTreeMessageScrollDown,
            WheelLines),
        new(MessageSignOffButton, MouseGesture.Click, ActionIds.WorkingTreeToggleSignOff),
        new(MessageNoVerifyButton, MouseGesture.Click, ActionIds.WorkingTreeToggleNoVerify),
        new(MessageAmendButton, MouseGesture.Click, ActionIds.WorkingTreeToggleAmend),
        new(MessageCommitButton, MouseGesture.Click, ActionIds.WorkingTreeCommit),
        new(DefaultKeymap.WorkingUnstagedDiffView, MouseGesture.DoubleClick, ActionIds.VisualSelectWord),
        new(DefaultKeymap.WorkingStagedDiffView, MouseGesture.DoubleClick, ActionIds.VisualSelectWord),
        new(DefaultKeymap.DiffView, MouseGesture.DoubleClick, ActionIds.VisualSelectWord),
        new(DefaultKeymap.DiffView, MouseGesture.WheelHorizontalBack, ActionIds.DiffScrollLeft),
        new(DefaultKeymap.DiffView, MouseGesture.WheelHorizontalForward, ActionIds.DiffScrollRight),
        new(DefaultKeymap.WorkingUnstagedDiffView, MouseGesture.WheelHorizontalBack, ActionIds.DiffScrollLeft),
        new(DefaultKeymap.WorkingUnstagedDiffView, MouseGesture.WheelHorizontalForward, ActionIds.DiffScrollRight),
        new(DefaultKeymap.WorkingStagedDiffView, MouseGesture.WheelHorizontalBack, ActionIds.DiffScrollLeft),
        new(DefaultKeymap.WorkingStagedDiffView, MouseGesture.WheelHorizontalForward, ActionIds.DiffScrollRight),
        new(DefaultKeymap.DiffView, MouseGesture.TripleClick, ActionIds.VisualSelectLine),
        new(DefaultKeymap.DetailView, MouseGesture.TripleClick, ActionIds.VisualSelectLine),
        new(DefaultKeymap.ListsView, MouseGesture.DragStart, ActionIds.VisualToggle),
        new(DefaultKeymap.ListsView, MouseGesture.DragUp, ActionIds.ListUp, UsesTarget: true),
        new(DefaultKeymap.ListsView, MouseGesture.DragDown, ActionIds.ListDown, UsesTarget: true),
        new(RowMenuButton, MouseGesture.Click, ActionIds.MenuOpenForRow),
        new(CommandsButton, MouseGesture.Click, ActionIds.PaletteOpen),
        new(NewTabButton, MouseGesture.Click, ActionIds.PickerOpen),
        new(RemoteFetchButton, MouseGesture.Click, ActionIds.RemoteFetch),
        new(RemotePullButton, MouseGesture.Click, ActionIds.RemotePull),
        new(RemotePushButton, MouseGesture.Click, ActionIds.RemotePush),
        new(RemoteCancelButton, MouseGesture.Click, ActionIds.RemoteCancel),
        new(BannerContinueButton, MouseGesture.Click, ActionIds.OperationContinue),
        new(BannerAbortButton, MouseGesture.Click, ActionIds.OperationAbort),
        new(BannerSkipButton, MouseGesture.Click, ActionIds.OperationSkip),
        new(BannerResolveButton, MouseGesture.Click, ActionIds.ConflictOpen),
        new(BannerMergetoolButton, MouseGesture.Click, ActionIds.ToolMergetool),
        new(GraphConflictsRow, MouseGesture.Click, ActionIds.ConflictOpen),
        new(GraphMergetoolRow, MouseGesture.Click, ActionIds.ToolMergetool),
        new(DefaultKeymap.HelpView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.HelpView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(DefaultKeymap.MessagesView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.MessagesView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(DefaultKeymap.ReflogView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.ReflogView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(DefaultKeymap.FileHistoryView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.FileHistoryView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(FileHistorySelectButton, MouseGesture.Click, ActionIds.FileHistorySelectCommit),
        new(DefaultKeymap.BlameView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.BlameView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(DefaultKeymap.BlameView, MouseGesture.DragStart, ActionIds.VisualToggle),
        new(DefaultKeymap.BlameView, MouseGesture.DoubleClick, ActionIds.VisualSelectWord),
        new(DefaultKeymap.BlameView, MouseGesture.TripleClick, ActionIds.VisualSelectLine),
        new(BlameShowButton, MouseGesture.Click, ActionIds.BlameShowCommit),
        new(BlameParentButton, MouseGesture.Click, ActionIds.BlameParent),
        new(BlameHistoryButton, MouseGesture.Click, ActionIds.FileHistoryOpen),
        new(BlameLineHistoryButton, MouseGesture.Click, ActionIds.LineHistoryOpen),
        new(BlameViewButton, MouseGesture.Click, ActionIds.BlameOpenViewOptions),
        new(DefaultKeymap.RebaseEditorView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.RebaseEditorView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(RebasePickButton, MouseGesture.Click, ActionIds.RebaseEditorPick),
        new(RebaseRewordButton, MouseGesture.Click, ActionIds.RebaseEditorReword),
        new(RebaseSquashButton, MouseGesture.Click, ActionIds.RebaseEditorSquash),
        new(RebaseFixupButton, MouseGesture.Click, ActionIds.RebaseEditorFixup),
        new(RebaseDropButton, MouseGesture.Click, ActionIds.RebaseEditorDrop),
        new(RebaseMoveUpButton, MouseGesture.Click, ActionIds.RebaseEditorMoveUp),
        new(RebaseMoveDownButton, MouseGesture.Click, ActionIds.RebaseEditorMoveDown),
        new(RebaseStartButton, MouseGesture.Click, ActionIds.RebaseEditorStart),
        new(RebaseCancelButton, MouseGesture.Click, ActionIds.NavigateBack),
        new(DefaultKeymap.ConflictSideView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.ConflictSideView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(DefaultKeymap.ConflictSideView, MouseGesture.DragStart, ActionIds.VisualToggle),
        new(DefaultKeymap.ConflictSideView, MouseGesture.WheelHorizontalBack, ActionIds.ConflictEditorScrollLeft),
        new(DefaultKeymap.ConflictSideView, MouseGesture.WheelHorizontalForward, ActionIds.ConflictEditorScrollRight),
        new(DefaultKeymap.ConflictResultView, MouseGesture.WheelHorizontalBack, ActionIds.ConflictEditorScrollLeft),
        new(DefaultKeymap.ConflictResultView, MouseGesture.WheelHorizontalForward, ActionIds.ConflictEditorScrollRight),
        new(ConflictScrollLeftButton, MouseGesture.Click, ActionIds.ConflictEditorScrollLeft),
        new(ConflictScrollRightButton, MouseGesture.Click, ActionIds.ConflictEditorScrollRight),
        new(DefaultKeymap.ConflictResultView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.ConflictResultView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(ConflictOursButton, MouseGesture.Click, ActionIds.ConflictEditorOurs),
        new(ConflictTheirsButton, MouseGesture.Click, ActionIds.ConflictEditorTheirs),
        new(ConflictBothButton, MouseGesture.Click, ActionIds.ConflictEditorBoth),
        new(ConflictAllOursButton, MouseGesture.Click, ActionIds.ConflictEditorAllOurs),
        new(ConflictAllTheirsButton, MouseGesture.Click, ActionIds.ConflictEditorAllTheirs),
        new(ConflictUndoButton, MouseGesture.Click, ActionIds.ConflictEditorUndo),
        new(ConflictNextButton, MouseGesture.Click, ActionIds.ConflictEditorNext),
        new(ConflictPreviousButton, MouseGesture.Click, ActionIds.ConflictEditorPrevious),
        new(ConflictSaveButton, MouseGesture.Click, ActionIds.ConflictEditorSave),
        new(ConflictCancelButton, MouseGesture.Click, ActionIds.NavigateBack),
        new(ConflictRedoButton, MouseGesture.Click, ActionIds.ConflictEditorRedo),
        new(ConflictUntakeButton, MouseGesture.Click, ActionIds.ConflictEditorUntake),
        new(ConflictEditButton, MouseGesture.Click, ActionIds.ConflictEditorEdit),
        new(ConflictBaseButton, MouseGesture.Click, ActionIds.ConflictEditorBase),
        new(ConflictRecreateButton, MouseGesture.Click, ActionIds.ConflictEditorRecreate),
        new(ConflictEditDoneButton, MouseGesture.Click, ActionIds.ConflictEditorEditDone),
        new(ConflictTakeButton, MouseGesture.Click, ActionIds.ConflictEditorTake),
        new(ConflictPaneButton, MouseGesture.Click, ActionIds.PaneNext),
        new(ConflictSelectButton, MouseGesture.Click, ActionIds.VisualToggle),
        new(DefaultKeymap.SettingsView, MouseGesture.WheelUp, ActionIds.ListUp, WheelLines),
        new(DefaultKeymap.SettingsView, MouseGesture.WheelDown, ActionIds.ListDown, WheelLines),
        new(SettingsEditButton, MouseGesture.Click, ActionIds.SettingsActivate),
        new(SettingsAddButton, MouseGesture.Click, ActionIds.SettingsAdd),
        new(SettingsRemoveButton, MouseGesture.Click, ActionIds.SettingsRemove),
        new(ReflogSelectButton, MouseGesture.Click, ActionIds.ReflogSelectCommit),
        new(ReflogResetButton, MouseGesture.Click, ActionIds.ResetBranch),
        new(ReflogBranchButton, MouseGesture.Click, ActionIds.BranchCreate),
        new(ReflogCheckoutButton, MouseGesture.Click, ActionIds.BranchSwitch),
        new(ReflogPickerRow, MouseGesture.Click, ActionIds.InputAccept),
        new(MainlineParentRow, MouseGesture.Click, ActionIds.PickMainline, UsesTarget: true),
        new(PromptPopupView, MouseGesture.WheelUp, ActionIds.ListUp, PopupWheelLines),
        new(PromptPopupView, MouseGesture.WheelDown, ActionIds.ListDown, PopupWheelLines),
        new(PromptRowButton, MouseGesture.Click, ActionIds.PromptRow, UsesTarget: true),
        new(HelpTabLabel, MouseGesture.Click, ActionIds.HelpTabSelect, UsesTarget: true),
        new(BackdropView, MouseGesture.Click, ActionIds.Cancel),
        new(DefaultKeymap.PaletteView, MouseGesture.Click, ActionIds.CommandExecute),
        new(DefaultKeymap.PaletteView, MouseGesture.WheelUp, ActionIds.PalettePrevious, PopupWheelLines),
        new(DefaultKeymap.PaletteView, MouseGesture.WheelDown, ActionIds.PaletteNext, PopupWheelLines),
        new(DefaultKeymap.FilterListView, MouseGesture.WheelUp, ActionIds.FilterPrevious, PopupWheelLines),
        new(DefaultKeymap.FilterListView, MouseGesture.WheelDown, ActionIds.FilterNext, PopupWheelLines),
        new(DefaultKeymap.ContextMenuView, MouseGesture.Click, ActionIds.CommandExecute),
        new(DefaultKeymap.ContextMenuView, MouseGesture.WheelUp, ActionIds.PalettePrevious, PopupWheelLines),
        new(DefaultKeymap.ContextMenuView, MouseGesture.WheelDown, ActionIds.PaletteNext, PopupWheelLines),
        new(ConfirmYesButton, MouseGesture.Click, ActionIds.ConfirmYes),
        new(ConfirmNoButton, MouseGesture.Click, ActionIds.ConfirmNo),
        new(StageAllButton, MouseGesture.Click, ActionIds.WorkingTreeStageAll),
        new(UnstageAllButton, MouseGesture.Click, ActionIds.WorkingTreeUnstageAll),
        new(ListResolveButton, MouseGesture.Click, ActionIds.ConflictOpen),
        new(ListDiffButton, MouseGesture.Click, ActionIds.WorkingTreeOpenDiff),
        new(DiffPreviousFileButton, MouseGesture.Click, ActionIds.DiffPreviousFile),
        new(DiffNextFileButton, MouseGesture.Click, ActionIds.DiffNextFile),
        new(DiffPreviousHunkButton, MouseGesture.Click, ActionIds.DiffPreviousHunk),
        new(DiffNextHunkButton, MouseGesture.Click, ActionIds.DiffNextHunk),
        new(DiffWrapButton, MouseGesture.Click, ActionIds.DiffToggleWrap),
        new(DiffZoomButton, MouseGesture.Click, ActionIds.PaneZoom),
        new(DiffViewButton, MouseGesture.Click, ActionIds.DiffOpenViewOptions),
        new(DiffResolveButton, MouseGesture.Click, ActionIds.ConflictOpen),
        new(DiffStageButton, MouseGesture.Click, ActionIds.WorkingTreeStage),
        new(DiffUnstageButton, MouseGesture.Click, ActionIds.WorkingTreeUnstage),
        new(DiffDiscardButton, MouseGesture.Click, ActionIds.WorkingTreeDiscard),
        new(DetailDetailsTab, MouseGesture.Click, ActionIds.DetailTabDetails),
        new(DetailChangesTab, MouseGesture.Click, ActionIds.DetailTabChanges),
        new(DetailFilesTab, MouseGesture.Click, ActionIds.DetailTabFiles),
        new(DetailViewButton, MouseGesture.Click, ActionIds.ListOpenViewOptions),
        new(ListViewButton, MouseGesture.Click, ActionIds.ListOpenViewOptions),
        new(PickerPinButton, MouseGesture.Click, ActionIds.PickerPin),
        new(PickerRemoveButton, MouseGesture.Click, ActionIds.PickerRemoveRecent),
        new(PickerCloneButton, MouseGesture.Click, ActionIds.PickerClone),
        new(PickerInitButton, MouseGesture.Click, ActionIds.PickerInit),
        new(PickerAcceptButton, MouseGesture.Click, ActionIds.PickerAccept),
        new(PickerCloseButton, MouseGesture.Click, ActionIds.Cancel),
    ];
}
