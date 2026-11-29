using AppsFlyer.Maui.Samples.Shared;
using Microsoft.Maui.Controls.Shapes;

namespace AppsFlyer.Maui.Samples.Smoke;

/// <summary>QA page: phase line, terminal log, E2E status rows. Auto-runs once per process.</summary>
public class MainPage : ContentPage
{
    const int MaxLogLines = 400;

    static readonly Color TerminalBg = Color.FromArgb("#111111");
    static readonly Color TerminalFg = Color.FromArgb("#7CFC9A");
    static readonly Color TerminalStroke = Color.FromArgb("#2A2A2A");
    static readonly Color TerminalHeaderBg = Color.FromArgb("#1A1A1A");
    static readonly Color PassAccent = Color.FromArgb("#2E7D32");
    static readonly Color FailAccent = Color.FromArgb("#C62828");
    static readonly Color PendingAccent = Color.FromArgb("#BDBDBD");
    static readonly Color RowStroke = Color.FromArgb("#E0E0E0");
    static readonly Color PhaseFg = Color.FromArgb("#78909C");
    static readonly Color PurposeFg = Color.FromArgb("#607D8B");

    static readonly (string Id, string Purpose)[] Rows =
    [
        ("E2E-001", "Cold launch"),
        ("E2E-002", "Background deep link"),
        ("E2E-003", "Foreground deep link"),
        ("E2E-004", "Custom event"),
        ("E2E-005", "Identity"),
        ("E2E-006", "Stop / resume"),
    ];

    static int _started;
    bool _subscribed;

    readonly Label _phase = new()
    {
        Text = "Idle",
        FontSize = 12,
        FontFamily = "monospace",
        TextColor = PhaseFg,
    };

    readonly Label _log = new()
    {
        FontSize = 11,
        FontFamily = "monospace",
        TextColor = TerminalFg,
        LineBreakMode = LineBreakMode.WordWrap,
    };

    readonly ScrollView _logScroll = new();
    readonly List<string> _logLines = [];
    readonly Dictionary<string, (BoxView Accent, Label Status)> _rows = new();

    public MainPage()
    {
        Title = "AppsFlyer QA";
        BackgroundColor = Colors.White;
        // Loaded/Unloaded follow the page's attachment to the window; Appearing/Disappearing also fire on
        // app background and modal push, which would drop UI updates during the E2E deep-link phases.
        Loaded += (_, _) => Subscribe();
        Unloaded += (_, _) => Unsubscribe();
        _logScroll.Content = _log;
        _logScroll.Padding = new Thickness(12);

        var terminalHeader = new Border
        {
            BackgroundColor = TerminalHeaderBg,
            StrokeThickness = 0,
            Padding = new Thickness(12, 6),
            Content = new Label
            {
                Text = "AF_QA",
                FontSize = 11,
                FontFamily = "monospace",
                TextColor = TerminalFg,
            },
        };

        var terminalBody = new Grid
        {
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Star),
            },
        };
        terminalBody.Add(terminalHeader, 0, 0);
        terminalBody.Add(_logScroll, 0, 1);

        var terminal = new Border
        {
            Stroke = TerminalStroke,
            StrokeThickness = 1,
            BackgroundColor = TerminalBg,
            Padding = 0,
            StrokeShape = new RoundRectangle { CornerRadius = 8 },
            Content = terminalBody,
        };

        var header = new Label
        {
            Text = "AppsFlyer QA",
            FontSize = 22,
            FontAttributes = FontAttributes.Bold,
        };

        var statusList = BuildStatusList();

        var root = new Grid
        {
            Padding = 16,
            RowSpacing = 10,
            RowDefinitions =
            {
                new RowDefinition(GridLength.Auto),
                new RowDefinition(GridLength.Auto),
                new RowDefinition(new GridLength(0.58, GridUnitType.Star)),
                new RowDefinition(GridLength.Auto),
            },
        };
        root.Add(header, 0, 0);
        root.Add(_phase, 0, 1);
        root.Add(terminal, 0, 2);
        root.Add(statusList, 0, 3);
        Content = root;
    }

    View BuildStatusList()
    {
        var stack = new VerticalStackLayout { Spacing = 6 };
        foreach (var (id, purpose) in Rows)
        {
            var accent = new BoxView
            {
                WidthRequest = 4,
                Color = PendingAccent,
                VerticalOptions = LayoutOptions.Fill,
            };
            var idLabel = new Label
            {
                Text = id,
                FontAttributes = FontAttributes.Bold,
                FontSize = 13,
            };
            var purposeLabel = new Label
            {
                Text = purpose,
                FontSize = 12,
                TextColor = PurposeFg,
            };
            var status = new Label
            {
                Text = "Pending",
                FontSize = 12,
                TextColor = Colors.Gray,
                HorizontalOptions = LayoutOptions.End,
                VerticalOptions = LayoutOptions.Center,
            };

            var textCol = new VerticalStackLayout
            {
                Spacing = 2,
                VerticalOptions = LayoutOptions.Center,
                Children = { idLabel, purposeLabel },
            };

            var inner = new Grid
            {
                ColumnDefinitions =
                {
                    new ColumnDefinition(GridLength.Auto),
                    new ColumnDefinition(GridLength.Star),
                    new ColumnDefinition(GridLength.Auto),
                },
                ColumnSpacing = 10,
            };
            inner.Add(accent, 0, 0);
            inner.Add(textCol, 1, 0);
            inner.Add(status, 2, 0);

            var row = new Border
            {
                Stroke = RowStroke,
                StrokeThickness = 1,
                BackgroundColor = Colors.Transparent,
                Padding = new Thickness(0, 8, 10, 8),
                Content = inner,
            };

            _rows[id] = (accent, status);
            stack.Children.Add(row);
        }

        return stack;
    }

    protected override void OnAppearing()
    {
        base.OnAppearing();
        Subscribe();
        E2eStatus.Load();

        if (Interlocked.Exchange(ref _started, 1) == 0)
            _ = Task.Run(QaRunner.RunOnceAsync);
    }

    protected override void OnDisappearing()
    {
        base.OnDisappearing();
        // al: only clear after suite finished AND a deep-link phase ran — avoids wiping before iOS phase-2 relaunch
        if (E2eStatus.SuiteDone && (E2eStatus.Get("E2E-002") is not null || E2eStatus.Get("E2E-003") is not null))
            E2eStatus.Clear();
    }

    void Subscribe()
    {
        if (_subscribed)
            return;

        _subscribed = true;
        E2eStatus.PhaseChanged += OnPhaseChanged;
        E2eStatus.Changed += OnStatusChanged;
        AfDemoLogger.LineLogged += OnLineLogged;
        E2eStatus.Load();
    }

    void Unsubscribe()
    {
        if (!_subscribed)
            return;

        _subscribed = false;
        E2eStatus.PhaseChanged -= OnPhaseChanged;
        E2eStatus.Changed -= OnStatusChanged;
        AfDemoLogger.LineLogged -= OnLineLogged;
    }

    void OnPhaseChanged(string phase) =>
        Dispatcher.Dispatch(() => _phase.Text = phase);

    void OnStatusChanged(string id, bool? pass) =>
        Dispatcher.Dispatch(() => ApplyCard(id, pass));

    void OnLineLogged(string line) =>
        Dispatcher.Dispatch(() => AppendLog(line));

    void AppendLog(string line)
    {
        _logLines.Add(line);
        while (_logLines.Count > MaxLogLines)
            _logLines.RemoveAt(0);

        _log.Text = string.Join(Environment.NewLine, _logLines) + Environment.NewLine;
        _ = _logScroll.ScrollToAsync(_log, ScrollToPosition.End, false);
    }

    void ApplyCard(string id, bool? pass)
    {
        if (!_rows.TryGetValue(id, out var r))
            return;

        r.Status.Text = pass switch
        {
            true => "Pass",
            false => "Fail",
            null => "Pending",
        };
        r.Status.TextColor = pass switch
        {
            true => PassAccent,
            false => FailAccent,
            null => Colors.Gray,
        };
        r.Accent.Color = pass switch
        {
            true => PassAccent,
            false => FailAccent,
            null => PendingAccent,
        };
    }
}
