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
ResultWindow.Run(
    Title, filename, path => Solve(path, debug), AnimationSteps, AnswersAt, MeasureVisualisation, DrawVisualisation);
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
/// <returns>Both answers, and the numbers and their frequencies to chart.</returns>
static Result Solve(string filename, bool debug)
{
    var numbers = ParseInput(filename);
    if (debug)
    {
        Console.WriteLine($"Loaded {numbers.Length} numbers");
    }
    var frequencies = CountFrequencies(numbers);
    return new Result(SolvePart1(frequencies), SolvePart2(frequencies), new VisualisationData(frequencies, numbers));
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
// Layout of the window's charts, in 96-DPI pixels.
const int ChartMargin = 20;
const int ChartHeaderHeight = 76;
const int ChartRowHeight = 22;
const int ChartBarHeight = 14;
const int ChartCountWidth = 36;
// The race's extra layout: it fits the window, with the leaderboard above a least-common panel
// and a ticker of the input along the bottom.
const int RaceMinHeight = 440;
const int RaceRankWidth = 44;
const int RaceLeastCommonRows = 5;
const int RaceSectionGap = 14;
const int RaceSectionLabelHeight = 22;
const int TickerHeight = 36;
const float TickerChipWidth = 40;
const float TickerChipSpacing = 46;
const float TickerLabelWidth = 60;

/// <summary>The window animates the counting: one step per input number.</summary>
/// <param name="data">The numbers and their final frequencies.</param>
/// <returns>How many numbers there are.</returns>
static int AnimationSteps(VisualisationData data) => data.Numbers.Length;

/// <summary>
/// Both answers from the numbers counted so far, using the solution's own counting and parts,
/// so they always match the leaderboard and the least-common panel.
/// </summary>
/// <param name="data">The numbers and their final frequencies.</param>
/// <param name="step">How many numbers have been counted.</param>
/// <returns>Both answers so far, or "—" until there are enough distinct numbers to multiply.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var frequencies = CountFrequencies(data.Numbers[..step]);
    return frequencies.Length < SelectionSize
        ? (new Answer("—"), new Answer("—"))
        : (SolvePart1(frequencies), SolvePart2(frequencies));
}

/// <summary>
/// While counting, the race fits the window (unless the window is too small for it); once
/// finished, the full chart scrolls, with a header then one row per distinct number.
/// </summary>
/// <param name="data">The numbers and their final frequencies.</param>
/// <param name="available">The visible area, in 96-DPI pixels.</param>
/// <param name="step">How many numbers have been counted.</param>
/// <returns>The height to draw in, in 96-DPI pixels.</returns>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    IsFinished(data, step)
        ? ChartHeaderHeight + data.Frequencies.Length * ChartRowHeight + ChartMargin
        : Math.Max(available.Height, RaceMinHeight);

/// <summary>Whether every number has been counted, so the full chart shows.</summary>
/// <param name="data">The numbers and their final frequencies.</param>
/// <param name="step">How many numbers have been counted.</param>
/// <returns><c>true</c> at the last step.</returns>
static bool IsFinished(VisualisationData data, double step) => step >= data.Numbers.Length;

/// <summary>Draws the race while counting, and the full chart once every number is counted.</summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">The numbers and their final frequencies.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How many numbers have been counted, fractional while counting the next.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    if (IsFinished(data, step))
    {
        DrawFullChart(graphics, data.Frequencies, bounds);
    }
    else
    {
        DrawRace(graphics, data.Numbers, bounds, step);
    }
}

/// <summary>Which part's answer, if any, a frequency entry is used in.</summary>
/// <param name="index">The entry's position, most common first.</param>
/// <param name="entryCount">How many entries there are.</param>
/// <returns>1 or 2 for the part that uses it, otherwise 0.</returns>
static int UsedInPart(int index, int entryCount) =>
    index < SelectionSize ? 1 : index >= entryCount - SelectionSize ? 2 : 0;

/// <summary>The bar colour for a part's numbers: 1 or 2, or 0 for neither.</summary>
/// <param name="part">The part.</param>
/// <returns>That part's colour, or the neutral one.</returns>
static Color PartColour(int part) => part switch { 1 => Theme.Part1, 2 => Theme.Part2, _ => Theme.Neutral };

/// <summary>
/// Draws the full frequency chart, most common first, with the numbers used in each part's
/// answer in that part's colour.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="frequencies">The final counts, most common first.</param>
/// <param name="bounds">The area to draw in.</param>
static void DrawFullChart(Graphics graphics, ValueCount[] frequencies, Rectangle bounds)
{
    DrawHeader(graphics, bounds, "Frequencies", $"{frequencies.Length} distinct numbers, most common first");
    var layout = RowLayoutFor(graphics, frequencies.Select(entry => entry.Value), ChartMargin, bounds.Width);
    var maxCount = frequencies[0].Count;
    for (var index = 0; index < frequencies.Length; index++)
    {
        var top = ChartHeaderHeight + index * ChartRowHeight;
        if (!graphics.IsVisible(new RectangleF(0, top, bounds.Width, ChartRowHeight)))
        {
            continue; // Off screen: skip it, so scrolling stays smooth with hundreds of rows.
        }
        var (value, count) = frequencies[index];
        DrawFrequencyRow(graphics, layout, top, value, count, maxCount, UsedInPart(index, frequencies.Length), 1);
    }
}

/// <summary>
/// Draws the counting race at a step: a leaderboard of the most common numbers so far, a panel
/// of the least common, and a ticker of the input sliding past. Rows glide between their
/// rankings before and after the number being counted, so overtaking is smooth.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="numbers">The input, in order.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How many numbers have been counted: less than all of them here.</param>
static void DrawRace(Graphics graphics, int[] numbers, Rectangle bounds, double step)
{
    var counted = Math.Clamp((int)Math.Floor(step), 0, numbers.Length - 1);
    var progress = step - counted;
    var eased = (float)(progress * progress * (3 - 2 * progress));
    var counting = numbers[counted];
    // Rank with the solution's own rule, before and after counting the next number.
    var before = CountFrequencies(numbers[..counted]);
    var after = CountFrequencies(numbers[..(counted + 1)]);
    var rows = InterpolateRows(before, after, eased);
    var maxCount = Lerp(before.Length > 0 ? before[0].Count : 1, after[0].Count, eased);

    DrawHeader(
        graphics, bounds, "Counting",
        $"Processed {counted} of {numbers.Length} · {before.Length} distinct numbers so far");
    var layout = RowLayoutFor(graphics, numbers, ChartMargin + RaceRankWidth, bounds.Width);

    // Sections from the bottom up: the ticker, the least common, then the leaderboard fills the rest.
    var tickerTop = bounds.Height - ChartMargin - TickerHeight;
    var leastTop = tickerTop - RaceSectionGap - RaceLeastCommonRows * ChartRowHeight;
    var leastLabelTop = leastTop - RaceSectionLabelHeight;
    var leaderRows = Math.Max(1, (leastLabelTop - RaceSectionGap - ChartHeaderHeight) / ChartRowHeight);

    var leaderboard = new RectangleF(0, ChartHeaderHeight, bounds.Width, leaderRows * ChartRowHeight);
    DrawRaceRows(
        graphics, layout, leaderboard, rows, maxCount, counting, progress,
        row => row.Rank, rank => rank < SelectionSize ? 1 : 0);

    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString("Least common so far", Theme.Small, mutedBrush, ChartMargin, leastLabelTop + 2);
    var leastCommon = new RectangleF(0, leastTop, bounds.Width, RaceLeastCommonRows * ChartRowHeight);
    // Least common at the bottom: a row's slot counts down from the panel's last row.
    DrawRaceRows(
        graphics, layout, leastCommon, rows, maxCount, counting, progress,
        row => RaceLeastCommonRows - 1 - row.FromEnd, slot => RaceLeastCommonRows - 1 - slot < SelectionSize ? 2 : 0);

    DrawTicker(graphics, new RectangleF(ChartMargin, tickerTop, bounds.Width - ChartMargin * 2, TickerHeight), numbers, step);
}

/// <summary>
/// Blends two rankings: every number counted so far, at a position and count between its
/// place before the next number was counted and after.
/// </summary>
/// <param name="before">The ranking before counting the next number.</param>
/// <param name="after">The ranking after: the same numbers, or one more if it's new.</param>
/// <param name="eased">How far from before to after, 0 to 1.</param>
/// <returns>A row per number, with its blended rank, place from the end, count and opacity.</returns>
static RaceRow[] InterpolateRows(ValueCount[] before, ValueCount[] after, float eased)
{
    var placesBefore = new Dictionary<int, int>(before.Length);
    for (var rank = 0; rank < before.Length; rank++)
    {
        placesBefore[before[rank].Value] = rank;
    }
    var rows = new RaceRow[after.Length];
    for (var rankAfter = 0; rankAfter < after.Length; rankAfter++)
    {
        var (value, countAfter) = after[rankAfter];
        var fromEndAfter = after.Length - 1 - rankAfter;
        // A number seen for the first time fades in at its new place.
        rows[rankAfter] = placesBefore.TryGetValue(value, out var rankBefore)
            ? new RaceRow(
                value,
                Lerp(rankBefore, rankAfter, eased),
                Lerp(before.Length - 1 - rankBefore, fromEndAfter, eased),
                Lerp(before[rankBefore].Count, countAfter, eased),
                1)
            : new RaceRow(value, rankAfter, fromEndAfter, Lerp(0, countAfter, eased), eased);
    }
    return rows;
}

/// <summary>
/// Draws the race rows that fall in a panel, at their slots, with the number being counted
/// flashing and gaining a fading "+1".
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="layout">The row columns.</param>
/// <param name="panel">The panel; rows outside it are clipped.</param>
/// <param name="rows">All the rows.</param>
/// <param name="maxCount">The count that fills a bar.</param>
/// <param name="counting">The number being counted.</param>
/// <param name="progress">How far through counting it, 0 to 1.</param>
/// <param name="slotOf">A row's slot in this panel, fractional while it moves.</param>
/// <param name="partOfSlot">Which part's colour a slot has, or 0.</param>
static void DrawRaceRows(
    Graphics graphics, RowLayout layout, RectangleF panel, RaceRow[] rows, float maxCount,
    int counting, double progress, Func<RaceRow, float> slotOf, Func<int, int> partOfSlot)
{
    var slots = (int)(panel.Height / ChartRowHeight);
    var state = graphics.Save();
    graphics.SetClip(panel, CombineMode.Intersect);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var rightAligned = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
    using var leftAligned = new StringFormat { LineAlignment = StringAlignment.Center };

    foreach (var row in rows)
    {
        var slot = slotOf(row);
        if (slot <= -1 || slot >= slots)
        {
            continue;
        }
        var top = panel.Y + slot * ChartRowHeight;
        if (row.Value == counting)
        {
            using var flash = new SolidBrush(Color.FromArgb((int)(140 * (1 - progress)), Theme.Neutral));
            graphics.FillRectangle(flash, 0, top, panel.Width, ChartRowHeight);
        }
        graphics.DrawString(
            $"#{(int)Math.Round(row.Rank) + 1}", Theme.Small, mutedBrush,
            new RectangleF(ChartMargin, top, RaceRankWidth - 8, ChartRowHeight), rightAligned);
        var barRight = DrawFrequencyRow(
            graphics, layout, top, row.Value, row.Count, maxCount, partOfSlot((int)Math.Round(slot)), row.Opacity);
        if (row.Value == counting)
        {
            // "+1" floats up beside the count and fades out.
            using var plusBrush = new SolidBrush(Color.FromArgb((int)(255 * (1 - progress)), Theme.Text));
            graphics.DrawString(
                "+1", Theme.Small, plusBrush,
                new RectangleF(barRight + ChartCountWidth, top - (float)(progress * 8), 30, ChartRowHeight), leftAligned);
        }
    }
    graphics.Restore(state);
}

/// <summary>
/// Draws a strip of the input as chips sliding past a marker, which sits on the number just
/// counted. Numbers not yet counted are faded.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="row">The strip's area, label included.</param>
/// <param name="numbers">The input, in order.</param>
/// <param name="step">How many numbers have been counted.</param>
static void DrawTicker(Graphics graphics, RectangleF row, int[] numbers, double step)
{
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var countedChip = new SolidBrush(Theme.Neutral);
    using var upcomingChip = new SolidBrush(Theme.Background);
    using var leftAligned = new StringFormat { LineAlignment = StringAlignment.Center };
    using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    graphics.DrawString("Input", Theme.Small, textBrush, new RectangleF(row.X, row.Y, TickerLabelWidth, row.Height), leftAligned);

    var strip = new RectangleF(row.X + TickerLabelWidth, row.Y, row.Width - TickerLabelWidth, row.Height);
    var marker = strip.X + strip.Width / 2;
    var chipHeight = row.Height - 10;
    var chipTop = row.Y + 5;
    var state = graphics.Save();
    graphics.SetClip(strip, CombineMode.Intersect);

    // Number i is counted at step i + 1, and sits under the marker at that moment.
    var reach = (int)(strip.Width / TickerChipSpacing / 2) + 2;
    var first = Math.Max(0, (int)step - reach);
    var last = Math.Min(numbers.Length - 1, (int)step + reach);
    for (var index = first; index <= last; index++)
    {
        var centre = marker + (float)((index + 1 - step) * TickerChipSpacing);
        var isCounted = index + 1 <= step;
        var chip = new RectangleF(centre - TickerChipWidth / 2, chipTop, TickerChipWidth, chipHeight);
        graphics.FillRoundedRectangle(isCounted ? countedChip : upcomingChip, chip, new SizeF(8, 8));
        graphics.DrawString(numbers[index].ToString(), Theme.Small, isCounted ? textBrush : mutedBrush, chip, centred);
    }
    graphics.Restore(state);

    using var markerPen = new Pen(Theme.Text, 1.5f);
    graphics.DrawRoundedRectangle(
        markerPen, new RectangleF(marker - TickerChipWidth / 2 - 3, chipTop - 3, TickerChipWidth + 6, chipHeight + 6), new SizeF(10, 10));
}

/// <summary>Draws a chart's title and description, with a legend for the parts' colours on the right.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="bounds">The chart's area.</param>
/// <param name="title">The chart's title.</param>
/// <param name="description">A line describing it.</param>
static void DrawHeader(Graphics graphics, Rectangle bounds, string title, string description)
{
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString(title, Theme.Heading, textBrush, ChartMargin, ChartMargin);
    graphics.DrawString(description, Theme.Small, mutedBrush, ChartMargin, ChartMargin + 24);
    var legendRight = bounds.Width - ChartMargin;
    foreach (var (part, label) in new[] { (2, "Part 2: least common"), (1, "Part 1: most common") })
    {
        var labelWidth = graphics.MeasureString(label, Theme.Small).Width;
        graphics.DrawString(label, Theme.Small, mutedBrush, legendRight - labelWidth, ChartMargin + 2);
        using var swatch = new SolidBrush(PartColour(part));
        graphics.FillRoundedRectangle(swatch, new RectangleF(legendRight - labelWidth - 14, ChartMargin + 6, 10, 10), new SizeF(4, 4));
        legendRight -= (int)labelWidth + 32;
    }
}

/// <summary>Works out a chart's columns: numbers right-aligned to the widest, then bars.</summary>
/// <param name="graphics">For measuring text.</param>
/// <param name="values">The numbers the chart can show.</param>
/// <param name="left">Where the number column starts.</param>
/// <param name="width">The chart's width.</param>
/// <returns>The columns.</returns>
static RowLayout RowLayoutFor(Graphics graphics, IEnumerable<int> values, float left, int width)
{
    var maxDigits = values.Max(value => value.ToString().Length);
    var valueWidth = graphics.MeasureString(new string('0', maxDigits), Theme.Body).Width;
    var barLeft = left + valueWidth + 8;
    return new RowLayout(left, valueWidth, barLeft, Math.Max(0, width - barLeft - ChartMargin - ChartCountWidth - 30));
}

/// <summary>Draws one chart row: the number, its bar in a part's colour, then its count.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="layout">The columns.</param>
/// <param name="top">The row's top.</param>
/// <param name="value">The number.</param>
/// <param name="count">Its count, fractional while it grows.</param>
/// <param name="maxCount">The count that fills a bar.</param>
/// <param name="part">Which part's colour the bar has, or 0.</param>
/// <param name="opacity">0 to 1, for rows fading in.</param>
/// <returns>Where the bar ends, for drawing beside it.</returns>
static float DrawFrequencyRow(
    Graphics graphics, RowLayout layout, float top, int value, double count, double maxCount, int part, float opacity)
{
    var alpha = (int)(255 * Math.Clamp(opacity, 0, 1));
    using var valueBrush = new SolidBrush(Color.FromArgb(alpha, part == 0 ? Theme.MutedText : Theme.Text));
    using var barBrush = new SolidBrush(Color.FromArgb(alpha, PartColour(part)));
    using var countBrush = new SolidBrush(Color.FromArgb(alpha, Theme.MutedText));
    using var rightAligned = new StringFormat { Alignment = StringAlignment.Far, LineAlignment = StringAlignment.Center };
    using var leftAligned = new StringFormat { LineAlignment = StringAlignment.Center };

    var barWidth = (float)(layout.BarMaxWidth * count / Math.Max(maxCount, 1));
    graphics.DrawString(
        value.ToString(), Theme.Body, valueBrush, new RectangleF(layout.ValueLeft, top, layout.ValueWidth, ChartRowHeight), rightAligned);
    if (barWidth > 0)
    {
        graphics.FillRoundedRectangle(
            barBrush, new RectangleF(layout.BarLeft, top + (ChartRowHeight - ChartBarHeight) / 2f, barWidth, ChartBarHeight), new SizeF(6, 6));
    }
    var barRight = layout.BarLeft + barWidth;
    graphics.DrawString(
        ((int)Math.Round(count)).ToString(), Theme.Small, countBrush,
        new RectangleF(barRight + 6, top, ChartCountWidth, ChartRowHeight), leftAligned);
    return barRight;
}

/// <summary>A value part way from one number to another.</summary>
/// <param name="from">The value at 0.</param>
/// <param name="to">The value at 1.</param>
/// <param name="amount">How far, 0 to 1.</param>
/// <returns>The blended value.</returns>
static float Lerp(float from, float to, float amount) => from + (to - from) * amount;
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
/// <param name="Numbers">The input, in order: the window animates counting it.</param>
record VisualisationData(ValueCount[] Frequencies, int[] Numbers);

#if WINDOWS
/// <summary>A chart's columns, in 96-DPI pixels.</summary>
/// <param name="ValueLeft">Where the number column starts.</param>
/// <param name="ValueWidth">The number column's width; numbers are right-aligned in it.</param>
/// <param name="BarLeft">Where bars start.</param>
/// <param name="BarMaxWidth">A full bar's width.</param>
readonly record struct RowLayout(float ValueLeft, float ValueWidth, float BarLeft, float BarMaxWidth);

/// <summary>A number's row in the race, part way between two rankings.</summary>
/// <param name="Value">The number.</param>
/// <param name="Rank">Its place, most common first (0 is the top), fractional while it moves.</param>
/// <param name="FromEnd">Its place from the least common end (0 is the last), likewise.</param>
/// <param name="Count">Its count, fractional while it grows.</param>
/// <param name="Opacity">1, or less while a newly seen number fades in.</param>
readonly record struct RaceRow(int Value, float Rank, float FromEnd, float Count, float Opacity);
#endif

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
