#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 3
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh 3` from the repository root builds day3/publish/day3.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.

#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 3";

// The map's character for a tree; anything else is empty space.
const char Tree = '#';

// Squares are grouped by tilt for the visualisations: straight ones (0°), then tilted ones in
// bands this many degrees wide, up to 90°.
const int TiltBandDegrees = 10;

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
/// <returns>Both answers, and the map with the squares found on it.</returns>
static Result Solve(string filename, bool debug)
{
    var trees = ParseInput(filename);
    var squares = FindSquares(trees);
    if (debug)
    {
        var treeCount = trees.Cast<bool>().Count(isTree => isTree);
        Console.WriteLine($"Loaded a {trees.GetLength(0)}×{trees.GetLength(1)} map with {treeCount} trees");
    }
    return new Result(SolvePart1(squares), SolvePart2(squares), new VisualisationData(trees, squares));
}

/// <summary>Reads the puzzle input: a map of trees and empty space.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>Indexed [row, column]: <c>true</c> where there's a tree.</returns>
static bool[,] ParseInput(string filename)
{
    var lines = File.ReadAllText(filename).TrimEnd('\n').Split('\n').Select(line => line.TrimEnd('\r')).ToArray();
    var trees = new bool[lines.Length, lines.Max(line => line.Length)];
    for (var row = 0; row < lines.Length; row++)
    {
        for (var column = 0; column < lines[row].Length; column++)
        {
            trees[row, column] = lines[row][column] == Tree;
        }
    }
    return trees;
}

/// <summary>
/// Finds every square, straight or tilted, with a tree at each corner. Only the corners matter:
/// what lies between them doesn't. Every pair of trees is tried as one edge of a square, from p
/// to q; a quarter turn of that edge gives the other two corners. Going round a square, exactly
/// one of its four edges points right (across &gt; 0) and not up (down ≥ 0), so only pairs whose
/// edge points that way are tried, and each square is found once. Its p is then the square's top
/// corner (its top-left one, if straight).
/// </summary>
/// <param name="trees">The map, indexed [row, column].</param>
/// <returns>The squares, ordered by their top corner's row.</returns>
static Square[] FindSquares(bool[,] trees)
{
    var (height, width) = (trees.GetLength(0), trees.GetLength(1));
    bool IsTree(int row, int column) =>
        row >= 0 && row < height && column >= 0 && column < width && trees[row, column];

    // In reading order, so a q that's down from p, or right of it on its row, comes after it.
    var treeList = new List<(int Row, int Column)>();
    for (var row = 0; row < height; row++)
    {
        for (var column = 0; column < width; column++)
        {
            if (trees[row, column])
            {
                treeList.Add((row, column));
            }
        }
    }

    var squares = new List<Square>();
    for (var first = 0; first < treeList.Count; first++)
    {
        var p = treeList[first];
        for (var second = first + 1; second < treeList.Count; second++)
        {
            var q = treeList[second];
            var (down, across) = (q.Row - p.Row, q.Column - p.Column);
            if (across <= 0)
            {
                continue; // Down from p but not right of it: not this square's counted edge.
            }
            // A quarter turn of (down, across) is (across, -down): the edge from q to the third corner.
            if (IsTree(q.Row + across, q.Column - down) && IsTree(p.Row + across, p.Column - down))
            {
                squares.Add(new Square(p.Row, p.Column, down, across));
            }
        }
    }
    return squares.ToArray();
}

/// <summary>Counts the straight squares.</summary>
/// <param name="squares">Every square on the map.</param>
/// <returns>How many are straight, with the range of their sides as the detail.</returns>
static Answer SolvePart1(IReadOnlyCollection<Square> squares)
{
    var straight = squares.Where(square => square.IsStraight).ToList();
    return new(straight.Count.ToString(), DescribeSides(straight));
}

/// <summary>Counts every square, straight or tilted.</summary>
/// <param name="squares">Every square on the map.</param>
/// <returns>How many there are, split into straight and tilted as the detail.</returns>
static Answer SolvePart2(IReadOnlyCollection<Square> squares)
{
    var straight = squares.Count(square => square.IsStraight);
    return new(squares.Count.ToString(), $"{straight} straight + {squares.Count - straight} tilted");
}

/// <summary>Describes the range of some straight squares' sides, such as "Sides 1 to 4".</summary>
/// <param name="straight">The straight squares.</param>
/// <returns>The range, or nothing if there are none.</returns>
static string DescribeSides(IReadOnlyCollection<Square> straight)
{
    if (straight.Count == 0)
    {
        return "";
    }
    var (smallest, largest) = (straight.Min(square => square.Across), straight.Max(square => square.Across));
    return smallest == largest ? $"All side {smallest}" : $"Sides {smallest} to {largest}";
}

/// <summary>Counts squares by tilt band: straight ones first, then each band of tilted ones.</summary>
/// <param name="squares">The squares.</param>
/// <returns>Indexed by <see cref="TiltBand"/>: how many squares fall in each.</returns>
static int[] CountByTilt(IEnumerable<Square> squares)
{
    var counts = new int[1 + 90 / TiltBandDegrees];
    foreach (var square in squares)
    {
        counts[TiltBand(square)]++;
    }
    return counts;
}

/// <summary>A square's tilt band: 0 if straight, else 1 for 0–10°, 2 for 10–20° and so on.</summary>
/// <param name="square">The square.</param>
/// <returns>The band.</returns>
static int TiltBand(Square square) =>
    square.IsStraight ? 0 : 1 + (int)(square.TiltDegrees / TiltBandDegrees);

/// <summary>Describes a tilt band, such as "straight" or "10–20°".</summary>
/// <param name="band">The band, as from <see cref="TiltBand"/>.</param>
/// <returns>Its label.</returns>
static string TiltBandLabel(int band) =>
    band == 0 ? "straight" : $"{(band - 1) * TiltBandDegrees}–{band * TiltBandDegrees}°";

#if !WINDOWS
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
/// Prints how many squares there are by tilt: straight (part 1's) first, then 10° bands of
/// tilted ones (all together, part 2's), as a bar chart scaled so the longest bar is
/// <c>ConsoleBarWidth</c>.
/// </summary>
/// <param name="data">The map and its squares.</param>
static void PrintVisualisation(VisualisationData data)
{
    var byTilt = CountByTilt(data.Squares);
    var maxCount = Math.Max(1, byTilt.Max());
    var labelWidth = Enumerable.Range(0, byTilt.Length).Max(band => TiltBandLabel(band).Length);
    Console.WriteLine("Squares by tilt: straight ones are part 1's; all of them are part 2's");
    for (var band = 0; band < byTilt.Length; band++)
    {
        // Round up, so a band with any squares always shows at least one block.
        var barLength = (byTilt[band] * ConsoleBarWidth + maxCount - 1) / maxCount;
        Console.WriteLine($"{TiltBandLabel(band).PadRight(labelWidth)} │{new string('█', barLength)} {byTilt[band]}");
    }
    Console.WriteLine();
}
#endif

#if WINDOWS
// Layout of the map, in 96-DPI pixels.
const int MapMargin = 20;
const int MapHeaderHeight = 64;
const int MapMinHeight = 440;
const int SidebarWidth = 230;
const int SidebarLineHeight = 19;
const float SidebarBarWidth = 90;
// How long, in rows of scanning, a newly found square stays bold before fading.
const double PopRows = 1.5;
// How opaque a square is once it has faded, so thousands of them build up a pattern.
const int FadedAlpha = 40;

/// <summary>The scan animates one map row per step.</summary>
/// <param name="data">The map and its squares.</param>
/// <returns>The map's height.</returns>
static int AnimationSteps(VisualisationData data) => data.Trees.GetLength(0);

/// <summary>
/// The answers once the scan has passed some rows, from the squares whose top corner is above it,
/// using the solution's own parts.
/// </summary>
/// <param name="data">The map and its squares.</param>
/// <param name="step">How many rows have been scanned.</param>
/// <returns>The straight squares and all squares found so far.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var found = FoundBy(data.Squares, step);
    return (SolvePart1(found), SolvePart2(found));
}

/// <summary>The squares the scan has found: those whose top corner is in a scanned row.</summary>
/// <param name="squares">Every square, ordered by row.</param>
/// <param name="step">How many rows have been scanned, possibly fractional.</param>
/// <returns>The squares found so far.</returns>
static List<Square> FoundBy(Square[] squares, double step) =>
    squares.TakeWhile(square => square.Row < step).ToList();

/// <summary>The map fits the window, unless the window is too small for it.</summary>
/// <param name="data">The map and its squares.</param>
/// <param name="available">The visible area, in 96-DPI pixels.</param>
/// <param name="step">Unused: the layout is the same throughout.</param>
/// <returns>The height to draw in, in 96-DPI pixels.</returns>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, MapMinHeight);

/// <summary>
/// Draws the scan: the map's trees, a scan line sweeping down a row per step, and each square
/// outlined as the scan passes its top corner (straight in part 1's colour, tilted in part 2's),
/// bold at first, then faded, with a sidebar of what's been found.
/// </summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">The map and its squares.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How many rows have been scanned, fractional while scanning the next.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    var (height, width) = (data.Trees.GetLength(0), data.Trees.GetLength(1));
    var found = FoundBy(data.Squares, step);

    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString("Scanning for squares", Theme.Heading, textBrush, MapMargin, MapMargin);
    graphics.DrawString(
        "Squares with a tree at each corner, found from their top corner as the scan passes",
        Theme.Small, mutedBrush, MapMargin, MapMargin + 22);

    // The map: square cells, as big as fit beside the sidebar.
    var mapSpace = Math.Min(bounds.Width - MapMargin * 3 - SidebarWidth, bounds.Height - MapHeaderHeight - MapMargin);
    var cell = Math.Max(1f, mapSpace / (float)Math.Max(height, width));
    var map = new RectangleF(MapMargin, MapHeaderHeight, cell * width, cell * height);

    using var mapBackground = new SolidBrush(Theme.Background);
    graphics.FillRectangle(mapBackground, map);
    DrawTrees(graphics, data.Trees, map, cell, step);
    DrawSquares(graphics, found, map, cell, step);
    DrawScanLine(graphics, map, cell, height, step);
    using var borderPen = new Pen(Theme.Border);
    graphics.DrawRectangle(borderPen, map.X, map.Y, map.Width, map.Height);

    DrawSidebar(graphics, new PointF(map.Right + MapMargin * 2, MapHeaderHeight), found, Math.Min((int)step, height), height);
}

/// <summary>Draws the trees as dots: bright where the scan has passed, faded where it hasn't.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="trees">The map, indexed [row, column].</param>
/// <param name="map">The map's area.</param>
/// <param name="cell">A cell's size.</param>
/// <param name="step">How many rows have been scanned.</param>
static void DrawTrees(Graphics graphics, bool[,] trees, RectangleF map, float cell, double step)
{
    var treeColour = Color.FromArgb(0x2E, 0x7D, 0x32);
    using var scanned = new SolidBrush(treeColour);
    using var unscanned = new SolidBrush(Color.FromArgb(70, treeColour));
    var dot = Math.Max(1.5f, cell * 0.6f);
    for (var row = 0; row < trees.GetLength(0); row++)
    {
        var brush = row < step ? scanned : unscanned;
        for (var column = 0; column < trees.GetLength(1); column++)
        {
            if (trees[row, column])
            {
                graphics.FillEllipse(
                    brush, map.X + (column + 0.5f) * cell - dot / 2, map.Y + (row + 0.5f) * cell - dot / 2, dot, dot);
            }
        }
    }
}

/// <summary>
/// Outlines the squares found, corner to corner: straight ones in part 1's colour, tilted ones
/// in part 2's. Older ones are faint (and drawn without smoothing, as there can be thousands);
/// ones the scan has only just found are drawn bold on top.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="found">The squares found so far.</param>
/// <param name="map">The map's area.</param>
/// <param name="cell">A cell's size.</param>
/// <param name="step">How many rows have been scanned.</param>
static void DrawSquares(Graphics graphics, List<Square> found, RectangleF map, float cell, double step)
{
    PointF[] Outline(Square square) =>
        square.Corners().Select(corner => new PointF(map.X + (corner.Column + 0.5f) * cell, map.Y + (corner.Row + 0.5f) * cell)).ToArray();
    var lineWidth = Math.Clamp(cell * 0.3f, 1.2f, 3f);

    var smoothing = graphics.SmoothingMode;
    graphics.SmoothingMode = SmoothingMode.HighSpeed;
    using (var fadedStraight = new Pen(Color.FromArgb(FadedAlpha, Theme.Part1), 1))
    using (var fadedTilted = new Pen(Color.FromArgb(FadedAlpha, Theme.Part2), 1))
    {
        foreach (var square in found.Where(square => step - square.Row >= PopRows))
        {
            graphics.DrawPolygon(square.IsStraight ? fadedStraight : fadedTilted, Outline(square));
        }
    }
    graphics.SmoothingMode = smoothing;

    foreach (var square in found.Where(square => step - square.Row < PopRows))
    {
        // Rows since the scan passed its top corner: from bold, fading towards the faint look.
        var pop = (float)(1 - (step - square.Row) / PopRows);
        var colour = square.IsStraight ? Theme.Part1 : Theme.Part2;
        using var pen = new Pen(Color.FromArgb(FadedAlpha + (int)((255 - FadedAlpha) * pop), colour), 1 + lineWidth * pop);
        graphics.DrawPolygon(pen, Outline(square));
    }
}

/// <summary>Draws the scan line at the scanned rows' edge, with a soft band just behind it.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="map">The map's area.</param>
/// <param name="cell">A cell's size.</param>
/// <param name="height">The map's height in rows.</param>
/// <param name="step">How many rows have been scanned.</param>
static void DrawScanLine(Graphics graphics, RectangleF map, float cell, int height, double step)
{
    if (step >= height)
    {
        return;
    }
    var y = map.Y + (float)step * cell;
    var bandHeight = Math.Min(Math.Max(cell * 3, 12), y - map.Y);
    if (bandHeight > 0)
    {
        var band = new RectangleF(map.X, y - bandHeight, map.Width, bandHeight);
        using var fade = new LinearGradientBrush(
            new PointF(0, band.Top - 1), new PointF(0, band.Bottom + 1), Color.FromArgb(0, Theme.Text), Color.FromArgb(40, Theme.Text));
        graphics.FillRectangle(fade, band);
    }
    using var linePen = new Pen(Theme.Text, 1.5f);
    graphics.DrawLine(linePen, map.X, y, map.Right, y);
}

/// <summary>
/// Draws the sidebar: the squares found so far, split into straight and tilted, the scan's
/// progress, and a small bar chart of them by tilt.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="origin">The sidebar's top left.</param>
/// <param name="found">The squares found so far.</param>
/// <param name="rowsScanned">How many whole rows have been scanned.</param>
/// <param name="height">The map's height in rows.</param>
static void DrawSidebar(Graphics graphics, PointF origin, List<Square> found, int rowsScanned, int height)
{
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var straightBrush = new SolidBrush(Theme.Part1);
    using var tiltedBrush = new SolidBrush(Theme.Part2);
    var (x, y) = (origin.X, origin.Y);
    var byTilt = CountByTilt(found);

    graphics.DrawString("Squares found", Theme.Small, mutedBrush, x, y);
    graphics.DrawString(found.Count.ToString(), Theme.Answer, textBrush, x - 2, y + 16);
    graphics.DrawString($"Row {rowsScanned} of {height} scanned", Theme.Small, mutedBrush, x, y + 62);

    y += 92;
    foreach (var (brush, label, count) in new[]
        { (straightBrush, "straight (part 1)", byTilt[0]), (tiltedBrush, "tilted", found.Count - byTilt[0]) })
    {
        graphics.FillRoundedRectangle(brush, new RectangleF(x, y + 3, 12, 12), new SizeF(4, 4));
        graphics.DrawString(label, Theme.Small, textBrush, x + 18, y);
        graphics.DrawString(count.ToString(), Theme.Small, mutedBrush, x + 130, y);
        y += SidebarLineHeight;
    }

    // By tilt: a row per band with a bar scaled to the biggest band so far.
    y += 16;
    graphics.DrawString("By tilt", Theme.Small, mutedBrush, x, y);
    y += SidebarLineHeight + 2;
    var maxCount = Math.Max(1, byTilt.Max());
    for (var band = 0; band < byTilt.Length; band++)
    {
        graphics.DrawString(TiltBandLabel(band), Theme.Small, textBrush, x, y);
        var barWidth = SidebarBarWidth * byTilt[band] / maxCount;
        if (byTilt[band] > 0)
        {
            graphics.FillRoundedRectangle(
                band == 0 ? straightBrush : tiltedBrush, new RectangleF(x + 64, y + 4, Math.Max(barWidth, 3), 11), new SizeF(4, 4));
        }
        graphics.DrawString(byTilt[band].ToString(), Theme.Small, mutedBrush, x + 64 + barWidth + 6, y);
        y += SidebarLineHeight;
    }
}
#endif

/// <summary>
/// A square with a tree at each corner, given by one corner and the edge from it to the next:
/// going round, the corners are p, p + edge, then each a quarter turn of the edge on.
/// </summary>
/// <param name="Row">The top corner's row.</param>
/// <param name="Column">The top corner's column.</param>
/// <param name="Down">The edge's rows down to the next corner: 0 for a straight square.</param>
/// <param name="Across">The edge's columns right to the next corner: always at least 1.</param>
readonly record struct Square(int Row, int Column, int Down, int Across)
{
    /// <summary>Whether its sides run along the rows and columns.</summary>
    public bool IsStraight => Down == 0;

    /// <summary>How far it's turned from straight, in degrees: 0 to under 90.</summary>
    public double TiltDegrees => Math.Atan2(Down, Across) * 180 / Math.PI;

    /// <summary>Its four corners, going round.</summary>
    /// <returns>Each corner's row and column.</returns>
    public (int Row, int Column)[] Corners() =>
    [
        (Row, Column),
        (Row + Down, Column + Across),
        (Row + Down + Across, Column + Across - Down),
        (Row + Across, Column - Down),
    ];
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
/// <param name="Trees">The map, indexed [row, column]: <c>true</c> where there's a tree.</param>
/// <param name="Squares">Every square, ordered by its top corner's row.</param>
record VisualisationData(bool[,] Trees, Square[] Squares);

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
