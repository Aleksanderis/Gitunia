using Gitunia.Core.Config.Models;
using Gitunia.Platform;
using Gitunia.Platform.Terminal;
using Gitunia.Tui.App.Config;
using Gitunia.Tui.App.Shell;
using Gitunia.Tui.Tests.Views.Theme;
using Xunit;

namespace Gitunia.Tui.Tests.App.Shell;

[Trait("Os", "Platform")]
public sealed class TerminalColorFollowerTests
{
    private const string Report = "\u001b[?997;1n";

    private readonly Port _port = new();
    private int _changes;

    [Fact]
    public void GivenASchemeReport_WhenEveryReplyArrives_ThenTheNewColoursApply()
    {
        var (follower, config) = Follower(ThemeChoice.Auto, SamplePalettes.Get("mocha"));

        follower.Receive(Report);
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, SamplePalettes.Get("latte"));

        Assert.Equal([TerminalColorSequences.Query], _port.Written);
        Assert.Equal(SamplePalettes.Get("latte"), config.TerminalColors);
        Assert.Equal(1, _changes);
    }

    [Fact]
    public void GivenTheSameColours_WhenTheyAreAnsweredAgain_ThenNothingIsRepainted()
    {
        var (follower, _) = Follower(ThemeChoice.Auto, SamplePalettes.Get("mocha"));

        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, SamplePalettes.Get("mocha"));

        Assert.Single(_port.Written);
        Assert.Equal(0, _changes);
    }

    [Fact]
    public void GivenSeveralTriggersAtOnce_WhenTheDebounceEnds_ThenTheTerminalIsAskedOnce()
    {
        var (follower, _) = Follower(ThemeChoice.Auto, SamplePalettes.Get("mocha"));

        follower.Receive(Report);
        follower.FocusGained();
        follower.Receive(Report);
        _port.RunDue(TerminalColorFollower.Debounce);

        Assert.Single(_port.Written);
    }

    [Fact]
    public void GivenAQueryStillUnanswered_WhenAnotherTriggerComes_ThenItIsAskedOnlyAfterTheReplies()
    {
        var (follower, config) = Follower(ThemeChoice.Auto, SamplePalettes.Get("mocha"));
        follower.Receive(Report);
        _port.RunDue(TerminalColorFollower.Debounce);

        follower.Receive(Report);
        _port.RunDue(TerminalColorFollower.Debounce);
        var writtenWhileWaiting = _port.Written.Count;
        Reply(follower, SamplePalettes.Get("latte"));
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, SamplePalettes.Get("gruvbox-dark"));

        Assert.Equal(1, writtenWhileWaiting);
        Assert.Equal(2, _port.Written.Count);
        Assert.Equal(SamplePalettes.Get("gruvbox-dark"), config.TerminalColors);
    }

    [Fact]
    public void GivenATriggerDuringAnUnansweredQuery_WhenItTimesOut_ThenTheTerminalIsAskedAgain()
    {
        var (follower, _) = Follower(ThemeChoice.Auto, SamplePalettes.Get("mocha"));
        follower.Receive(Report);
        _port.RunDue(TerminalColorFollower.Debounce);
        follower.Receive(Report);
        _port.RunDue(TerminalColorFollower.Debounce);

        _port.RunDue(TerminalColorFollower.ReplyTimeout);
        _port.RunDue(TerminalColorFollower.Debounce);

        Assert.Equal(2, _port.Written.Count);
    }

    [Fact]
    public void GivenAQueryLostWithTheApplication_WhenItStartsAgain_ThenTheTerminalIsAskedAgain()
    {
        var (follower, _) = Follower(ThemeChoice.Auto, SamplePalettes.Get("mocha"));
        follower.Receive(Report);
        _port.RunDue(TerminalColorFollower.Debounce);

        follower.Restart();
        _port.RunDue(TerminalColorFollower.Debounce);

        Assert.Equal(2, _port.Written.Count);
    }

    [Fact]
    public void GivenAnIncompleteSet_WhenTheTimeoutPasses_ThenItIsDropped()
    {
        var (follower, config) = Follower(ThemeChoice.Auto, SamplePalettes.Get("mocha"));
        var replies = RepliesOf(SamplePalettes.Get("latte"));
        follower.Receive(Report);
        _port.RunDue(TerminalColorFollower.Debounce);
        foreach (var reply in replies.Skip(1))
        {
            follower.Receive(reply);
        }

        _port.RunDue(TerminalColorFollower.ReplyTimeout);
        follower.Receive(replies[0]);

        Assert.Equal(SamplePalettes.Get("mocha"), config.TerminalColors);
        Assert.Equal(0, _changes);
    }

    [Fact]
    public void GivenANamedTheme_WhenTheTerminalReportsAChange_ThenItIsNotAsked()
    {
        var (follower, _) = Follower(new ThemeChoice("nord"), SamplePalettes.Get("mocha"));

        follower.Receive(Report);
        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);

        Assert.Empty(_port.Written);
    }

    [Fact]
    public void GivenATerminalThatNeverAnswered_WhenItGainsFocus_ThenItIsNotAsked()
    {
        var (follower, _) = Follower(ThemeChoice.Auto, null);

        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);

        Assert.Empty(_port.Written);
    }

    [Fact]
    public void GivenATerminalThatCannotBeAsked_WhenRequested_ThenNothingIsWritten()
    {
        var (follower, _) = Follower(ThemeChoice.Auto, null, canQuery: false);

        follower.Request();
        _port.RunDue(TerminalColorFollower.Debounce);

        Assert.Empty(_port.Written);
    }

    [Fact]
    public void GivenAMultiplexer_WhenOnlyThePaletteIsNew_ThenThePreviousColoursStay()
    {
        var previous = SamplePalettes.Get("mocha");
        var (follower, config) = Follower(ThemeChoice.Auto, previous, cachesColors: true);
        var stale = SamplePalettes.Get("latte") with
        {
            Foreground = previous.Foreground,
            Background = previous.Background,
        };

        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, stale);

        Assert.Equal(previous, config.TerminalColors);
        Assert.True(config.PaintsTerminalPage);
        Assert.Equal(1, _changes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GivenAKeptPage_WhenAFreshAnswerArrives_ThenThePageIsTheTerminalsAgain(bool switchesBack)
    {
        var previous = SamplePalettes.Get("mocha");
        var (follower, config) = Follower(ThemeChoice.Auto, previous, cachesColors: true);
        var next = switchesBack ? previous : SamplePalettes.Get("latte");
        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, previous with { Ansi = SamplePalettes.Get("latte").Ansi });

        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, next);

        Assert.False(config.PaintsTerminalPage);
        Assert.Equal(next, config.TerminalColors);
        Assert.Equal(2, _changes);
    }

    [Theory]
    [InlineData(true)]
    [InlineData(false)]
    public void GivenAMultiplexer_WhenOnlyForegroundOrBackgroundIsNew_ThenItApplies(bool newForeground)
    {
        var previous = SamplePalettes.Get("mocha");
        var (follower, config) = Follower(ThemeChoice.Auto, previous, cachesColors: true);
        var changed = previous with { Background = 0x000000, Ansi = SamplePalettes.Get("latte").Ansi };
        if (newForeground)
        {
            changed = previous with { Foreground = 0xffffff, Ansi = SamplePalettes.Get("latte").Ansi };
        }

        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, changed);

        Assert.Equal(changed, config.TerminalColors);
    }

    [Fact]
    public void GivenAMultiplexer_WhenTheBackgroundIsNewToo_ThenTheNewColoursApply()
    {
        var (follower, config) = Follower(ThemeChoice.Auto, SamplePalettes.Get("mocha"), cachesColors: true);

        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, SamplePalettes.Get("latte"));

        Assert.Equal(SamplePalettes.Get("latte"), config.TerminalColors);
        Assert.Equal(1, _changes);
    }

    [Fact]
    public void GivenNoMultiplexer_WhenOnlyThePaletteIsNew_ThenItApplies()
    {
        var previous = SamplePalettes.Get("mocha");
        var (follower, config) = Follower(ThemeChoice.Auto, previous);
        var changed = previous with { Ansi = SamplePalettes.Get("latte").Ansi };

        follower.FocusGained();
        _port.RunDue(TerminalColorFollower.Debounce);
        Reply(follower, changed);

        Assert.Equal(changed, config.TerminalColors);
    }

    private static List<string> RepliesOf(TerminalColors colors)
    {
        List<string> replies =
        [
            $"\u001b]10;{Rgb(colors.Foreground)}\u001b\\",
            $"\u001b]11;{Rgb(colors.Background)}\u001b\\",
        ];
        replies.AddRange(colors.Ansi.Select((color, index) => $"\u001b]4;{index};{Rgb(color)}\a"));

        return replies;
    }

    private static string Rgb(int color) => $"rgb:{color >> 16 & 0xff:x2}/{color >> 8 & 0xff:x2}/{color & 0xff:x2}";

    private static void Reply(TerminalColorFollower follower, TerminalColors colors)
    {
        foreach (var reply in RepliesOf(colors))
        {
            follower.Receive(reply);
        }
    }

    private Fixture Follower(
        ThemeChoice theme,
        TerminalColors? colors,
        bool canQuery = true,
        bool cachesColors = false)
    {
        var startup = new ConfigStartup(Path.Combine("no", "config"), "home", default).Load();
        var capabilities = new ConsoleCapabilities(true, ColorDepth.TrueColor, true, CachesColors: cachesColors);
        var config = new LiveConfig(startup, capabilities, "home") { CanQueryColors = canQuery };
        config.ChangeTheme(theme);
        config.ChangeTerminalColors(colors);
        var follower = new TerminalColorFollower(config, _port);
        follower.Changed += () => _changes++;

        return new Fixture(follower, config);
    }

    private sealed record Fixture(TerminalColorFollower Follower, LiveConfig Config);

    private sealed class Port : ITerminalColorPort
    {
        private readonly List<Timer> _timers = [];

        public List<string> Written { get; } = [];

        public void Write(string sequence) => Written.Add(sequence);

        public void RunAfter(TimeSpan delay, Action work) => _timers.Add(new Timer(delay, work));

        public void RunDue(TimeSpan delay)
        {
            var due = _timers.Where(timer => timer.Delay == delay).ToList();
            _timers.RemoveAll(timer => timer.Delay == delay);
            foreach (var timer in due)
            {
                timer.Work();
            }
        }

        private sealed record Timer(TimeSpan Delay, Action Work);
    }
}
