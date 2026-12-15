#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 5
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh 5` from the repository root builds day5/publish/day5.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.

using System.Text.RegularExpressions;
#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 5";

// Part 1: the most buttons pressed in one go.
const int MaxPresses = 3;
// Part 2: presses are unlimited, but the register holds at most 4 digits.
const long RegisterLimit = 9999;

var debug = args.Contains("--debug");
var filename = args.FirstOrDefault(arg => arg != "--debug") ?? "input";

#if WINDOWS
ResultWindow.Run(
    Title, filename, path => Solve(path, debug), AnimationSteps, AnswersAt, MeasureVisualisation, DrawVisualisation);
#else
if (debug)
{
    Console.WriteLine(Title);
}
var result = Solve(filename, debug);
PrintVisualisation(result.Visualisation, debug);
Console.WriteLine(FormatAnswer(1, result.Part1, debug));
Console.WriteLine(FormatAnswer(2, result.Part2, debug));
#endif

/// <summary>Solves both parts for one input file.</summary>
/// <param name="filename">Path to the input file.</param>
/// <param name="debug">Whether to print diagnostics (console only; the window has no console).</param>
/// <returns>Both answers, with the buttons and every number they reach.</returns>
static Result Solve(string filename, bool debug)
{
    var buttons = ParseInput(filename);
    if (debug)
    {
        Console.WriteLine($"Loaded {buttons.Length} buttons: {string.Join(" ", buttons.Select(button => button.Label))}");
    }
    var reached = ExploreNumbers(buttons, MaxPresses);
    var capped = ExploreNumbers(buttons, maxPresses: int.MaxValue, limit: RegisterLimit);
    var sequences = AllSequences(buttons, MaxPresses);
    return new Result(
        SolvePart1(reached), SolvePart2(capped),
        new VisualisationData(buttons, reached, sequences, FirstReaching(sequences), capped));
}

/// <summary>Reads the puzzle input: buttons, each in square brackets.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The buttons, in input order.</returns>
static CalculatorKey[] ParseInput(string filename) =>
    Regex.Matches(File.ReadAllText(filename), @"\[([^\]]+)\]").Select(match => ParseButton(match.Groups[1].Value)).ToArray();

/// <summary>Works out what a button does to the register.</summary>
/// <param name="label">The button's label, without its brackets: <c>9</c>, <c>*9</c>, <c>/2</c>, <c>1->9</c>, <c>oct</c> or <c>bksp</c>.</param>
/// <returns>The button.</returns>
static CalculatorKey ParseButton(string label) => label switch
{
    // Appending a digit: multiplying by 10 first also turns a register of 0 into just the digit.
    [var digit] when char.IsAsciiDigit(digit) => new(label, value => value * 10 + (digit - '0')),
    ['*', .. var factor] => new(label, value => value * long.Parse(factor)),
    // Integer division rounds down, as the example's 9 / 2 = 4 needs.
    ['/', .. var divisor] => new(label, value => value / long.Parse(divisor)),
    "oct" => new(label, value => long.Parse(Convert.ToString(value, 8))),
    // Dropping the last digit; a single digit becomes 0.
    "bksp" => new(label, value => value / 10),
    _ when label.Split("->") is [var from, var to] =>
        new(label, value => long.Parse(value.ToString().Replace(from, to))),
    _ => throw new FormatException($"Unknown button [{label}]"),
};

/// <summary>
/// Finds every number reachable, breadth first: each round presses every button on the numbers
/// the last round reached for the first time. A number reached again needn't be pressed on
/// again, as it leads to the same numbers either way. A press that would take the register
/// over the limit is ignored, so it reaches nothing. It stops after the most presses, or when
/// a round reaches nothing new.
/// </summary>
/// <param name="buttons">The buttons.</param>
/// <param name="maxPresses">The most presses.</param>
/// <param name="limit">The largest number the register can hold.</param>
/// <returns>
/// Each number reached, in the order first reached, with a shortest press sequence for it:
/// 0 first, with none.
/// </returns>
static Reached[] ExploreNumbers(CalculatorKey[] buttons, int maxPresses, long limit = long.MaxValue)
{
    var reached = new List<Reached> { new(0, []) };
    var seen = new HashSet<long> { 0 };
    var frontier = new List<Reached>(reached);
    for (var press = 0; press < maxPresses && frontier.Count > 0; press++)
    {
        var next = new List<Reached>();
        foreach (var (value, sequence) in frontier)
        {
            for (var index = 0; index < buttons.Length; index++)
            {
                var result = buttons[index].Press(value);
                if (result <= limit && seen.Add(result))
                {
                    next.Add(new Reached(result, [.. sequence, index]));
                }
            }
        }
        reached.AddRange(next);
        frontier = next;
    }
    return reached.ToArray();
}

/// <summary>
/// Every press sequence of up to some presses, shortest first, then in button order, with the
/// register after each press. The window replays them one per step; the solver needn't.
/// </summary>
/// <param name="buttons">The buttons.</param>
/// <param name="maxPresses">The most presses.</param>
/// <returns>The sequences.</returns>
static SequenceRun[] AllSequences(CalculatorKey[] buttons, int maxPresses)
{
    var runs = new List<SequenceRun> { new([], [0]) };
    var previous = runs.ToList();
    for (var press = 0; press < maxPresses; press++)
    {
        previous = previous
            .SelectMany(run => Enumerable.Range(0, buttons.Length).Select(index =>
                new SequenceRun([.. run.Sequence, index], [.. run.Values, buttons[index].Press(run.Values[^1])])))
            .ToList();
        runs.AddRange(previous);
    }
    return runs.ToArray();
}

/// <summary>The first sequence to reach each number.</summary>
/// <param name="runs">The sequences, in replay order.</param>
/// <returns>Each number reached, with the index of the first sequence ending on it.</returns>
static Dictionary<long, int> FirstReaching(SequenceRun[] runs)
{
    var first = new Dictionary<long, int>();
    for (var index = 0; index < runs.Length; index++)
    {
        first.TryAdd(runs[index].Values[^1], index);
    }
    return first;
}

/// <summary>Adds up every number reached with up to <c>MaxPresses</c> presses.</summary>
/// <param name="reached">The numbers reached.</param>
/// <returns>Their sum, with how many there are as the detail.</returns>
static Answer SolvePart1(IReadOnlyCollection<Reached> reached) =>
    new(SumOf(reached).ToString(), $"{reached.Count} numbers reached");

/// <summary>Adds up every number reached with unlimited presses and at most 4 digits.</summary>
/// <param name="reached">The numbers reached.</param>
/// <returns>Their sum, with how many there are and the most presses any needs as the detail.</returns>
static Answer SolvePart2(IReadOnlyCollection<Reached> reached) =>
    new(SumOf(reached).ToString(), $"{reached.Count} numbers, up to {reached.Max(number => number.Presses)} presses");

/// <summary>Adds up some numbers reached.</summary>
/// <param name="reached">The numbers.</param>
/// <returns>Their sum.</returns>
static long SumOf(IEnumerable<Reached> reached) => reached.Sum(number => number.Value);

/// <summary>Counts numbers by the presses they need.</summary>
/// <param name="reached">The numbers, each with a shortest sequence.</param>
/// <param name="mostPresses">The most presses to count up to.</param>
/// <returns>Indexed by presses: how many numbers need that many.</returns>
static int[] CountByPresses(IEnumerable<Reached> reached, int mostPresses)
{
    var counts = new int[mostPresses + 1];
    foreach (var number in reached)
    {
        counts[number.Presses]++;
    }
    return counts;
}

/// <summary>Describes a press sequence as its buttons' labels, such as "[9][*9]".</summary>
/// <param name="buttons">The buttons.</param>
/// <param name="sequence">The buttons pressed, by index.</param>
/// <returns>The labels in brackets, or "(no buttons pushed)".</returns>
static string DescribeSequence(CalculatorKey[] buttons, int[] sequence) =>
    sequence.Length == 0 ? "(no buttons pushed)" : string.Concat(sequence.Select(index => $"[{buttons[index].Label}]"));

#if !WINDOWS
// How many numbers the console prints per line.
const int ConsoleNumbersPerLine = 12;
// The longest bar in the console chart, in characters.
const int ConsoleBarWidth = 50;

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
/// Prints part 1's numbers reached in order, a line of them at a time (in debug mode, instead
/// each with a shortest press sequence, as the puzzle lists them), then a chart of part 2's
/// numbers by the presses they need.
/// </summary>
/// <param name="data">The buttons and the numbers they reach.</param>
/// <param name="debug">Whether to list each number's press sequence.</param>
static void PrintVisualisation(VisualisationData data, bool debug)
{
    var sorted = data.Reached.OrderBy(number => number.Value).ToArray();
    var width = sorted[^1].Value.ToString().Length;
    Console.WriteLine($"{sorted.Length} numbers reached with up to {MaxPresses} presses:");
    if (debug)
    {
        foreach (var (value, sequence) in sorted)
        {
            Console.WriteLine($"{value.ToString().PadLeft(width)}: {DescribeSequence(data.Buttons, sequence)}");
        }
    }
    else
    {
        foreach (var line in sorted.Chunk(ConsoleNumbersPerLine))
        {
            Console.WriteLine(string.Join(" ", line.Select(number => number.Value.ToString().PadLeft(width))));
        }
    }
    Console.WriteLine();

    // Part 2: how many numbers need each number of presses, scaled so the longest bar is ConsoleBarWidth.
    var capped = data.Capped;
    var byPresses = CountByPresses(capped, capped.Max(number => number.Presses));
    var maxCount = Math.Max(1, byPresses.Max());
    var labelWidth = $"{byPresses.Length - 1} presses".Length;
    Console.WriteLine($"{capped.Length} numbers reached with unlimited presses and at most {RegisterLimit.ToString().Length} digits, by presses needed:");
    for (var presses = 0; presses < byPresses.Length; presses++)
    {
        // Round up, so a count with any numbers always shows at least one block.
        var barLength = (byPresses[presses] * ConsoleBarWidth + maxCount - 1) / maxCount;
        var label = presses == 1 ? "1 press" : $"{presses} presses";
        Console.WriteLine($"{label.PadRight(labelWidth)} │{new string('█', barLength)} {byPresses[presses]}");
    }
    Console.WriteLine();
}
#endif

#if WINDOWS
// Layout, in 96-DPI pixels.
const int CalcMargin = 20;
const int CalcMinHeight = 440;
const float CalculatorWidth = 300;
const float DisplayHeight = 96;
const float KeyGap = 10;
const float KeyHeight = 52;
const int KeyColumns = 3;
const float ChipGap = 6;
const float MaxChipWidth = 64;
const float ChipAspect = 0.5f;
// The part 2 grid shows every number the register can hold, this many to a row.
const int GridColumns = 100;
const float GridKeyWidth = 170;

/// <summary>
/// The window animates in two phases: part 1, replaying every press sequence, one per step,
/// shortest first; then part 2, one number per step in the order the search finds them.
/// </summary>
/// <param name="data">The buttons and the numbers they reach.</param>
/// <returns>How many sequences, plus how many numbers part 2 reaches.</returns>
static int AnimationSteps(VisualisationData data) => data.Sequences.Length + data.Capped.Length;

/// <summary>
/// The answers so far: part 1 from the sequences replayed, added up as the solution does; then
/// part 2 from the numbers its search has found.
/// </summary>
/// <param name="data">The buttons and the numbers they reach.</param>
/// <param name="step">How many steps have been done.</param>
/// <returns>Both answers so far: part 2's is "—" until its phase starts.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var sequences = data.Sequences.Length;
    var part1 = SolvePart1(CollectedBy(data, Math.Min(step, sequences)));
    return step <= sequences ? (part1, new Answer("—")) : (part1, SolvePart2(data.Capped[..(step - sequences)]));
}

/// <summary>The numbers collected after some sequences: each sequence's result, once.</summary>
/// <param name="data">The buttons and the numbers they reach.</param>
/// <param name="step">How many sequences have been replayed.</param>
/// <returns>The numbers collected so far.</returns>
static List<Reached> CollectedBy(VisualisationData data, int step) =>
    data.Reached.Where(number => data.FirstSequenceFor[number.Value] < step).ToList();

/// <summary>The calculator and collection fit the window, unless it's too small for them.</summary>
/// <param name="data">The buttons and the numbers they reach.</param>
/// <param name="available">The visible area, in 96-DPI pixels.</param>
/// <param name="step">Unused: the layout is the same throughout.</param>
/// <returns>The height to draw in, in 96-DPI pixels.</returns>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, CalcMinHeight);

/// <summary>
/// Draws part 1's phase while there are sequences left to replay, then part 2's grid. In part
/// 1's, the collection has a slot for every reachable number in order, filled as each is first
/// reached, with the latest result popping in, or flashing if it was already collected.
/// </summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">The buttons and the numbers they reach.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How many sequences have been replayed, fractional while replaying the next.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    if (step < data.Sequences.Length)
    {
        DrawCalculatorPhase(graphics, data, bounds, step);
    }
    else
    {
        DrawGridPhase(graphics, data.Capped, bounds, step - data.Sequences.Length);
    }
}

/// <summary>
/// Draws part 2's phase: every number the register can hold, 0 to 9999, as a grid of 100 rows
/// of 100, each lit up when the search reaches it, coloured by the presses it needs. The number
/// found last is ringed; the key counts the numbers found by presses.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="capped">Part 2's numbers, in the order the search finds them.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="found">How many have been found, fractional while finding the next.</param>
static void DrawGridPhase(Graphics graphics, Reached[] capped, Rectangle bounds, double found)
{
    var shown = Math.Min((int)Math.Ceiling(found), capped.Length);
    var mostPresses = capped.Max(number => number.Presses);
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString(
        $"Unlimited presses, at most {RegisterLimit.ToString().Length} digits: {shown} of {capped.Length} numbers found",
        Theme.Heading, textBrush, CalcMargin, CalcMargin);
    graphics.DrawString(
        $"Every number from 0 to {RegisterLimit}, {GridColumns} to a row, lit as the search reaches it",
        Theme.Small, mutedBrush, CalcMargin, CalcMargin + 22);

    var rows = (int)(RegisterLimit / GridColumns) + 1;
    var gridTop = 76f;
    var labelWidth = 40f;
    var cell = Math.Max(1f, Math.Min(
        (bounds.Width - CalcMargin * 3 - labelWidth - GridKeyWidth) / GridColumns, (bounds.Height - gridTop - CalcMargin) / rows));
    var grid = new RectangleF(CalcMargin + labelWidth, gridTop, cell * GridColumns, cell * rows);
    using var emptyBrush = new SolidBrush(Theme.Background);
    graphics.FillRectangle(emptyBrush, grid);

    // Row labels every tenth row: the row's first number.
    using var rightAligned = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
    for (var row = 0; row < rows; row += 10)
    {
        graphics.DrawString(
            (row * GridColumns).ToString(), Theme.Small, mutedBrush,
            new RectangleF(CalcMargin, grid.Y + row * cell - 8, labelWidth - 6, cell + 16), rightAligned);
    }

    var depthBrushes = Enumerable.Range(0, mostPresses + 1).Select(presses => new SolidBrush(PressesColour(presses, mostPresses))).ToArray();
    for (var index = 0; index < shown; index++)
    {
        var value = capped[index].Value;
        graphics.FillRectangle(
            depthBrushes[capped[index].Presses], grid.X + value % GridColumns * cell, grid.Y + value / GridColumns * cell, cell, cell);
    }
    if (shown > 0 && shown < capped.Length)
    {
        var latest = capped[shown - 1].Value;
        using var ring = new Pen(Theme.Text, 1.5f);
        var centre = new PointF(grid.X + (latest % GridColumns + 0.5f) * cell, grid.Y + (latest / GridColumns + 0.5f) * cell);
        graphics.DrawEllipse(ring, centre.X - 6, centre.Y - 6, 12, 12);
    }

    // The key: a swatch per press count, with how many numbers found so far need it.
    var keyX = grid.Right + CalcMargin * 2;
    graphics.DrawString("Presses needed", Theme.Small, mutedBrush, keyX, gridTop);
    var byPresses = CountByPresses(capped[..shown], mostPresses);
    for (var presses = 0; presses <= mostPresses; presses++)
    {
        var y = gridTop + 22 + presses * 20;
        graphics.FillRoundedRectangle(depthBrushes[presses], new RectangleF(keyX, y + 3, 12, 12), new SizeF(3, 3));
        graphics.DrawString(presses.ToString(), Theme.Small, textBrush, keyX + 18, y);
        graphics.DrawString(byPresses[presses].ToString(), Theme.Small, mutedBrush, keyX + 52, y);
    }
    foreach (var brush in depthBrushes)
    {
        brush.Dispose();
    }
}

/// <summary>A colour for how many presses a number needs: cool for few, warm for many.</summary>
/// <param name="presses">The presses needed.</param>
/// <param name="mostPresses">The most any number needs.</param>
/// <returns>The colour.</returns>
static Color PressesColour(int presses, int mostPresses)
{
    var fraction = mostPresses == 0 ? 0 : presses / (double)mostPresses;
    // From blue (hue 220) to red (hue 0), at fixed saturation and brightness.
    var hue = 220 * (1 - fraction);
    const double Saturation = 0.75;
    const double Brightness = 0.85;
    var chroma = Brightness * Saturation;
    var second = chroma * (1 - Math.Abs(hue / 60 % 2 - 1));
    var (red, green, blue) = (int)(hue / 60) switch
    {
        0 => (chroma, second, 0.0),
        1 => (second, chroma, 0.0),
        2 => (0.0, chroma, second),
        _ => (0.0, second, chroma),
    };
    var lightness = Brightness - chroma;
    return Color.FromArgb((int)((red + lightness) * 255), (int)((green + lightness) * 255), (int)((blue + lightness) * 255));
}

/// <summary>
/// Draws part 1's phase: the calculator replaying the current press sequence (keys lighting
/// up as pressed, the display following the register), and beside it the collection.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">The buttons and the numbers they reach.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How many sequences have been replayed, fractional while replaying the next.</param>
static void DrawCalculatorPhase(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    var sequences = data.Sequences;
    var current = Math.Min((int)Math.Floor(step), sequences.Length - 1);
    var progress = step >= sequences.Length ? 1 : step - current;
    var done = Math.Min((int)Math.Floor(step), sequences.Length);
    var run = sequences[current];
    // Presses are spread across the step, leaving its last share to show the result.
    var pressesShown = Math.Min(run.Sequence.Length, (int)(progress * (run.Sequence.Length + 1)));
    var pressProgress = progress * (run.Sequence.Length + 1) - pressesShown;

    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString($"Sequence {current + 1} of {sequences.Length}", Theme.Heading, textBrush, CalcMargin, CalcMargin);
    graphics.DrawString(
        $"Every way of pressing up to {MaxPresses} buttons, shortest first. Each number counts once.",
        Theme.Small, mutedBrush, CalcMargin, CalcMargin + 22);

    var calculator = new RectangleF(CalcMargin, 70, CalculatorWidth, bounds.Height - 70 - CalcMargin);
    DrawCalculator(graphics, data.Buttons, run, pressesShown, (float)pressProgress, calculator);

    var collectionLeft = calculator.Right + CalcMargin * 2;
    var collection = new RectangleF(collectionLeft, 70, bounds.Width - collectionLeft - CalcMargin, bounds.Height - 70 - CalcMargin);
    // The result of the sequence just finished pops in if new, or flashes if already collected.
    var latest = done > 0 ? sequences[done - 1] : null;
    var latestAge = step >= sequences.Length ? 1 : progress;
    DrawCollection(graphics, data, done, latest, (float)latestAge, collection);
}

/// <summary>
/// Draws the calculator: a display showing the register and the presses so far, over a key for
/// each button. The key just pressed glows, fading; keys pressed earlier in the sequence are
/// outlined.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="buttons">The buttons.</param>
/// <param name="run">The sequence being replayed.</param>
/// <param name="pressesShown">How many of its presses have happened.</param>
/// <param name="pressProgress">How far since the last press, 0 to 1.</param>
/// <param name="area">The calculator's area.</param>
static void DrawCalculator(Graphics graphics, CalculatorKey[] buttons, SequenceRun run, int pressesShown, float pressProgress, RectangleF area)
{
    using var body = new SolidBrush(Color.FromArgb(0x2B, 0x30, 0x3A));
    var keyRows = (buttons.Length + KeyColumns - 1) / KeyColumns;
    var bodyHeight = Math.Min(area.Height, DisplayHeight + 40 + keyRows * (KeyHeight + KeyGap));
    graphics.FillRoundedRectangle(body, new RectangleF(area.X, area.Y, area.Width, bodyHeight), new SizeF(24, 24));

    // The display: the register big on the right, the presses so far small above it.
    var display = new RectangleF(area.X + 16, area.Y + 16, area.Width - 32, DisplayHeight);
    using var screen = new SolidBrush(Color.FromArgb(0xD9, 0xE8, 0xC8));
    graphics.FillRoundedRectangle(screen, display, new SizeF(12, 12));
    using var screenText = new SolidBrush(Color.FromArgb(0x1E, 0x2A, 0x14));
    using var screenMuted = new SolidBrush(Color.FromArgb(0x5A, 0x6B, 0x4C));
    using var rightAligned = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Far };
    using var digits = new Font("Consolas", 40, GraphicsUnit.Pixel);
    using var topRight = new StringFormat { Alignment = StringAlignment.Far };
    graphics.DrawString(
        DescribeSequence(buttons, run.Sequence[..pressesShown]), Theme.Small, screenMuted,
        new RectangleF(display.X + 10, display.Y + 8, display.Width - 20, 20), topRight);
    graphics.DrawString(
        run.Values[pressesShown].ToString(), digits, screenText,
        new RectangleF(display.X + 10, display.Y, display.Width - 20, display.Height - 6), rightAligned);

    // The keys.
    var keysTop = display.Bottom + 24;
    var keyWidth = (area.Width - 32 - (KeyColumns - 1) * KeyGap) / KeyColumns;
    using var keyFont = new Font("Segoe UI Semibold", 18, GraphicsUnit.Pixel);
    using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    var justPressed = pressesShown > 0 ? run.Sequence[pressesShown - 1] : -1;
    var pressedEarlier = run.Sequence[..Math.Max(0, pressesShown - 1)];
    for (var index = 0; index < buttons.Length; index++)
    {
        var key = new RectangleF(
            area.X + 16 + index % KeyColumns * (keyWidth + KeyGap), keysTop + index / KeyColumns * (KeyHeight + KeyGap), keyWidth, KeyHeight);
        var glow = index == justPressed ? 1 - pressProgress : 0;
        var keyColour = Blend(Color.FromArgb(0x47, 0x4E, 0x5C), Theme.Part1, glow);
        using var keyBrush = new SolidBrush(keyColour);
        graphics.FillRoundedRectangle(keyBrush, key, new SizeF(12, 12));
        if (pressedEarlier.Contains(index) || index == justPressed)
        {
            using var outline = new Pen(Theme.Part1, 2);
            graphics.DrawRoundedRectangle(outline, key, new SizeF(12, 12));
        }
        using var labelBrush = new SolidBrush(Color.White);
        graphics.DrawString(buttons[index].Label, keyFont, labelBrush, key, centred);
    }
}

/// <summary>
/// Draws the collection: a slot for every reachable number, in order, filled once collected.
/// The latest sequence's result pops in if it was new, or its slot flashes if it was already
/// collected.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">The buttons and the numbers they reach.</param>
/// <param name="done">How many sequences have been replayed.</param>
/// <param name="latest">The sequence replayed last, if any.</param>
/// <param name="latestAge">How long since it finished, 0 to 1.</param>
/// <param name="area">The collection's area.</param>
static void DrawCollection(Graphics graphics, VisualisationData data, int done, SequenceRun? latest, float latestAge, RectangleF area)
{
    var collected = CollectedBy(data, done);
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString("Numbers reached", Theme.Small, mutedBrush, area.X, area.Y);
    graphics.DrawString(
        $"{collected.Count} of {data.Reached.Length} · sum {collected.Sum(number => number.Value)}", Theme.Heading, textBrush, area.X, area.Y + 16);
    var latestValue = latest?.Values[^1];
    var latestWasNew = latest is not null && data.FirstSequenceFor[latestValue!.Value] == done - 1;
    if (latest is not null && latestAge < 1)
    {
        using var noteBrush = new SolidBrush(Color.FromArgb((int)(255 * (1 - latestAge)), latestWasNew ? Theme.Part1 : Theme.MutedText));
        graphics.DrawString(
            latestWasNew ? $"New: {latestValue}" : $"Already have {latestValue}", Theme.Small, noteBrush, area.X, area.Y + 40);
    }

    // Slots: as many columns as fit, sized so every number fits in the area.
    var slots = data.Reached.OrderBy(number => number.Value).Select(number => number.Value).ToArray();
    var gridTop = area.Y + 66;
    var gridHeight = area.Bottom - gridTop;
    var chipWidth = MaxChipWidth;
    int columns;
    while (true)
    {
        columns = Math.Max(1, (int)((area.Width + ChipGap) / (chipWidth + ChipGap)));
        var rows = (slots.Length + columns - 1) / columns;
        if (rows * (chipWidth * ChipAspect + ChipGap) <= gridHeight || chipWidth <= 16)
        {
            break;
        }
        chipWidth -= 2;
    }
    var chipHeight = chipWidth * ChipAspect;
    var collectedValues = collected.Select(number => number.Value).ToHashSet();
    using var font = new Font("Consolas", chipHeight * 0.55f, GraphicsUnit.Pixel);
    using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    using var emptyPen = new Pen(Theme.Border);
    using var emptyBrush = new SolidBrush(Color.FromArgb(0xB0, 0xB6, 0xC0));

    for (var index = 0; index < slots.Length; index++)
    {
        var value = slots[index];
        var chip = new RectangleF(
            area.X + index % columns * (chipWidth + ChipGap), gridTop + index / columns * (chipHeight + ChipGap), chipWidth, chipHeight);
        if (!collectedValues.Contains(value))
        {
            graphics.DrawRoundedRectangle(emptyPen, chip, new SizeF(8, 8));
            continue;
        }
        var isLatest = latestAge < 1 && value == latestValue;
        // A new number pops: drawn larger and bright, settling to the collected look.
        var pop = isLatest && latestWasNew ? 1 - latestAge : 0;
        var grow = chipWidth * 0.25f * pop;
        var shape = RectangleF.Inflate(chip, grow / 2, grow * ChipAspect / 2);
        var fill = isLatest && !latestWasNew ? Blend(Color.FromArgb(0xDB, 0xEA, 0xFE), Theme.Neutral, 1 - latestAge) : Blend(Color.FromArgb(0xDB, 0xEA, 0xFE), Theme.Part1, pop);
        using var chipBrush = new SolidBrush(fill);
        graphics.FillRoundedRectangle(chipBrush, shape, new SizeF(8, 8));
        using var chipText = new SolidBrush(pop > 0.5f ? Color.White : Theme.Text);
        graphics.DrawString(value.ToString(), font, chipText, shape, centred);
    }
}

/// <summary>A colour part way between two others.</summary>
/// <param name="from">The colour at 0.</param>
/// <param name="to">The colour at 1.</param>
/// <param name="amount">How far, 0 to 1.</param>
/// <returns>The blend.</returns>
static Color Blend(Color from, Color to, float amount)
{
    amount = Math.Clamp(amount, 0, 1);
    return Color.FromArgb(
        (int)(from.R + (to.R - from.R) * amount), (int)(from.G + (to.G - from.G) * amount), (int)(from.B + (to.B - from.B) * amount));
}
#endif

/// <summary>A calculator button.</summary>
/// <param name="Label">Its label, without brackets.</param>
/// <param name="Press">What it does to the register.</param>
record CalculatorKey(string Label, Func<long, long> Press);

/// <summary>A number reached, with a shortest press sequence for it.</summary>
/// <param name="Value">The number.</param>
/// <param name="Sequence">The buttons pressed, by index.</param>
record Reached(long Value, int[] Sequence)
{
    /// <summary>The presses it needs.</summary>
    public int Presses => Sequence.Length;
}

/// <summary>A press sequence and the register after each of its presses.</summary>
/// <param name="Sequence">The buttons pressed, by index.</param>
/// <param name="Values">The register at the start (0), then after each press.</param>
record SequenceRun(int[] Sequence, long[] Values);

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
/// <param name="Buttons">The buttons.</param>
/// <param name="Reached">Every number reached, in the order first reached, with a shortest sequence.</param>
/// <param name="Sequences">Every press sequence, shortest first, with the register along the way.</param>
/// <param name="FirstSequenceFor">Each number reached, with the index of the first sequence to reach it.</param>
/// <param name="Capped">Part 2's numbers, with unlimited presses and at most 4 digits, in the order first reached.</param>
record VisualisationData(
    CalculatorKey[] Buttons, Reached[] Reached, SequenceRun[] Sequences, Dictionary<long, int> FirstSequenceFor, Reached[] Capped);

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

/// <summary>
/// The window: a header with the input file, the two answers, and the visualisation, with a
/// player bar (play/pause, restart, speed and seek) when the visualisation is animated.
/// </summary>
sealed class ResultWindow : Form
{
    /// <summary>The animation speeds offered, in steps per second.</summary>
    static readonly int[] Speeds = [1, 2, 5, 10, 25, 50, 100, 250, 500];
    const int DefaultSpeed = 100;
    /// <summary>Time between animation frames, in milliseconds (about 60 a second).</summary>
    const int FrameInterval = 15;

    readonly Func<string, Result> _solve;
    readonly Func<VisualisationData, int> _animationSteps;
    readonly Func<VisualisationData, int, (Answer, Answer)> _answersAt;
    readonly string _initialFilename;
    readonly Label _fileLabel;
    readonly AnswerCard _part1Card;
    readonly AnswerCard _part2Card;
    readonly VisualisationCanvas _canvas;
    readonly TableLayoutPanel _playerBar;
    readonly Button _playButton;
    readonly ComboBox _speedPicker;
    readonly TrackBar _scrubber;
    readonly System.Windows.Forms.Timer _frameTimer = new() { Interval = FrameInterval };
    readonly System.Diagnostics.Stopwatch _clock = System.Diagnostics.Stopwatch.StartNew();
    TimeSpan _lastFrame;
    string? _path;
    Result? _result;
    int _steps;
    double _step;
    /// <summary>The whole step the answer cards show, so they change only when it does.</summary>
    int _answersStep = -1;

    /// <summary>Shows the window and returns once it's closed.</summary>
    /// <param name="title">The day's title.</param>
    /// <param name="filename">The input file to open first: relative to the working directory or the exe.</param>
    /// <param name="solve">Solves an input file.</param>
    /// <param name="animationSteps">How many steps the day's visualisation animates through (0: none).</param>
    /// <param name="answersAt">The provisional answers at a step of the animation.</param>
    /// <param name="measure">Measures the day's visualisation.</param>
    /// <param name="draw">Draws the day's visualisation at an animation step.</param>
    public static void Run(
        string title,
        string filename,
        Func<string, Result> solve,
        Func<VisualisationData, int> animationSteps,
        Func<VisualisationData, int, (Answer, Answer)> answersAt,
        Func<VisualisationData, Size, double, int> measure,
        Action<Graphics, VisualisationData, Rectangle, double> draw)
    {
        // Windows Forms needs a single-threaded apartment (for the clipboard and file dialogs),
        // and the Main that top-level statements generate can't be marked [STAThread].
        var thread = new Thread(() =>
        {
            Application.SetHighDpiMode(HighDpiMode.PerMonitorV2);
            Application.EnableVisualStyles();
            Application.SetCompatibleTextRenderingDefault(false);
            Application.Run(new ResultWindow(title, filename, solve, animationSteps, answersAt, measure, draw));
        });
        thread.SetApartmentState(ApartmentState.STA);
        thread.Start();
        thread.Join();
    }

    ResultWindow(
        string title,
        string filename,
        Func<string, Result> solve,
        Func<VisualisationData, int> animationSteps,
        Func<VisualisationData, int, (Answer, Answer)> answersAt,
        Func<VisualisationData, Size, double, int> measure,
        Action<Graphics, VisualisationData, Rectangle, double> draw)
    {
        _solve = solve;
        _animationSteps = animationSteps;
        _answersAt = answersAt;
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

        // The player bar, below the visualisation; hidden unless it's animated.
        _playButton = new Button { Text = "Pause", Size = new Size(84, 30), Anchor = AnchorStyles.Left, Margin = new Padding(0, 0, 8, 0) };
        _playButton.Click += (_, _) => TogglePlaying();
        var restartButton = new Button { Text = "Restart", Size = new Size(84, 30), Anchor = AnchorStyles.Left, Margin = new Padding(0) };
        restartButton.Click += (_, _) =>
        {
            _step = 0;
            Play();
        };
        var speedLabel = new Label
        {
            Text = "Speed",
            AutoSize = true,
            Anchor = AnchorStyles.Left,
            ForeColor = Theme.MutedText,
            Margin = new Padding(20, 0, 6, 0),
        };
        _speedPicker = new ComboBox { DropDownStyle = ComboBoxStyle.DropDownList, Width = 120, Anchor = AnchorStyles.Left, Margin = new Padding(0) };
        foreach (var speed in Speeds)
        {
            _speedPicker.Items.Add($"{speed} steps/s");
        }
        _speedPicker.SelectedIndex = Array.IndexOf(Speeds, DefaultSpeed);
        _scrubber = new TrackBar
        {
            Dock = DockStyle.Fill,
            AutoSize = false,
            TickStyle = TickStyle.None,
            BackColor = Theme.Background,
            Margin = new Padding(16, 4, 0, 0),
        };
        // Scroll fires only when the user moves it, not when playback updates its value.
        _scrubber.Scroll += (_, _) =>
        {
            _step = _scrubber.Value;
            if (_step >= _steps)
            {
                Pause();
            }
            ShowStep();
        };
        _playerBar = new TableLayoutPanel
        {
            Dock = DockStyle.Bottom,
            Height = 46,
            ColumnCount = 5,
            RowCount = 1,
            Padding = new Padding(0, 12, 0, 0),
            Visible = false,
        };
        for (var column = 0; column < 4; column++)
        {
            _playerBar.ColumnStyles.Add(new ColumnStyle(SizeType.AutoSize));
        }
        _playerBar.ColumnStyles.Add(new ColumnStyle(SizeType.Percent, 100));
        _playerBar.RowStyles.Add(new RowStyle(SizeType.Percent, 100));
        _playerBar.Controls.Add(_playButton, 0, 0);
        _playerBar.Controls.Add(restartButton, 1, 0);
        _playerBar.Controls.Add(speedLabel, 2, 0);
        _playerBar.Controls.Add(_speedPicker, 3, 0);
        _playerBar.Controls.Add(_scrubber, 4, 0);

        _frameTimer.Tick += (_, _) => AdvanceFrame();

        AutoScaleDimensions = new SizeF(96f, 96f);
        AutoScaleMode = AutoScaleMode.Dpi;
        ClientSize = new Size(960, 820);
        // Docking works from the last control added: header and cards at the top, the player
        // bar at the bottom, then the visualisation fills the rest.
        Controls.Add(canvasHost);
        Controls.Add(_playerBar);
        Controls.Add(cards);
        Controls.Add(header);
        ResumeLayout(false);
        PerformLayout();
    }

    protected override void OnLoad(EventArgs e)
    {
        base.OnLoad(e);
        // At high display scaling the default size can be taller than the screen: fit it.
        var workingArea = Screen.FromControl(this).WorkingArea;
        if (Width > workingArea.Width || Height > workingArea.Height)
        {
            Size = new Size(Math.Min(Width, workingArea.Width), Math.Min(Height, workingArea.Height));
            CenterToScreen();
        }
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

    protected override void OnFormClosed(FormClosedEventArgs e)
    {
        _frameTimer.Dispose();
        base.OnFormClosed(e);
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
        _result = result;
        _fileLabel.Text = Path.GetFullPath(path);
        _canvas.SetData(result.Visualisation);

        // Start the animation from the beginning, if there is one.
        _steps = _animationSteps(result.Visualisation);
        _step = 0;
        _answersStep = -1;
        _scrubber.Maximum = Math.Max(_steps, 1);
        _scrubber.LargeChange = Math.Max(1, _steps / 20);
        _playerBar.Visible = _steps > 0;
        if (_steps > 0)
        {
            Play();
        }
        else
        {
            Pause();
            ShowStep();
        }
    }

    /// <summary>Plays the animation from the current step, or from the start if it had finished.</summary>
    void Play()
    {
        if (_steps == 0)
        {
            return;
        }
        if (_step >= _steps)
        {
            _step = 0;
        }
        _lastFrame = _clock.Elapsed;
        _frameTimer.Start();
        UpdatePlayButton();
        ShowStep();
    }

    /// <summary>Stops the animation where it is.</summary>
    void Pause()
    {
        _frameTimer.Stop();
        UpdatePlayButton();
    }

    void TogglePlaying()
    {
        if (_frameTimer.Enabled)
        {
            Pause();
        }
        else
        {
            Play();
        }
    }

    /// <summary>Moves the animation on by the time since the last frame, at the chosen speed.</summary>
    void AdvanceFrame()
    {
        // Advancing by elapsed time, not per tick, keeps the speed right when frames are late.
        var now = _clock.Elapsed;
        var seconds = (now - _lastFrame).TotalSeconds;
        _lastFrame = now;
        _step = Math.Min(_steps, _step + seconds * Speeds[_speedPicker.SelectedIndex]);
        if (_step >= _steps)
        {
            Pause();
        }
        ShowStep();
    }

    /// <summary>Shows the current step in the visualisation, the seek bar and the answers.</summary>
    void ShowStep()
    {
        _scrubber.Value = Math.Min((int)_step, _scrubber.Maximum);
        _canvas.SetStep(_step);
        ShowAnswers();
    }

    /// <summary>
    /// Shows the final answers once the animation reaches its last step (or straight away if it
    /// isn't animated), and before that, the answers so far: only when a whole step completes.
    /// </summary>
    void ShowAnswers()
    {
        if (_result is null)
        {
            return;
        }
        var wholeStep = Math.Min((int)Math.Floor(_step), _steps);
        if (wholeStep == _answersStep)
        {
            return;
        }
        _answersStep = wholeStep;
        if (wholeStep >= _steps)
        {
            _part1Card.SetAnswer(_result.Part1);
            _part2Card.SetAnswer(_result.Part2);
            return;
        }
        var (part1, part2) = _answersAt(_result.Visualisation, wholeStep);
        _part1Card.SetAnswer(part1, provisional: true);
        _part2Card.SetAnswer(part2, provisional: true);
    }

    void UpdatePlayButton() =>
        _playButton.Text = _frameTimer.Enabled ? "Pause" : _step >= _steps ? "Replay" : "Play";
}

/// <summary>
/// A card showing one part's answer. Clicking it copies a final answer; a provisional one (part
/// way through an animation) is marked "so far", greyed, and can't be copied.
/// </summary>
sealed class AnswerCard : Control
{
    const float CornerRadius = 10;
    readonly string _label;
    readonly Color _accent;
    Answer? _answer;
    bool _provisional;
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
    /// <param name="provisional">Whether it's only the answer so far, part way through an animation.</param>
    public void SetAnswer(Answer answer, bool provisional = false)
    {
        _answer = answer;
        _provisional = provisional;
        _copied = false;
        Cursor = provisional ? Cursors.Default : Cursors.Hand;
        Invalidate();
    }

    protected override void OnClick(EventArgs e)
    {
        base.OnClick(e);
        if (!_provisional && _answer is { Value.Length: > 0 } answer)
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
        if (_provisional)
        {
            var labelWidth = graphics.MeasureString(_label, Theme.Heading).Width;
            graphics.DrawString("so far", Theme.Small, muted, 36 + labelWidth, 17);
        }

        if (_answer is null)
        {
            graphics.DrawString("—", Theme.Answer, muted, 18, 38);
            return;
        }
        graphics.DrawString(_answer.Value, Theme.Answer, _provisional ? muted : text, 16, 38);
        var footer = _copied ? "Copied to the clipboard"
            : _answer.Detail.Length > 0 ? _answer.Detail
            : _provisional ? "" : "Click to copy";
        var footerArea = new RectangleF(20, 84, card.Width - 40, 20);
        using var trimmed = new StringFormat { Trimming = StringTrimming.EllipsisCharacter, FormatFlags = StringFormatFlags.NoWrap };
        graphics.DrawString(footer, Theme.Body, _copied ? accent : muted, footerArea, trimmed);
    }
}

/// <summary>A scrolling area that the day's drawing code paints.</summary>
sealed class VisualisationCanvas : ScrollableControl
{
    readonly Func<VisualisationData, Size, double, int> _measure;
    readonly Action<Graphics, VisualisationData, Rectangle, double> _draw;
    VisualisationData? _data;
    double _step;

    /// <param name="measure">Measures the day's visualisation.</param>
    /// <param name="draw">Draws the day's visualisation at an animation step.</param>
    public VisualisationCanvas(Func<VisualisationData, Size, double, int> measure, Action<Graphics, VisualisationData, Rectangle, double> draw)
    {
        _measure = measure;
        _draw = draw;
        AutoScroll = true;
        DoubleBuffered = true;
        ResizeRedraw = true;
        BackColor = Theme.Surface;
    }

    float DpiScale => DeviceDpi / 96f;

    /// <summary>The visible area in 96-DPI pixels.</summary>
    Size LogicalSize => new((int)(ClientSize.Width / DpiScale), (int)(ClientSize.Height / DpiScale));

    /// <summary>Shows new data, from its first animation step.</summary>
    /// <param name="data">What to visualise.</param>
    public void SetData(VisualisationData data)
    {
        _data = data;
        _step = 0;
        AutoScrollPosition = Point.Empty;
        UpdateScrollHeight();
        Invalidate();
    }

    /// <summary>Redraws at an animation step.</summary>
    /// <param name="step">The step to show.</param>
    public void SetStep(double step)
    {
        _step = step;
        // The height can depend on the step, such as a fitted animation becoming a scrolling chart.
        UpdateScrollHeight();
        Invalidate();
    }

    void UpdateScrollHeight()
    {
        var scrollSize = _data is null
            ? Size.Empty
            : new Size(0, (int)Math.Ceiling(_measure(_data, LogicalSize, _step) * DpiScale));
        if (scrollSize != AutoScrollMinSize)
        {
            AutoScrollMinSize = scrollSize;
        }
    }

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
        var size = LogicalSize;
        _draw(graphics, _data, new Rectangle(0, 0, size.Width, _measure(_data, size, _step)), _step);
    }
}
#endif
