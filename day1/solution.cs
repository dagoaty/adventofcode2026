#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 1
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh 1` from the repository root builds day1/publish/day1.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.

#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 1";

// How many values are multiplied together: the most common for part 1, the least for part 2.
const int SelectionSize = 3;

var debug = args.Contains("--debug");
var filename = args.FirstOrDefault(arg => arg != "--debug") ?? "input";

#if WINDOWS
ResultWindow.Run(Title, filename, path => Solve(path, debug), MeasureVisualisation, DrawVisualisation);
#else
if (debug)
{
    Console.WriteLine(Title);
}
var result = Solve(filename, debug);
PrintVisualisation(result.Visualisation);
Console.WriteLine(FormatAnswer(1, result.Part1, debug));
Console.WriteLine(FormatAnswer(2, result.Part2, debug));
#endif

/// <summary>Solves both parts for one input file.</summary>
/// <param name="filename">Path to the input file.</param>
/// <param name="debug">Whether to print diagnostics (console only; the window has no console).</param>
/// <returns>Both answers, and the frequencies to chart.</returns>
static Result Solve(string filename, bool debug)
{
    var numbers = ParseInput(filename);
    if (debug)
    {
        Console.WriteLine($"Loaded {numbers.Length} numbers");
    }
    var frequencies = CountFrequencies(numbers);
    return new Result(SolvePart1(frequencies), SolvePart2(frequencies), new VisualisationData(frequencies));
}

/// <summary>Reads the puzzle input: one integer per line.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The numbers, in input order.</returns>
static int[] ParseInput(string filename) =>
    File.ReadAllText(filename).TrimEnd('\n').Split('\n').Select(int.Parse).ToArray();

/// <summary>Counts how often each distinct number appears.</summary>
/// <param name="numbers">The puzzle's numbers.</param>
/// <returns>
/// One entry per distinct number, most common first. Equal counts are ordered by value,
/// smallest first, so the order is deterministic.
/// </returns>
static ValueCount[] CountFrequencies(int[] numbers) =>
    numbers
        .CountBy(number => number)
        .Select(pair => new ValueCount(pair.Key, pair.Value))
        .OrderByDescending(entry => entry.Count)
        .ThenBy(entry => entry.Value)
        .ToArray();

/// <summary>Multiplies together the most common numbers.</summary>
/// <param name="frequencies">The counts, most common first.</param>
/// <returns>The product of the <c>SelectionSize</c> most common numbers.</returns>
static Answer SolvePart1(ValueCount[] frequencies) =>
    MultiplyValues(frequencies.Take(SelectionSize));

/// <summary>Multiplies together the least common numbers.</summary>
/// <param name="frequencies">The counts, most common first.</param>
/// <returns>The product of the <c>SelectionSize</c> least common numbers.</returns>
static Answer SolvePart2(ValueCount[] frequencies) =>
    MultiplyValues(frequencies.TakeLast(SelectionSize));

/// <summary>Multiplies together the numbers in some frequency entries.</summary>
/// <param name="entries">The entries whose values are multiplied; their counts are ignored.</param>
/// <returns>The product of the entries' values, with the multiplication as its detail.</returns>
static Answer MultiplyValues(IEnumerable<ValueCount> entries)
{
    var values = entries.Select(entry => (long)entry.Value).ToArray();
    var product = values.Aggregate(1L, (product, value) => product * value);
    return new Answer(product.ToString(), string.Join(" × ", values));
}

#if !WINDOWS
/// <summary>Formats an answer line, with its detail in debug mode.</summary>
/// <param name="part">The part number, 1 or 2.</param>
/// <param name="answer">The answer to show.</param>
/// <param name="debug">Whether to include the answer's detail.</param>
/// <returns>A line such as <c>Part 1: 42</c>.</returns>
static string FormatAnswer(int part, Answer answer, bool debug) =>
    debug && answer.Detail.Length > 0
        ? $"Part {part}: {answer.Value} ({answer.Detail})"
        : $"Part {part}: {answer.Value}";

/// <summary>
/// Prints a horizontal bar chart of the frequencies, one bar per distinct number, with each
/// bar one block long per occurrence.
/// </summary>
/// <param name="data">The counts, in the order they should be drawn.</param>
static void PrintVisualisation(VisualisationData data)
{
    // Right-align the values so the bars start in the same column whatever their digit count.
    var valueWidth = data.Frequencies.Max(entry => entry.Value.ToString().Length);
    foreach (var (value, count) in data.Frequencies)
    {
        Console.WriteLine($"{value.ToString().PadLeft(valueWidth)} │{new string('█', count)} {count}");
    }
    Console.WriteLine();
}
#endif

#if WINDOWS
// Layout of the window's chart, in 96-DPI pixels.
const int ChartMargin = 20;
const int ChartHeaderHeight = 76;
const int ChartRowHeight = 22;
const int ChartBarHeight = 14;
const int ChartCountWidth = 36;

/// <summary>The chart's height: a header, then one row per distinct number.</summary>
/// <param name="data">The frequencies to chart.</param>
/// <param name="width">The width available, in 96-DPI pixels (the height doesn't depend on it).</param>
/// <returns>The height to draw in, in 96-DPI pixels.</returns>
static int MeasureVisualisation(VisualisationData data, int width) =>
    ChartHeaderHeight + data.Frequencies.Length * ChartRowHeight + ChartMargin;

/// <summary>Which part's answer, if any, a frequency entry is used in.</summary>
/// <param name="index">The entry's position, most common first.</param>
/// <param name="entryCount">How many entries there are.</param>
/// <returns>1 or 2 for the part that uses it, otherwise 0.</returns>
static int UsedInPart(int index, int entryCount) =>
    index < SelectionSize ? 1 : index >= entryCount - SelectionSize ? 2 : 0;

/// <summary>
/// Draws a horizontal bar chart of the frequencies, most common first, with the numbers used
/// in each part's answer in that part's colour.
/// </summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">The frequencies to chart.</param>
/// <param name="bounds">The area to draw in.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds)
{
    var frequencies = data.Frequencies;
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    Brush[] barBrushes = [new SolidBrush(Theme.Neutral), new SolidBrush(Theme.Part1), new SolidBrush(Theme.Part2)];

    // Header: title and description on the left, a legend for the highlights on the right.
    graphics.DrawString("Frequencies", Theme.Heading, textBrush, ChartMargin, ChartMargin);
    graphics.DrawString(
        $"{frequencies.Length} distinct numbers, most common first", Theme.Small, mutedBrush, ChartMargin, ChartMargin + 24);
    var legendRight = bounds.Width - ChartMargin;
    foreach (var (part, label) in new[] { (2, "Part 2: least common"), (1, "Part 1: most common") })
    {
        var labelWidth = graphics.MeasureString(label, Theme.Small).Width;
        graphics.DrawString(label, Theme.Small, mutedBrush, legendRight - labelWidth, ChartMargin + 2);
        graphics.FillRoundedRectangle(barBrushes[part], new RectangleF(legendRight - labelWidth - 14, ChartMargin + 6, 10, 10), new SizeF(4, 4));
        legendRight -= (int)labelWidth + 32;
    }

    // Rows: the number right-aligned, its bar scaled to the most common count, then the count.
    var maxDigits = frequencies.Max(entry => entry.Value.ToString().Length);
    var valueWidth = graphics.MeasureString(new string('0', maxDigits), Theme.Body).Width + 8;
    var barLeft = ChartMargin + valueWidth;
    var barMaxWidth = Math.Max(0, bounds.Width - barLeft - ChartMargin - ChartCountWidth);
    var maxCount = frequencies[0].Count;
    using var rightAligned = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
    using var leftAligned = new StringFormat { LineAlignment = StringAlignment.Center };

    for (var index = 0; index < frequencies.Length; index++)
    {
        var top = ChartHeaderHeight + index * ChartRowHeight;
        if (!graphics.IsVisible(new RectangleF(0, top, bounds.Width, ChartRowHeight)))
        {
            continue; // Off screen: skip it, so scrolling stays smooth with hundreds of rows.
        }
        var (value, count) = frequencies[index];
        var part = UsedInPart(index, frequencies.Length);
        var barWidth = barMaxWidth * count / maxCount;
        graphics.DrawString(
            value.ToString(), Theme.Body, part == 0 ? mutedBrush : textBrush,
            new RectangleF(ChartMargin, top, valueWidth - 8, ChartRowHeight), rightAligned);
        graphics.FillRoundedRectangle(
            barBrushes[part],
            new RectangleF(barLeft, top + (ChartRowHeight - ChartBarHeight) / 2f, barWidth, ChartBarHeight),
            new SizeF(6, 6));
        graphics.DrawString(
            count.ToString(), Theme.Small, mutedBrush,
            new RectangleF(barLeft + barWidth + 6, top, ChartCountWidth, ChartRowHeight), leftAligned);
    }

    foreach (var brush in barBrushes)
    {
        brush.Dispose();
    }
}
#endif

/// <summary>A distinct number from the input and how many times it appears.</summary>
/// <param name="Value">The number.</param>
/// <param name="Count">How many times it appears in the input.</param>
readonly record struct ValueCount(int Value, int Count);

/// <summary>Both answers for one input, and the data the visualisation shows.</summary>
/// <param name="Part1">The answer to part 1.</param>
/// <param name="Part2">The answer to part 2.</param>
/// <param name="Visualisation">The data for the day's visualisation.</param>
record Result(Answer Part1, Answer Part2, VisualisationData Visualisation);

/// <summary>One part's answer.</summary>
/// <param name="Value">The answer, as it is submitted.</param>
/// <param name="Detail">A short note on how it was reached, shown with the answer (optional).</param>
record Answer(string Value, string Detail = "");

/// <summary>The data the day's visualisation shows.</summary>
/// <param name="Frequencies">Each distinct number's count, most common first.</param>
record VisualisationData(ValueCount[] Frequencies);

// ---------------------------------------------------------------------------------------------
// The window. The same every day: copied from the template, not changed per day.
// ---------------------------------------------------------------------------------------------
#if WINDOWS
/// <summary>
/// Colours and fonts for the window and the day's drawing. Fonts are sized in pixels because
/// custom drawing happens in 96-DPI pixels that <see cref="Prepare"/> scales to the screen.
/// </summary>
static class Theme
{
    public static readonly Color Background = Color.FromArgb(0xF3, 0xF4, 0xF6);
    public static readonly Color Surface = Color.White;
    public static readonly Color Border = Color.FromArgb(0xE2, 0xE5, 0xEA);
    public static readonly Color Text = Color.FromArgb(0x1F, 0x23, 0x28);
    public static readonly Color MutedText = Color.FromArgb(0x6B, 0x72, 0x80);
    /// <summary>Highlights whatever part 1's answer comes from.</summary>
    public static readonly Color Part1 = Color.FromArgb(0x25, 0x63, 0xEB);
    /// <summary>Highlights whatever part 2's answer comes from.</summary>
    public static readonly Color Part2 = Color.FromArgb(0xD9, 0x77, 0x06);
    /// <summary>For data that isn't highlighted.</summary>
    public static readonly Color Neutral = Color.FromArgb(0xC7, 0xCD, 0xD6);

    public static readonly Font Small = new("Segoe UI", 12, GraphicsUnit.Pixel);
    public static readonly Font Body = new("Segoe UI", 13, GraphicsUnit.Pixel);
    public static readonly Font Heading = new("Segoe UI Semibold", 16, GraphicsUnit.Pixel);
    public static readonly Font Answer = new("Segoe UI Semibold", 32, GraphicsUnit.Pixel);

    /// <summary>Sets up smooth drawing in 96-DPI pixels, scaled to the control's screen.</summary>
    /// <param name="graphics">The graphics to set up.</param>
    /// <param name="control">The control being painted, for its DPI.</param>
    public static void Prepare(Graphics graphics, Control control)
    {
        graphics.SmoothingMode = SmoothingMode.AntiAlias;
        graphics.TextRenderingHint = TextRenderingHint.ClearTypeGridFit;
        var scale = control.DeviceDpi / 96f;
        graphics.ScaleTransform(scale, scale);
    }
}

/// <summary>The window: a header with the input file, the two answers, and the visualisation.</summary>
sealed class ResultWindow : Form
{
    readonly Func<string, Result> _solve;
    readonly string _initialFilename;
    readonly Label _fileLabel;
    readonly AnswerCard _part1Card;
    readonly AnswerCard _part2Card;
    readonly VisualisationCanvas _canvas;
    string? _path;

    /// <summary>Shows the window and returns once it's closed.</summary>
    /// <param name="title">The day's title.</param>
    /// <param name="filename">The input file to open first: relative to the working directory or the exe.</param>
    /// <param name="solve">Solves an input file.</param>
    /// <param name="measure">Measures the day's visualisation.</param>
    /// <param name="draw">Draws the day's visualisation.</param>
    public static void Run(
        string title,
        string filename,
        Func<string, Result> solve,
        Func<VisualisationData, int, int> measure,
        Action<Graphics, VisualisationData, Rectangle> draw)
    {
        // Windows Forms needs a single-threaded apartment (for the clipboard and file dialogs),
        // and the Main that top-level statements generate can't be marked [STAThread].
        var thread = new Thread(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ResultWindow(title, filename, solve, measure, draw));
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    ResultWindow(
        string title,
        string filename,
        Func<string, Result> solve,
        Func<VisualisationData, int, int> measure,
        Action<Graphics, VisualisationData, Rectangle> draw)
    {
        _solve = solve;
        _initialFilename = filename;
        SuspendLayout();

        Text = $"Advent of Code 2026 · {title}";
        Font = new Font("Segoe UI", 9f);
        BackColor = Theme.Background;
        StartPosition = FormStartPosition.CenterScreen;
        MinimumSize = new Size(560, 480);
        Padding = new Padding(20, 16, 20, 20);

        // Header: the title and input file on the left, the Open button on the right.
        var titleLabel = new Label
        {
            Text = title,
            Dock = DockStyle.Top,
            Height = 38,
            Font = new Font("Segoe UI Semibold", 18f),
            ForeColor = Theme.Text,
        };
        _fileLabel = new Label
        {
            Dock = DockStyle.Top,
            Height = 22,
            ForeColor = Theme.MutedText,
            AutoEllipsis = true,
        };
        var openButton = new Button { Text = "Open…", Dock = DockStyle.Fill };
        openButton.Click += (_, _) => PromptForInput();
        var buttonHost = new Panel { Dock = DockStyle.Right, Width = 100, Padding = new Padding(0, 12, 0, 16) };
        buttonHost.Controls.Add(openButton);
        var header = new Panel { Dock = DockStyle.Top, Height = 64 };
        header.Controls.Add(_fileLabel);
        header.Controls.Add(titleLabel);
        header.Controls.Add(buttonHost);

        // The answers, side by side.
        _part1Card = new AnswerCard("Part 1", Theme.Part1) { Dock = DockStyle.Fill, Margin = new Padding(0, 0, 8, 0) };
        _part2Card = new AnswerCard("Part 2", Theme.Part2) { Dock = DockStyle.Fill, Margin = new Padding(8, 0, 0, 0) };
        var cards = new TableLayoutPanel
        {
            Dock = DockStyle.Top,
            Height = 144,
            ColumnCount = 2,
            RowCount = 1,
            Padding = new Padding(0, 8, 0, 16),
        };
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        cards.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 50));
        cards.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        cards.Controls.Add(_part1Card, 0, 0);
        cards.Controls.Add(_part2Card, 1, 0);

        // The visualisation fills the rest, inside a one-pixel border.
        _canvas = new VisualisationCanvas(measure, draw) { Dock = DockStyle.Fill };
        var canvasHost = new Panel { Dock = DockStyle.Fill, BackColor = Theme.Border, Padding = new Padding(1) };
        canvasHost.Controls.Add(_canvas);

        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(920, 760);
        // Docking works from the last control added: header at the top, cards below, then the rest.
        Controls.Add(canvasHost);
        Controls.Add(cards);
        Controls.Add(header);
        ResumeLayout(false);
        PerformLayout();
    }

    protected override void OnShown(EventArgs e)
    {
        base.OnShown(e);
        // A double-clicked exe starts in its own folder, but look beside the exe regardless.
        var path = File.Exists(_initialFilename)
            ? _initialFilename
            : Path.Combine(AppContext.BaseDirectory, _initialFilename);
        if (File.Exists(path))
        {
            LoadInput(path);
        }
        else
        {
            _fileLabel.Text = $"No '{_initialFilename}' file beside the program: choose an input with Open…";
            PromptForInput();
        }
    }

    /// <summary>Asks for an input file and solves it.</summary>
    void PromptForInput()
    {
        using var dialog = new OpenFileDialog
        {
            Title = "Open puzzle input",
            InitialDirectory = Path.GetDirectoryName(Path.GetFullPath(_path ?? Path.Combine(AppContext.BaseDirectory, "input"))),
        };
        if (dialog.ShowDialog(this) == DialogResult.OK)
        {
            LoadInput(dialog.FileName);
        }
    }

    /// <summary>Solves an input file and shows its result, or shows why it failed.</summary>
    /// <param name="path">The input file.</param>
    void LoadInput(string path)
    {
        Result result;
        Cursor = Cursors.WaitCursor;
        try
        {
            result = _solve(path);
        }
        catch (Exception exception)
        {
            MessageBox.Show(this, $"Couldn't solve {path}:\n\n{exception.Message}", Text, MessageBoxButtons.OK, MessageBoxIcon.Error);
            return;
        }
        finally
        {
            Cursor = Cursors.Default;
        }
        _path = path;
        _fileLabel.Text = Path.GetFullPath(path);
        _part1Card.SetAnswer(result.Part1);
        _part2Card.SetAnswer(result.Part2);
        _canvas.SetData(result.Visualisation);
    }
}

/// <summary>A card showing one part's answer. Clicking it copies the answer.</summary>
sealed class AnswerCard : Control
{
    const float CornerRadius = 10;
    readonly string _label;
    readonly Color _accent;
    Answer? _answer;
    bool _copied;

    /// <param name="label">The card's heading, such as "Part 1".</param>
    /// <param name="accent">The part's highlight colour.</param>
    public AnswerCard(string label, Color accent)
    {
        _label = label;
        _accent = accent;
        DoubleBuffered = true;
        ResizeRedraw = true;
        Cursor = Cursors.Hand;
    }

    /// <summary>Shows an answer.</summary>
    /// <param name="answer">The answer to show.</param>
    public void SetAnswer(Answer answer)
    {
        _answer = answer;
        _copied = false;
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (_answer is { Value.Length: > 0 } answer)
        {
            Clipboard.SetText(answer.Value);
            _copied = true;
            Invalidate();
        }
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        var graphics = e.Graphics;
        graphics.Clear(Theme.Background);
        Theme.Prepare(graphics, this);
        var scale = DeviceDpi / 96f;
        var card = new RectangleF(0.5f, 0.5f, Width / scale - 1, Height / scale - 1);

        using var surface = new SolidBrush(Theme.Surface);
        using var border = new Pen(Theme.Border);
        using var accent = new SolidBrush(_accent);
        using var text = new SolidBrush(Theme.Text);
        using var muted = new SolidBrush(Theme.MutedText);
        graphics.FillRoundedRectangle(surface, card, new SizeF(CornerRadius * 2, CornerRadius * 2));
        graphics.DrawRoundedRectangle(border, card, new SizeF(CornerRadius * 2, CornerRadius * 2));

        // Heading with a dot in the part's colour, matching the visualisation's highlights.
        graphics.FillEllipse(accent, 20, 21, 10, 10);
        graphics.DrawString(_label, Theme.Heading, text, 36, 14);

        if (_answer is null)
        {
            graphics.DrawString("—", Theme.Answer, muted, 18, 38);
            return;
        }
        graphics.DrawString(_answer.Value, Theme.Answer, text, 16, 38);
        var footer = _copied ? "Copied to the clipboard" : _answer.Detail.Length > 0 ? _answer.Detail : "Click to copy";
        var footerArea = new RectangleF(20, 84, card.Width - 40, 20);
        using var trimmed = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        graphics.DrawString(footer, Theme.Body, _copied ? accent : muted, footerArea, trimmed);
    }
}

/// <summary>A scrolling area that the day's drawing code paints.</summary>
sealed class VisualisationCanvas : ScrollableControl
{
    readonly Func<VisualisationData, int, int> _measure;
    readonly Action<Graphics, VisualisationData, Rectangle> _draw;
    VisualisationData? _data;

    /// <param name="measure">Measures the day's visualisation.</param>
    /// <param name="draw">Draws the day's visualisation.</param>
    public VisualisationCanvas(Func<VisualisationData, int, int> measure, Action<Graphics, VisualisationData, Rectangle> draw)
    {
        _measure = measure;
        _draw = draw;
        AutoScroll = true;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Surface;
    }

    float DpiScale => DeviceDpi / 96f;

    /// <summary>The drawing width in 96-DPI pixels.</summary>
    int LogicalWidth => (int)(ClientSize.Width / DpiScale);

    /// <summary>Shows new data.</summary>
    /// <param name="data">What to visualise.</param>
    public void SetData(VisualisationData data)
    {
        _data = data;
        AutoScrollPosition = Point.Empty;
        UpdateScrollHeight();
        Invalidate();
    }

    void UpdateScrollHeight() =>
        AutoScrollMinSize = _data is null
            ? Size.Empty
            : new Size(0, (int)Math.Ceiling(_measure(_data, LogicalWidth) * DpiScale));

    protected override void OnResize(EventArgs e)
    {
        base.OnResize(e);
        UpdateScrollHeight();
    }

    protected override void OnPaint(PaintEventArgs e)
    {
        base.OnPaint(e);
        if (_data is null)
        {
            return;
        }
        var graphics = e.Graphics;
        graphics.TranslateTransform(AutoScrollPosition.X, AutoScrollPosition.Y);
        Theme.Prepare(graphics, this);
        _draw(graphics, _data, new Rectangle(0, 0, LogicalWidth, _measure(_data, LogicalWidth)));
    }
}
#endif
