#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 4
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh 4` from the repository root builds day4/publish/day4.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.

#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 4";

// Matches any letter, in a line or in a unit where no letter has been pinned down.
const char Wildcard = '?';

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
/// <returns>Both answers, with each line's shortest unit and the whole input's.</returns>
static Result Solve(string filename, bool debug)
{
    var lines = ParseInput(filename);
    if (debug)
    {
        Console.WriteLine($"Loaded {lines.Length} lines of {lines.Min(line => line.Length)} to {lines.Max(line => line.Length)} characters");
    }
    var units = lines.Select(ShortestUnit).ToArray();
    // Part 2 treats the whole input as one long line, with the line breaks stripped.
    var whole = ShortestUnit(string.Concat(lines));
    return new Result(SolvePart1(units), SolvePart2(whole), new VisualisationData(units, whole));
}

/// <summary>Reads the puzzle input: one line of letters and wildcards per line.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The lines, without line endings.</returns>
static string[] ParseInput(string filename) =>
    File.ReadAllText(filename).TrimEnd('\n').Split('\n').Select(line => line.TrimEnd('\r')).ToArray();

/// <summary>
/// Finds a line's shortest repeating unit: the smallest size the line folds into with no clash.
/// There always is one, as at the line's own length every character has its own spot.
/// </summary>
/// <param name="line">The line.</param>
/// <returns>The line with its shortest unit.</returns>
static LineUnit ShortestUnit(string line)
{
    var size = 1;
    // Most sizes clash within a few characters, so stop each try at its first clash.
    while (FoldLine(line, size, stopAtClash: true).Clashes.Contains(true))
    {
        size++;
    }
    return new LineUnit(line, new string(FoldLine(line, size).Unit));
}

/// <summary>
/// Lays a line against a repeating unit of some size: character i lands on spot i mod size.
/// Each letter pins down its spot; a wildcard pins down nothing. The line needn't be a whole
/// number of repeats, as letters past the end of a repeat are just discarded.
/// </summary>
/// <param name="line">The line.</param>
/// <param name="size">The unit's size, at least 1.</param>
/// <param name="stopAtClash">Whether to stop at the first clash, when only whether there is one matters.</param>
/// <returns>
/// The unit, with each spot's letter (or a wildcard where nothing pinned it down), and which
/// spots clash: where different letters landed on the same spot. If stopped at a clash, both
/// are only as far as it.
/// </returns>
static (char[] Unit, bool[] Clashes) FoldLine(string line, int size, bool stopAtClash = false)
{
    var unit = Enumerable.Repeat(Wildcard, size).ToArray();
    var clashes = new bool[size];
    for (var position = 0; position < line.Length; position++)
    {
        var (spot, letter) = (position % size, line[position]);
        if (letter == Wildcard)
        {
            continue;
        }
        if (unit[spot] == Wildcard)
        {
            unit[spot] = letter;
        }
        else if (unit[spot] != letter)
        {
            clashes[spot] = true;
            if (stopAtClash)
            {
                break;
            }
        }
    }
    return (unit, clashes);
}

/// <summary>Adds up the sizes of every line's shortest unit.</summary>
/// <param name="units">Each line with its shortest unit.</param>
/// <returns>The total, with the number of lines as the detail.</returns>
static Answer SolvePart1(IReadOnlyCollection<LineUnit> units) =>
    new(units.Sum(unit => (long)unit.Size).ToString(), Quantity(units.Count, "line"));

/// <summary>The size of the whole input's shortest unit, as one line.</summary>
/// <param name="whole">The whole input joined into one line, with its shortest unit.</param>
/// <returns>The unit's size, with the joined length as the detail.</returns>
static Answer SolvePart2(LineUnit whole) =>
    new(whole.Size.ToString(), $"{whole.Line.Length} characters joined");

/// <summary>Counts lines by the size of their shortest unit.</summary>
/// <param name="units">Each line with its shortest unit.</param>
/// <param name="largestSize">The largest size to count up to.</param>
/// <returns>Indexed by size - 1: how many lines have a unit of that size.</returns>
static int[] CountBySize(IEnumerable<LineUnit> units, int largestSize)
{
    var counts = new int[largestSize];
    foreach (var unit in units)
    {
        counts[unit.Size - 1]++;
    }
    return counts;
}

/// <summary>Describes a quantity, such as "1 line" or "6 lines".</summary>
/// <param name="count">How many.</param>
/// <param name="noun">What is counted, in the singular.</param>
/// <returns>The count with the noun, plural unless the count is 1.</returns>
static string Quantity(long count, string noun) => count == 1 ? $"1 {noun}" : $"{count} {noun}s";

#if !WINDOWS
// How many lines the console lists before summarising the rest.
const int ConsoleListedLines = 12;
// How much of the whole input's unit the console shows.
const int ConsolePreviewLength = 60;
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
/// Prints the first lines with their shortest units, then a chart of how many lines have each
/// unit size, scaled so the longest bar is <c>ConsoleBarWidth</c>, then the whole input's unit.
/// </summary>
/// <param name="data">Each line's shortest unit, and the whole input's.</param>
static void PrintVisualisation(VisualisationData data)
{
    var units = data.Units;
    var lineWidth = units.Max(unit => unit.Line.Length);
    foreach (var unit in units.Take(ConsoleListedLines))
    {
        Console.WriteLine($"{unit.Line.PadRight(lineWidth)} → {unit.Unit.PadRight(lineWidth)} {unit.Size}");
    }
    if (units.Length > ConsoleListedLines)
    {
        Console.WriteLine($"… and {Quantity(units.Length - ConsoleListedLines, "more line")}");
    }
    Console.WriteLine();

    var bySize = CountBySize(units, units.Max(unit => unit.Size));
    var maxCount = Math.Max(1, bySize.Max());
    Console.WriteLine("Lines by unit size");
    for (var index = 0; index < bySize.Length; index++)
    {
        // Round up, so a size with any lines always shows at least one block.
        var barLength = (bySize[index] * ConsoleBarWidth + maxCount - 1) / maxCount;
        Console.WriteLine($"size {index + 1} │{new string('█', barLength)} {bySize[index]}");
    }
    Console.WriteLine();

    var whole = data.Whole;
    var preview = whole.Size <= ConsolePreviewLength ? whole.Unit : whole.Unit[..ConsolePreviewLength] + "…";
    Console.WriteLine($"Whole input as one line: {whole.Line.Length} characters, shortest unit of size {whole.Size}");
    Console.WriteLine($"  {preview}");
    Console.WriteLine();
}
#endif

#if WINDOWS
// Layout, in 96-DPI pixels.
const int FoldMargin = 20;
const int FoldMinHeight = 500;
const float LineTileSize = 30;
const float FoldGap = 22;
const float MaxFoldTile = 24;
const float MinFoldTile = 8;
const int RecentLines = 10;
const float BottomSectionHeight = 210;
// The part of each step spent showing tries; the rest lights up the unit that worked.
const double TryingShare = 0.8;
const float StripHeight = 30;

/// <summary>
/// The window animates in two phases: part 1, one line per step, showing each size tried on
/// it; then part 2, one size per step, tried on the whole input as one line.
/// </summary>
/// <param name="data">Each line's shortest unit, and the whole input's.</param>
/// <returns>The number of lines plus the sizes tried on the whole input.</returns>
static int AnimationSteps(VisualisationData data) => data.Units.Length + data.Whole.Size;

/// <summary>
/// The answers so far: during part 1's phase, the sizes of the lines done added up; part 2 has
/// no answer until its size is found, so it shows the size being tried.
/// </summary>
/// <param name="data">Each line's shortest unit, and the whole input's.</param>
/// <param name="step">How many steps have been done.</param>
/// <returns>Both answers so far.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var lines = data.Units.Length;
    var part2 = step < lines ? new Answer("—") : new Answer("—", $"Trying size {SizeTried(data, step)}");
    return (SolvePart1(data.Units[..Math.Min(step, lines)]), part2);
}

/// <summary>The size being tried on the whole input during part 2's phase.</summary>
/// <param name="data">Each line's shortest unit, and the whole input's.</param>
/// <param name="step">The animation step: part 2's phase starts after the lines.</param>
/// <returns>The size: 1 at the phase's start, up to the shortest unit's size.</returns>
static int SizeTried(VisualisationData data, double step) =>
    Math.Clamp((int)Math.Floor(step - data.Units.Length) + 1, 1, data.Whole.Size);

/// <summary>The view fits the window, unless the window is too small for it.</summary>
/// <param name="data">Each line with its shortest unit.</param>
/// <param name="available">The visible area, in 96-DPI pixels.</param>
/// <param name="step">Unused: the layout is the same throughout.</param>
/// <returns>The height to draw in, in 96-DPI pixels.</returns>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, FoldMinHeight);

/// <summary>Draws part 1's phase while there are lines left, then part 2's.</summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">Each line's shortest unit, and the whole input's.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How many steps have been done, fractional while doing the next.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    if (step < data.Units.Length)
    {
        DrawLinePhase(graphics, data.Units, bounds, step);
    }
    else
    {
        DrawWholePhase(graphics, data.Whole, SizeTried(data, step), bounds);
    }
}

/// <summary>
/// Draws part 1's phase: the line being worked on, its folds into each size tried (clashing
/// spots in red, the first that works outlined with its unit), and below, the recent lines and
/// a chart of unit sizes so far.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="units">Each line with its shortest unit.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How many lines have been done, fractional while doing the next.</param>
static void DrawLinePhase(Graphics graphics, LineUnit[] units, Rectangle bounds, double step)
{
    var current = (int)Math.Floor(step);
    var progress = step - current;
    var done = current;
    var unit = units[current];

    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString($"Line {current + 1} of {units.Length}", Theme.Heading, textBrush, FoldMargin, FoldMargin);
    graphics.DrawString(
        "Folding it into rows of each size in turn: a red column is a clash. The first size with none is the unit.",
        Theme.Small, mutedBrush, FoldMargin, FoldMargin + 22);

    // The line itself, as big tiles.
    for (var position = 0; position < unit.Line.Length; position++)
    {
        DrawTile(graphics, unit.Line[position], new RectangleF(FoldMargin + position * (LineTileSize + 4), 66, LineTileSize, LineTileSize));
    }

    // The folds tried so far, left to right: sizes 1 up to the unit's, the last held back until
    // its moment so the reveal ends on it.
    var shownTries = Math.Min(unit.Size, 1 + (int)(progress / TryingShare * unit.Size));
    var success = Math.Clamp((progress - TryingShare) / (1 - TryingShare), 0, 1);
    var foldsTop = 66 + LineTileSize + 22;
    var tileSlots = unit.Size * (unit.Size + 1) / 2f;
    var tile = Math.Clamp((bounds.Width - FoldMargin * 2 - (unit.Size - 1) * FoldGap) / tileSlots, MinFoldTile, MaxFoldTile);
    var x = (float)FoldMargin;
    for (var size = 1; size <= shownTries; size++)
    {
        var worked = size == unit.Size;
        DrawFold(graphics, unit.Line, size, new PointF(x, foldsTop), tile, worked ? (float)success : 0);
        x += size * tile + FoldGap;
    }

    // Below: the recent lines on the left, sizes so far on the right.
    var bottomTop = bounds.Height - FoldMargin - BottomSectionHeight;
    DrawRecentLines(graphics, units, done, new PointF(FoldMargin, bottomTop));
    DrawSizeChart(graphics, units, done, new RectangleF(bounds.Width / 2f, bottomTop, bounds.Width / 2f - FoldMargin, BottomSectionHeight));
}

/// <summary>
/// Draws part 2's phase: the whole input folded at the size being tried. A strip shows the unit
/// (each spot in its letter's colour, red where letters clash), and below it the whole fold as a
/// picture, a pixel per character: noise at a wrong size, clean columns at the right one.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="whole">The whole input as one line, with its shortest unit.</param>
/// <param name="size">The size being tried.</param>
/// <param name="bounds">The area to draw in.</param>
static void DrawWholePhase(Graphics graphics, LineUnit whole, int size, Rectangle bounds)
{
    var (unit, clashes) = FoldLine(whole.Line, size);
    var clashCount = clashes.Count(clash => clash);
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var foundBrush = new SolidBrush(Theme.Part2);
    graphics.DrawString($"The whole input as one line: {whole.Line.Length} characters", Theme.Heading, textBrush, FoldMargin, FoldMargin);
    graphics.DrawString(
        clashCount == 0
            ? $"Size {size}: no clashes. This is the shortest unit."
            : $"Trying size {size}: {Quantity(clashCount, "clashing spot")}",
        Theme.Small, clashCount == 0 ? foundBrush : mutedBrush, FoldMargin, FoldMargin + 22);

    // The unit strip: a cell per spot, sharing the width.
    var width = bounds.Width - FoldMargin * 2f;
    var stripTop = 70f;
    var cell = width / size;
    graphics.DrawString("Unit", Theme.Small, mutedBrush, FoldMargin, stripTop - 18);
    using (var clashBrush = new SolidBrush(Color.FromArgb(0xE5, 0x39, 0x35)))
    {
        for (var spot = 0; spot < size; spot++)
        {
            using var brush = new SolidBrush(SpotColour(unit[spot]));
            // A little overlap, so thin cells leave no gaps.
            graphics.FillRectangle(clashes[spot] ? clashBrush : brush, FoldMargin + spot * cell, stripTop, cell + 0.6f, StripHeight);
        }
    }
    if (clashCount == 0)
    {
        using var outline = new Pen(Theme.Part2, 2);
        graphics.DrawRectangle(outline, FoldMargin - 3, stripTop - 3, width + 6, StripHeight + 6);
    }

    // The fold as a picture: a pixel per character, rows of the size, stretched to fit.
    var foldTop = stripTop + StripHeight + 34;
    graphics.DrawString($"Folded into rows of {size}", Theme.Small, mutedBrush, FoldMargin, foldTop - 18);
    var rows = (whole.Line.Length + size - 1) / size;
    using var picture = new Bitmap(size, rows, System.Drawing.Imaging.PixelFormat.Format32bppArgb);
    var pixels = new int[size * rows];
    Array.Fill(pixels, Theme.Surface.ToArgb());
    for (var position = 0; position < whole.Line.Length; position++)
    {
        pixels[position] = SpotColour(whole.Line[position]).ToArgb();
    }
    var bits = picture.LockBits(
        new Rectangle(0, 0, size, rows), System.Drawing.Imaging.ImageLockMode.WriteOnly, picture.PixelFormat);
    for (var row = 0; row < rows; row++)
    {
        // Rows in a bitmap's memory can be padded, so copy each row to its own start.
        System.Runtime.InteropServices.Marshal.Copy(pixels, row * size, bits.Scan0 + row * bits.Stride, size);
    }
    picture.UnlockBits(bits);
    var interpolation = graphics.InterpolationMode;
    var pixelOffset = graphics.PixelOffsetMode;
    graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
    graphics.PixelOffsetMode = PixelOffsetMode.Half;
    graphics.DrawImage(picture, new RectangleF(FoldMargin, foldTop, width, bounds.Height - foldTop - FoldMargin));
    graphics.InterpolationMode = interpolation;
    graphics.PixelOffsetMode = pixelOffset;
}

/// <summary>A unit spot's or character's colour: its letter's, or pale for a wildcard.</summary>
/// <param name="character">The letter or wildcard.</param>
/// <returns>Its colour.</returns>
static Color SpotColour(char character) =>
    character == Wildcard ? Color.FromArgb(0xE5, 0xE7, 0xEB) : LetterColour(character);

/// <summary>
/// Draws a line folded into rows of a size: each column is a spot in the unit, red where
/// different letters clash in it. If this is the size that worked, it's outlined, with its
/// unit beneath, fading in.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="line">The line.</param>
/// <param name="size">The unit size being tried.</param>
/// <param name="origin">The fold's top left, for its label.</param>
/// <param name="tile">A tile's size.</param>
/// <param name="success">0, or how far the size that worked has lit up, up to 1.</param>
static void DrawFold(Graphics graphics, string line, int size, PointF origin, float tile, float success)
{
    var (unit, clashes) = FoldLine(line, size);
    var clashed = clashes.Contains(true);
    var rows = (line.Length + size - 1) / size;
    var top = origin.Y + 20;
    var width = size * tile;
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var clashBrush = new SolidBrush(Color.FromArgb(0xE5, 0x39, 0x35));
    graphics.DrawString(clashed ? $"{size} ✗" : $"{size} ✓", Theme.Small, clashed ? clashBrush : mutedBrush, origin.X, origin.Y);

    using var clashColumn = new SolidBrush(Color.FromArgb(60, 0xE5, 0x39, 0x35));
    for (var spot = 0; spot < size; spot++)
    {
        if (clashes[spot])
        {
            graphics.FillRectangle(clashColumn, origin.X + spot * tile - 1, top - 1, tile + 2, rows * tile + 2);
        }
    }
    for (var position = 0; position < line.Length; position++)
    {
        var (row, spot) = (position / size, position % size);
        DrawTile(graphics, line[position], new RectangleF(origin.X + spot * tile + 1, top + row * tile + 1, tile - 2, tile - 2));
    }

    if (success > 0)
    {
        var alpha = (int)(255 * success);
        using var outline = new Pen(Color.FromArgb(alpha, Theme.Part1), 2);
        graphics.DrawRoundedRectangle(outline, new RectangleF(origin.X - 4, top - 4, width + 8, rows * tile + 8), new SizeF(8, 8));
        using var unitBrush = new SolidBrush(Color.FromArgb(alpha, Theme.Part1));
        graphics.DrawString("unit", Theme.Small, unitBrush, origin.X - 2, top + rows * tile + 8);
        for (var spot = 0; spot < size; spot++)
        {
            DrawTile(graphics, unit[spot], new RectangleF(origin.X + spot * tile + 1, top + rows * tile + 26, tile - 2, tile - 2), alpha);
        }
    }
}

/// <summary>Draws one character as a rounded tile: a track letter in its colour, a wildcard pale.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="character">The character.</param>
/// <param name="area">The tile.</param>
/// <param name="alpha">Its opacity, 0 to 255.</param>
static void DrawTile(Graphics graphics, char character, RectangleF area, int alpha = 255)
{
    var isWildcard = character == Wildcard;
    var fill = isWildcard ? Theme.Background : LetterColour(character);
    using var fillBrush = new SolidBrush(Color.FromArgb(alpha, fill));
    graphics.FillRoundedRectangle(fillBrush, area, new SizeF(area.Width / 3, area.Width / 3));
    if (area.Width < 12)
    {
        return; // Too small to letter.
    }
    var lightText = !isWildcard && character != 'y';
    using var letterBrush = new SolidBrush(Color.FromArgb(alpha, isWildcard ? Theme.MutedText : lightText ? Color.White : Theme.Text));
    using var font = new Font("Segoe UI Semibold", area.Height * 0.55f, GraphicsUnit.Pixel);
    using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    graphics.DrawString(character.ToString(), font, letterBrush, area, centred);
}

/// <summary>The colour a letter stands for: r, o, y, g, b, v as the rainbow, others grey.</summary>
/// <param name="letter">The letter.</param>
/// <returns>Its colour.</returns>
static Color LetterColour(char letter) => letter switch
{
    'r' => Color.FromArgb(0xE5, 0x39, 0x35),
    'o' => Color.FromArgb(0xFB, 0x8C, 0x00),
    'y' => Color.FromArgb(0xFD, 0xD8, 0x35),
    'g' => Color.FromArgb(0x43, 0xA0, 0x47),
    'b' => Color.FromArgb(0x1E, 0x88, 0xE5),
    'v' => Color.FromArgb(0x8E, 0x24, 0xAA),
    _ => Theme.Neutral,
};

/// <summary>Lists the most recently finished lines, newest first, each with its unit and size.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="units">Each line with its shortest unit.</param>
/// <param name="done">How many lines are finished.</param>
/// <param name="origin">The list's top left.</param>
static void DrawRecentLines(Graphics graphics, LineUnit[] units, int done, PointF origin)
{
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var unitBrush = new SolidBrush(Theme.Part1);
    using var mono = new Font("Consolas", 13, GraphicsUnit.Pixel);
    graphics.DrawString("Recent lines", Theme.Small, mutedBrush, origin.X, origin.Y);
    var y = origin.Y + 22;
    for (var index = done - 1; index >= Math.Max(0, done - RecentLines); index--)
    {
        var unit = units[index];
        graphics.DrawString(unit.Line, mono, textBrush, origin.X, y);
        graphics.DrawString("→", Theme.Small, mutedBrush, origin.X + 80, y);
        graphics.DrawString(unit.Unit, mono, unitBrush, origin.X + 100, y);
        graphics.DrawString(unit.Size.ToString(), Theme.Small, mutedBrush, origin.X + 180, y);
        y += 18;
    }
}

/// <summary>Charts how many finished lines have each unit size.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="units">Each line with its shortest unit.</param>
/// <param name="done">How many lines are finished.</param>
/// <param name="area">The chart's area.</param>
static void DrawSizeChart(Graphics graphics, LineUnit[] units, int done, RectangleF area)
{
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var barBrush = new SolidBrush(Theme.Part1);
    graphics.DrawString("Lines by unit size", Theme.Small, mutedBrush, area.X, area.Y);

    var bySize = CountBySize(units[..done], units.Max(unit => unit.Size));
    var maxCount = Math.Max(1, bySize.Max());
    var rowHeight = Math.Min(22f, (area.Height - 22) / bySize.Length);
    var barLeft = area.X + 52;
    var barMaxWidth = Math.Max(0, area.Right - barLeft - 50);
    for (var index = 0; index < bySize.Length; index++)
    {
        var y = area.Y + 22 + index * rowHeight;
        graphics.DrawString($"size {index + 1}", Theme.Small, textBrush, area.X, y);
        var barWidth = barMaxWidth * bySize[index] / maxCount;
        if (bySize[index] > 0)
        {
            graphics.FillRoundedRectangle(barBrush, new RectangleF(barLeft, y + 3, Math.Max(barWidth, 3), rowHeight - 8), new SizeF(4, 4));
        }
        graphics.DrawString(bySize[index].ToString(), Theme.Small, mutedBrush, barLeft + barWidth + 6, y);
    }
}
#endif

/// <summary>A line and its shortest repeating unit.</summary>
/// <param name="Line">The line.</param>
/// <param name="Unit">Its shortest unit, with a wildcard at any spot no letter pinned down.</param>
readonly record struct LineUnit(string Line, string Unit)
{
    /// <summary>The unit's size.</summary>
    public int Size => Unit.Length;
}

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
/// <param name="Units">Each line with its shortest unit, in input order.</param>
/// <param name="Whole">The whole input joined into one line, with its shortest unit.</param>
record VisualisationData(LineUnit[] Units, LineUnit Whole);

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
