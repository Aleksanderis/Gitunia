using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App.Config;
using Gitunia.Tui.App.ExternalTools;
using Gitunia.Tui.Input;
using Gitunia.Tui.Views.Theme;
using Terminal.Gui.App;
using Terminal.Gui.Drivers;
using Terminal.Gui.Input;
using Terminal.Gui.Views;

namespace Gitunia.Tui.App.Shell;

/// <summary>
/// The Terminal.Gui application and its life: creating and initialising it, running the main loop, stopping it, handing the
/// terminal to an external tool and starting the application again afterwards. The rest of the program never touches the
/// toolkit's application object, which is replaced after every hand-off.
/// </summary>
public sealed class TerminalHost : ITerminalSuspender, IUiDeferral, IUiDelay, ITerminalColorPort, IDisposable
{
    // Terminal.Gui's default of 25 iterations per second gave ~34 ms key latency (docs/internal/history/decisions.md);
    // the active rate keeps keys fast and the idle rate saves CPU (#909). Terminal.Gui 2.6.0 no longer writes cursor
    // home + hide on every iteration (#1218), so idle output no longer depends on the rate and the idle rate is a pure
    // CPU against first-key-latency choice: 25/s (~1% idle CPU, ~+30 ms, docs/internal/performance.md, "Idle CPU").
    // Windows keeps 8/s: first-key latency at 5/s was over budget there and no higher rate was measured (#1379, docs/internal/decisions.md).
    private const ushort ActiveIterationsPerSecond = 100;
    private const ushort IdleRate = 25;
    private const ushort WindowsIdleRate = 8;
    private static readonly ushort IdleIterationsPerSecond = OperatingSystem.IsWindows() ? WindowsIdleRate : IdleRate;
    private const int HeadlessColumns = 120;
    private const int HeadlessRows = 40;
    private static readonly TimeSpan IdleAfter = TimeSpan.FromSeconds(2);

    private readonly string? _driverName;
    private readonly LiveConfig _config;
    private readonly TerminalHandOff _handOff;
    private readonly ApplicationDisposer _disposer = new();
    private readonly IterationRateGovernor _iterationRate = new(ActiveIterationsPerSecond, IdleIterationsPerSecond, IdleAfter);
    private IApplication _application;
    private Action? _suspendedWork;
    private Action? _resumed;
    private bool _isApplicationDisposed;
    private bool _driverEmitsTrueColor;
    private bool _driverForces16Colors;
    private ICaretSource? _caretSource;
    private bool _isCaretShown;

    // DECSCUSR 0: the cursor shape the user's terminal is set to.
    private const string DefaultCursorShape = "\u001b[0 q";

    /// <param name="driverName">The Terminal.Gui driver to force (smoke tests); null picks the platform default.</param>
    /// <param name="config">The theme and the terminal's capabilities the palette is chosen from.</param>
    /// <param name="handOff">Gives the terminal to a tool and takes it back.</param>
    public TerminalHost(string? driverName, LiveConfig config, TerminalHandOff handOff)
    {
        _driverName = driverName;
        _config = config;
        _handOff = handOff;
        Application.MaximumIterationsPerSecond = ActiveIterationsPerSecond;
        _application = CreateApplication();
        Invoker = new SuspendableUiInvoker(_application.Invoke);
        SubscribeInput();
    }

    /// <summary>Raised for every key press; a subscriber that takes the key sets <c>Handled</c>.</summary>
    public event EventHandler<Key>? KeyDown;

    /// <summary>Raised for a bracketed paste; a subscriber that takes it sets <c>Handled</c>.</summary>
    public event EventHandler<PasteEventArgs>? Pasted;

    /// <summary>Raised on the UI thread when the terminal window gained focus.</summary>
    public event Action? FocusGained;

    /// <summary>Raised on the UI thread when the terminal window loses focus (where focus reporting works).</summary>
    public event Action? FocusLost;

    /// <summary>Raised on the UI thread for an escape sequence the toolkit did not use.</summary>
    public event Action<string>? SequenceReceived;

    /// <summary>Raised on the UI thread after a tool gave the terminal back and the application started again.</summary>
    public event Action? Resumed;

    /// <summary>Moves work to the UI thread; pauses while a tool owns the terminal.</summary>
    public SuspendableUiInvoker Invoker { get; }

    /// <inheritdoc />
    public void DeferToNextIteration(Action work) => _application.AddTimeout(
        TimeSpan.Zero,
        () =>
        {
            work();

            return false;
        });

    /// <summary>Runs <paramref name="work"/> once on the UI thread after <paramref name="delay"/>, if the loop is still running then.</summary>
    /// <param name="delay">The wait.</param>
    /// <param name="work">What to run.</param>
    public void RunAfter(TimeSpan delay, Action work) => _application.AddTimeout(
        delay,
        () =>
        {
            work();

            return false;
        });

    /// <inheritdoc />
    public void Write(string sequence) => _application.Driver?.WriteRaw(sequence);

    /// <summary>
    /// Shows the terminal's own cursor as a thin bar where <paramref name="source"/> says, and hides it elsewhere.
    /// </summary>
    /// <param name="source">Where the text caret is.</param>
    public void ShowCaretFrom(ICaretSource source)
    {
        _caretSource = source;
        ScheduleCaret();
    }

    /// <summary>Stops the main loop.</summary>
    public void RequestStop() => _application.RequestStop();

    /// <summary>
    /// Stops the main loop; <see cref="Run"/> then shuts the driver down (the terminal is back in its normal mode, the
    /// input thread is gone), runs <paramref name="work"/> and starts the driver again, which redraws at the current size.
    /// </summary>
    /// <param name="work">Runs with the terminal in its normal mode.</param>
    /// <param name="resumed">Runs on the UI thread once the application is back.</param>
    public void Suspend(Action work, Action resumed)
    {
        _suspendedWork = work;
        _resumed = resumed;
        Invoker.Suspend();
        _application.RequestStop();
    }

    /// <summary>Builds the palette for the theme on screen.</summary>
    public void ConfigurePalette()
    {
        var palette = PaletteSettings.Resolve(
            _config.Capabilities,
            _driverEmitsTrueColor,
            _config.Theme,
            _config.Startup.Themes,
            _config.TerminalColors,
            _config.PaintsTerminalPage,
            _config.Contrast);
        if (_application.Driver is { } driver)
        {
            driver.Force16Colors = _driverForces16Colors || palette.Depth == ColorDepth.Ansi16;
        }

        Palette.Configure(palette);
    }

    /// <summary>
    /// Starts watching for the terminal window gaining focus and, where the terminal can be asked for its colours, for
    /// a change of its colour scheme.
    /// </summary>
    public void StartTerminalReporting()
    {
        if (_application.Driver is not { } driver)
        {
            return;
        }

        TerminalFocusReporting.Start(driver, RaiseFocusGained, RaiseFocusLost);
        if (_config.CanQueryColors)
        {
            driver.GetInputProcessor().AnsiSequenceSwallowed += OnSequenceSwallowed;
            driver.WriteRaw(TerminalColorSequences.EnableSchemeReports);
        }
    }

    /// <summary>Runs the window until the user quits; a hand-off to a tool stops the loop and starts it again.</summary>
    /// <param name="window">The window to show.</param>
    public void Run(Window window)
    {
        try
        {
            _application.Run(window);
            while (_suspendedWork is not null)
            {
                RunSuspended();
                _application.Run(window);
            }
        }
        finally
        {
            Invoker.Close();
            StopTerminalReporting();
            HideCaret();
            _isApplicationDisposed = true;
            _disposer.Dispose(_application);
        }
    }

    /// <summary>Draws one frame inside the first loop iteration, hands the screen text to the callback and stops the loop.</summary>
    /// <param name="captured">Receives the screen text; null for none.</param>
    public void StopAfterFirstFrame(Action<string>? captured) => _application.Invoke(() => CaptureFirstFrameAndStop(captured));

    /// <summary>Disposes the application when <see cref="Run"/> never started or did not get to its end; a no-op after a run.</summary>
    public void Dispose()
    {
        if (_isApplicationDisposed)
        {
            return;
        }

        _isApplicationDisposed = true;
        Invoker.Close();
        StopTerminalReporting();
        _disposer.Dispose(_application);
    }

    private void RunSuspended()
    {
        var work = _suspendedWork;
        var resumed = _resumed;
        _suspendedWork = null;
        _resumed = null;
        StopTerminalReporting();
        HideCaret();
        _disposer.Dispose(_application);
        try
        {
            _handOff.Run(work ?? DoNothing);
        }
        finally
        {
            _application = CreateApplication();
            SubscribeInput();
            StartTerminalReporting();
            Invoker.Resume(_application.Invoke);
            if (_caretSource is not null)
            {
                ScheduleCaret();
            }

            _application.Invoke(RaiseResumed);
            if (resumed is not null)
            {
                _application.Invoke(resumed);
            }
        }
    }

    private void CaptureFirstFrameAndStop(Action<string>? captured)
    {
        EnsureHeadlessScreenSize();
        _application.LayoutAndDraw(true);
        captured?.Invoke(_application.Driver?.ToString() ?? string.Empty);
        _application.RequestStop();
    }

    // The headless ANSI driver learns its size from a background poll and reports 0x0 until that lands, which under
    // load is after the first iteration (an empty frame, #628). A real terminal has its size from Init.
    private void EnsureHeadlessScreenSize()
    {
        if (_application.Driver is { Cols: 0 } or { Rows: 0 })
        {
            _application.Driver.SetScreenSize(HeadlessColumns, HeadlessRows);
        }
    }

    // The same setup for the first start and for every restart after a hand-off to an external tool.
    private IApplication CreateApplication()
    {
        var application = Application.Create();
        application.Init(_driverName);
        _application = application;

        // Read before the palette forces 16 colours, which a later theme may undo.
        _driverEmitsTrueColor = application.Driver is { SupportsTrueColor: true, Force16Colors: false };
        _driverForces16Colors = application.Driver is { Force16Colors: true };
        ConfigurePalette();

        return application;
    }

    // A timer of no length runs in every iteration after the toolkit drew and placed its cursor, so this has the last
    // word on it.
    private void ScheduleCaret() => _application.AddTimeout(
        TimeSpan.Zero,
        () =>
        {
            ShowCaret();
            ScheduleCaret();

            return false;
        });

    private void ShowCaret()
    {
        if (_application.Driver is not { } driver)
        {
            return;
        }

        if (_caretSource?.CaretOnScreen() is { } point)
        {
            var caret = new Cursor { Position = point, Style = CursorStyle.BlinkingBar };
            if (driver.GetCursor() != caret)
            {
                driver.SetCursor(caret);
            }

            _isCaretShown = true;
        }
        else if (_isCaretShown)
        {
            HideCaret();
        }
    }

    private void HideCaret()
    {
        if (!_isCaretShown || _application.Driver is not { } driver)
        {
            return;
        }

        driver.SetCursor(new Cursor());
        driver.WriteRaw(DefaultCursorShape);
        _isCaretShown = false;
    }

    private void RaiseFocusGained() => Invoker.Invoke(() => FocusGained?.Invoke());

    private void RaiseFocusLost() => Invoker.Invoke(() => FocusLost?.Invoke());

    private void RaiseResumed() => Resumed?.Invoke();

    private void OnSequenceSwallowed(object? sender, string sequence) =>
        Invoker.Invoke(() => SequenceReceived?.Invoke(sequence));

    private void StopTerminalReporting()
    {
        if (_application.Driver is not { } driver)
        {
            return;
        }

        TerminalFocusReporting.Stop(driver);
        if (_config.CanQueryColors)
        {
            driver.GetInputProcessor().AnsiSequenceSwallowed -= OnSequenceSwallowed;
            driver.WriteRaw(TerminalColorSequences.DisableSchemeReports);
        }
    }

    private void SubscribeInput()
    {
        _application.Keyboard.KeyDown += (_, key) =>
        {
            _iterationRate.NoteInput();
            KeyDown?.Invoke(this, key);
        };
        _application.Paste += (_, paste) =>
        {
            _iterationRate.NoteInput();
            Pasted?.Invoke(this, paste);
        };
        _application.Mouse.MouseEvent += (_, _) => _iterationRate.NoteInput();
        _application.Iteration += (_, _) => Application.MaximumIterationsPerSecond = _iterationRate.CurrentRate();
    }

    private static void DoNothing()
    {
    }
}
