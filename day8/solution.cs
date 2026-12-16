#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 8
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh 8` from the repository root builds day8/publish/day8.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.
//
// A seed string grows a pass at a time: pass n appends the n letters starting at index n - 1,
// reversed. A password is a stretch of the grown string. Rather than grow it, each letter is
// traced back: a letter added by pass n is a copy of an earlier one, and so on to the seed.
// Part 2's password starts 100,000,000,000,000 further on, far too far to grow.

using System.Text;
#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 8";
/// <summary>The longest grown string built directly, to check the traced letters and to draw.</summary>
const long MaxGrownLength = 1_000_000;
/// <summary>How much further on part 2's password starts.</summary>
const long Part2StartOffset = 100_000_000_000_000;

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
/// <returns>Both answers, and the data to visualise.</returns>
static Result Solve(string filename, bool debug)
{
    var puzzle = ParseInput(filename);
    var part1 = FindPassword(puzzle.Seed, puzzle.Start, puzzle.Length);
    var part2 = FindPassword(puzzle.Seed, checked(puzzle.Start + Part2StartOffset), puzzle.Length);
    // Part 1's string is grown to draw it; either password is checked if its string is small.
    var grown = part1.GrownLength <= MaxGrownLength ? Grow(puzzle.Seed, part1.Passes) : null;
    foreach (var password in new[] { part1, part2 }.Where(password => password.GrownLength <= MaxGrownLength))
    {
        var check = Grow(puzzle.Seed, password.Passes).Substring((int)password.Start - 1, (int)password.Length);
        if (check != password.Letters)
        {
            throw new InvalidOperationException("Tracing letters back disagrees with growing the string");
        }
    }
    return new Result(SolvePart(part1), SolvePart(part2), new VisualisationData(puzzle.Seed, part1, part2, grown));
}

/// <summary>Reads the puzzle input: <c>Seed: …</c>, <c>Password start: …</c> and <c>Password length: …</c>.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The seed, and where part 1's password is.</returns>
/// <exception cref="FormatException">A value is missing or can't be used.</exception>
static Puzzle ParseInput(string filename)
{
    var fields = File.ReadLines(filename)
        .Where(line => line.Contains(':'))
        .Select(line => line.Split(':', 2))
        .ToDictionary(parts => parts[0].Trim(), parts => parts[1].Trim());
    string Field(string name) =>
        fields.TryGetValue(name, out var value) ? value : throw new FormatException($"No '{name}:' line");
    var puzzle = new Puzzle(Field("Seed"), long.Parse(Field("Password start")), long.Parse(Field("Password length")));
    // A one-letter seed can't grow: pass 2 would need index 2 of a two-letter string.
    if (puzzle.Seed.Length < 2 || puzzle.Start < 1 || puzzle.Length < 1)
    {
        throw new FormatException("The seed needs at least 2 letters, and the start and length must be positive");
    }
    return puzzle;
}

/// <summary>Where pass <paramref name="pass"/>'s letters start: the seed, then 1 + 2 + … + (pass − 1) letters.</summary>
/// <param name="seedLength">The seed's length.</param>
/// <param name="pass">The pass, from 1.</param>
/// <returns>The index (from 0) of the pass's first letter.</returns>
static long BlockStart(int seedLength, long pass) => checked((long)(seedLength + (Int128)pass * (pass - 1) / 2));

/// <summary>The string's length after a number of passes.</summary>
static long GrownLength(int seedLength, long passes) => BlockStart(seedLength, passes + 1);

/// <summary>Which pass added the letter at an index past the seed, and where in that pass's letters it is.</summary>
/// <param name="seedLength">The seed's length.</param>
/// <param name="index">The index (from 0), at least the seed's length.</param>
/// <returns>The pass n, and the offset k (0 to n − 1) of the letter within its letters.</returns>
static (long Pass, long Offset) PassOf(int seedLength, long index)
{
    // BlockStart(n) ≤ index solves to n ≤ (1 + √(1 + 8 (index − seed length))) / 2; the square
    // root is in floating point, so the estimate is nudged to the exact pass.
    var pass = Math.Max(1, (long)((1 + Math.Sqrt(1 + 8.0 * (index - seedLength))) / 2));
    while (BlockStart(seedLength, pass + 1) <= index)
    {
        pass++;
    }
    while (BlockStart(seedLength, pass) > index)
    {
        pass--;
    }
    return (pass, index - BlockStart(seedLength, pass));
}

/// <summary>
/// Traces a letter back to the seed. Pass n appends s[n − 1 … 2n − 2] reversed, so its letter at
/// offset k is a copy of the letter at index 2n − 2 − k: always earlier, and far earlier (about
/// √(8 × index)), so only a few steps reach the seed.
/// </summary>
/// <param name="seedLength">The seed's length.</param>
/// <param name="index">The letter's index (from 0).</param>
/// <returns>The indexes it's copied from, the letter's first, ending inside the seed.</returns>
static long[] TraceBack(int seedLength, long index)
{
    var path = new List<long> { index };
    while (index >= seedLength)
    {
        var (pass, offset) = PassOf(seedLength, index);
        index = 2 * pass - 2 - offset;
        path.Add(index);
    }
    return [.. path];
}

/// <summary>The fewest passes that grow the string to at least a length.</summary>
static long PassesToReach(int seedLength, long length) =>
    length <= seedLength ? 0 : PassOf(seedLength, length - 1).Pass;

/// <summary>Grows the string directly, pass by pass.</summary>
/// <param name="seed">The seed.</param>
/// <param name="passes">How many passes.</param>
/// <returns>The grown string.</returns>
static string Grow(string seed, long passes)
{
    var grown = new StringBuilder(seed);
    for (var pass = 1; pass <= passes; pass++)
    {
        for (var i = 2 * pass - 2; i >= pass - 1; i--)
        {
            grown.Append(grown[i]);
        }
    }
    return grown.ToString();
}

/// <summary>Finds a password by tracing each of its letters back to the seed.</summary>
/// <param name="seed">The seed.</param>
/// <param name="start">The password's first position, counting from 1.</param>
/// <param name="length">The password's length.</param>
/// <returns>The password, with each letter's trace and how far the string must grow.</returns>
static Password FindPassword(string seed, long start, long length)
{
    var traces = Enumerable.Range(0, checked((int)length))
        .Select(i => TraceBack(seed.Length, start - 1 + i))
        .ToArray();
    var letters = new string(traces.Select(trace => seed[(int)trace[^1]]).ToArray());
    var passes = PassesToReach(seed.Length, start - 1 + length);
    return new Password(start, length, letters, traces, passes, GrownLength(seed.Length, passes));
}

/// <summary>A part's answer: its password.</summary>
static Answer SolvePart(Password password) =>
    new(password.Letters,
        $"positions {password.Start:N0}–{password.End:N0} of {password.GrownLength:N0} letters, after {password.Passes:N0} passes");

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
/// Prints part 1's grown string as a triangle, a row per pass with the password in capitals,
/// then each password letter's trace back to the seed, for both parts.
/// </summary>
/// <param name="data">What to visualise.</param>
/// <param name="debug">Unused: everything is printed.</param>
static void PrintVisualisation(VisualisationData data, bool debug)
{
    var seed = data.Seed;
    var part1 = data.Part1;
    Console.WriteLine($"Seed {seed} ({seed.Length} letters).");
    foreach (var (part, password) in new[] { (1, part1), (2, data.Part2) })
    {
        Console.WriteLine(
            $"Part {part}: {password.Passes:N0} passes grow it to {password.GrownLength:N0} letters; " +
            $"the password is positions {password.Start:N0}–{password.End:N0} (from 1).");
    }
    if (data.Grown is { } grown && part1.Passes <= 80)
    {
        Console.WriteLine();
        Console.WriteLine("Part 1's string, a row per pass (pass n adds the n letters from position n, reversed); password in capitals:");
        for (var pass = 0L; pass <= part1.Passes; pass++)
        {
            var start = pass == 0 ? 0 : BlockStart(seed.Length, pass);
            var length = pass == 0 ? seed.Length : pass;
            var row = new StringBuilder();
            for (var index = start; index < start + length; index++)
            {
                var inPassword = index >= part1.Start - 1 && index < part1.End;
                row.Append(inPassword ? char.ToUpperInvariant(grown[(int)index]) : grown[(int)index]);
            }
            Console.WriteLine($"{(pass == 0 ? "seed" : pass.ToString()),5} │ {row}");
        }
    }
    foreach (var (part, password) in new[] { (1, part1), (2, data.Part2) })
    {
        Console.WriteLine();
        Console.WriteLine($"Part {part}: each password letter traced back (positions from 1) to the seed:");
        foreach (var trace in password.Traces)
        {
            Console.WriteLine($"  {seed[(int)trace[^1]]}  {string.Join(" ← ", trace.Select(index => (index + 1).ToString("N0")))} (seed)");
        }
    }
    Console.WriteLine();
}
#endif

#if WINDOWS
/// <summary>Animation steps for each pass as the string grows.</summary>
const int GrowSteps = 4;
/// <summary>Animation steps for each hop of a trace back towards the seed.</summary>
const int HopSteps = 14;
/// <summary>Animation steps for a traced letter to drop into its password.</summary>
const int SettleSteps = 10;
const int HeaderHeight = 34;
const int RowLabelWidth = 44;
/// <summary>The height of the two password strips below the triangle.</summary>
const int PasswordsHeight = 100;
const int PasswordRowHeight = 44;
/// <summary>The width of the log-scale tower for positions beyond the triangle.</summary>
const int TowerWidth = 250;
const int MinCanvasHeight = 520;
const float MaxCellSize = 26;

/// <summary>The string growing a pass per few steps, then each part's password letters traced back.</summary>
/// <param name="data">What to visualise.</param>
/// <returns>The number of steps.</returns>
static int AnimationSteps(VisualisationData data) =>
    GrowingSteps(data) + data.Part1.Traces.Sum(TracingSteps) + data.Part2.Traces.Sum(TracingSteps);

/// <summary>The steps the string takes to grow: none if it's too big to draw.</summary>
static int GrowingSteps(VisualisationData data) => data.Grown is null ? 0 : (int)data.Part1.Passes * GrowSteps;

/// <summary>The steps one letter's trace takes: its hops, then dropping into the password.</summary>
static int TracingSteps(long[] trace) => (trace.Length - 1) * HopSteps + SettleSteps;

/// <summary>Where the animation is at a step.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The animation's position.</param>
/// <returns>
/// While growing, the pass being added (from 1) and how far through it, with part 0; then the
/// part being traced, its letter and the step within that letter's trace.
/// </returns>
static (long Pass, double PassProgress, int Part, int Letter, double TraceStep) StageAt(VisualisationData data, double step)
{
    var growing = GrowingSteps(data);
    if (step < growing)
    {
        var pass = (long)(step / GrowSteps);
        return (pass + 1, step / GrowSteps - pass, 0, 0, 0);
    }
    step -= growing;
    var after = data.Part1.Passes + 1;
    foreach (var (part, password) in new[] { (1, data.Part1), (2, data.Part2) })
    {
        for (var letter = 0; letter < password.Traces.Length; letter++)
        {
            var length = TracingSteps(password.Traces[letter]);
            if (step < length || (part == 2 && letter == password.Traces.Length - 1))
            {
                return (after, 0, part, letter, Math.Min(step, length));
            }
            step -= length;
        }
    }
    return (after, 0, 2, data.Part2.Traces.Length - 1, TracingSteps(data.Part2.Traces[^1]));
}

/// <summary>How many of a password's letters are traced at a stage.</summary>
static int LettersFound(Password password, int part, (int Part, int Letter, double TraceStep) stage) =>
    stage.Part < part ? 0
    : stage.Part > part ? password.Traces.Length
    : stage.Letter + (stage.TraceStep >= TracingSteps(password.Traces[stage.Letter]) ? 1 : 0);

/// <summary>Each part is its password letters traced so far.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The whole steps completed.</param>
/// <returns>Both provisional answers.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var (pass, _, part, letter, traceStep) = StageAt(data, step);
    Answer AnswerFor(int number, Password password)
    {
        if (part == 0)
        {
            return new("—", number == 1 ? $"growing: pass {pass} of {password.Passes}" : "waiting for part 1");
        }
        var found = LettersFound(password, number, (part, letter, traceStep));
        return new(found == 0 ? "—" : password.Letters[..found], $"{found} of {password.Traces.Length} letters traced");
    }
    return (AnswerFor(1, data.Part1), AnswerFor(2, data.Part2));
}

/// <summary>The visualisation fits the window.</summary>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, MinCanvasHeight);

/// <summary>
/// Draws part 1's grown string as a triangle (the seed, then a row per pass) with its password's
/// cells outlined, and beside it a log-scale tower for part 2's positions, far beyond the
/// triangle. First the rows grow, each pass's letters flying in reversed from the slice they
/// copy; then each password letter hops back along its trace (down the tower and into the
/// triangle for part 2) to the seed, and drops into its part's password strip below.
/// </summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">What to visualise.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">The animation's position.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    var seed = data.Seed;
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString(
        $"Seed {seed} · part 1: positions {data.Part1.Start:N0}–{data.Part1.End:N0} · " +
        $"part 2: positions {data.Part2.Start:N0}–{data.Part2.End:N0}",
        Theme.Heading, textBrush, bounds.X + 20, bounds.Y + 10);
    if (data.Grown is not { } grown)
    {
        graphics.DrawString("Too big to draw: the console lists each letter's trace.", Theme.Body, mutedBrush,
            bounds.X + 20, bounds.Y + HeaderHeight + 10);
        return;
    }

    var stage = StageAt(data, step);
    var top = bounds.Y + HeaderHeight + 16;
    var bottom = bounds.Bottom - PasswordsHeight - 10;
    var tower = new TowerLayout(RectangleF.FromLTRB(bounds.Right - 20 - TowerWidth, top + 30, bounds.Right - 20, bottom),
        data.Part1.GrownLength, data.Part2.End);
    var layout = FitTriangle(data, RectangleF.FromLTRB(
        bounds.X + 20 + RowLabelWidth, top, tower.Area.Left - 40, bottom));
    using var letterFont = new Font("Segoe UI", Math.Max(layout.Cell * 0.62f, 1), GraphicsUnit.Pixel);

    DrawRows(graphics, data, layout, grown, stage.Pass, letterFont);
    DrawTower(graphics, data, tower);
    if (stage.Part == 0)
    {
        DrawGrowingPass(graphics, data, layout, grown, stage.Pass, (float)stage.PassProgress, letterFont);
    }
    else
    {
        var password = stage.Part == 1 ? data.Part1 : data.Part2;
        if (stage.Part == 2)
        {
            foreach (var (trace, column) in data.Part1.Traces.Select((trace, column) => (trace, column)))
            {
                DrawTrace(graphics, data, layout, tower, 1, column, trace, trace.Length - 1, 1, 0.2f);
            }
        }
        for (var done = 0; done < stage.Letter; done++)
        {
            var trace = password.Traces[done];
            DrawTrace(graphics, data, layout, tower, stage.Part, done, trace, trace.Length - 1, 1, 0.35f);
        }
        var current = password.Traces[stage.Letter];
        var hops = current.Length - 1;
        var hop = Math.Min((int)(stage.TraceStep / HopSteps), hops);
        var t = hop < hops ? Smooth((float)(stage.TraceStep / HopSteps - hop)) : 1;
        if (hop < hops && current[hop] < data.Part1.GrownLength)
        {
            DrawSourceSlice(graphics, data, layout, current[hop]);
        }
        DrawTrace(graphics, data, layout, tower, stage.Part, stage.Letter, current, hop, t, 1);
    }
    var passwordsTop = bounds.Bottom - PasswordsHeight;
    foreach (var (part, password) in new[] { (1, data.Part1), (2, data.Part2) })
    {
        DrawPassword(graphics, data, password, part, bounds.X + 20, passwordsTop + (part - 1) * PasswordRowHeight,
            bounds.Width - 40, stage, layout, tower);
    }
}

/// <summary>Draws the triangle's rows up to a pass, with row labels and part 1's password outlined.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="layout">Where cells go.</param>
/// <param name="grown">The grown string.</param>
/// <param name="pass">Rows before this pass are drawn; this one is drawn by <see cref="DrawGrowingPass"/>.</param>
/// <param name="letterFont">The font for letters.</param>
static void DrawRows(Graphics graphics, VisualisationData data, TriangleLayout layout, string grown, long pass, Font letterFont)
{
    var seedLength = data.Seed.Length;
    var password = data.Part1;
    using var cellBrush = new SolidBrush(Color.FromArgb(0xEE, 0xF0, 0xF3));
    using var seedBrush = new SolidBrush(Color.FromArgb(0xDB, 0xE4, 0xF0));
    using var letterBrush = new SolidBrush(Theme.Text);
    using var labelBrush = new SolidBrush(Theme.MutedText);
    using var passwordPen = new Pen(Theme.Part1, Math.Max(1.5f, layout.Cell * 0.12f));
    var labelEvery = layout.Cell >= 14 ? 1 : layout.Cell >= 7 ? 5 : 10;
    var end = Math.Min(pass, password.Passes + 1);
    for (var row = 0L; row < end; row++)
    {
        if (row == 0 || row % labelEvery == 0)
        {
            var labelCentre = layout.CellCentre(row, 0);
            var label = row == 0 ? "seed" : row.ToString();
            var size = graphics.MeasureString(label, Theme.Small);
            graphics.DrawString(label, Theme.Small, labelBrush, layout.Left - 8 - size.Width, labelCentre.Y - size.Height / 2);
        }
        var start = row == 0 ? 0 : BlockStart(seedLength, row);
        var length = row == 0 ? seedLength : row;
        for (var column = 0L; column < length; column++)
        {
            var index = start + column;
            var cell = layout.CellRectangle(row, column);
            graphics.FillRectangle(row == 0 ? seedBrush : cellBrush, cell);
            DrawLetter(graphics, grown[(int)index], cell, letterFont, letterBrush, layout.Cell);
            if (index >= password.Start - 1 && index < password.End)
            {
                graphics.DrawRectangle(passwordPen, cell.X, cell.Y, cell.Width, cell.Height);
            }
        }
    }
}

/// <summary>
/// Draws a pass being added: the slice it copies outlined, and its letters flying from there
/// into the new row in reverse order.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="layout">Where cells go.</param>
/// <param name="grown">The grown string.</param>
/// <param name="pass">The pass being added.</param>
/// <param name="t">How far through, 0 to 1.</param>
/// <param name="letterFont">The font for letters.</param>
static void DrawGrowingPass(
    Graphics graphics, VisualisationData data, TriangleLayout layout, string grown, long pass, float t, Font letterFont)
{
    var seedLength = data.Seed.Length;
    DrawSourceSlice(graphics, data, layout, BlockStart(seedLength, pass));
    var eased = Smooth(Math.Clamp(t * 1.4f, 0, 1));
    using var letterBrush = new SolidBrush(FoundColour());
    using var cellBrush = new SolidBrush(Color.FromArgb((int)(255 * eased), 0xEE, 0xF0, 0xF3));
    for (var offset = 0L; offset < pass; offset++)
    {
        var source = 2 * pass - 2 - offset;
        var (sourceRow, sourceColumn) = RowAndColumn(seedLength, source);
        var target = layout.CellRectangle(pass, offset);
        graphics.FillRectangle(cellBrush, target);
        var from = layout.CellRectangle(sourceRow, sourceColumn);
        var moving = new RectangleF(Lerp(from.Location, target.Location, eased), target.Size);
        DrawLetter(graphics, grown[(int)source], moving, letterFont, letterBrush, layout.Cell);
    }
}

/// <summary>Outlines the slice a pass copies: the pass's letters, read backwards, come from here.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="layout">Where cells go.</param>
/// <param name="index">Any index the pass added (inside the triangle).</param>
static void DrawSourceSlice(Graphics graphics, VisualisationData data, TriangleLayout layout, long index)
{
    var seedLength = data.Seed.Length;
    var (pass, _) = PassOf(seedLength, index);
    using var tint = new SolidBrush(Color.FromArgb(70, FoundColour()));
    using var pen = new Pen(FoundColour(), 1.5f);
    for (var source = pass - 1; source <= 2 * pass - 2; source++)
    {
        var (row, column) = RowAndColumn(seedLength, source);
        var cell = layout.CellRectangle(row, column);
        graphics.FillRectangle(tint, cell);
        graphics.DrawRectangle(pen, cell.X, cell.Y, cell.Width, cell.Height);
    }
}

/// <summary>
/// Draws the log-scale tower for positions beyond the triangle: an axis from the triangle's end
/// down to part 2's password, with a line and label at each power of ten.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="tower">Where positions go on the tower.</param>
static void DrawTower(Graphics graphics, VisualisationData data, TowerLayout tower)
{
    var area = tower.Area;
    using var headingBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var bandBrush = new SolidBrush(Color.FromArgb(0xF7, 0xF8, 0xFA));
    using var gridPen = new Pen(Theme.Border, 1);
    graphics.DrawString("Beyond the triangle (log scale)", Theme.Body, headingBrush, area.X, area.Y - 30);
    graphics.FillRectangle(bandBrush, area);
    for (var power = (int)Math.Ceiling(Math.Log10(tower.First)); power <= (int)Math.Floor(Math.Log10(tower.Last)); power++)
    {
        var y = tower.Y(Math.Pow(10, power));
        graphics.DrawLine(gridPen, area.X, y, area.Right, y);
        graphics.DrawString($"10^{power}", Theme.Small, mutedBrush, area.X - 38, y - 8);
    }
    graphics.DrawString($"{tower.First + 1:N0}", Theme.Small, mutedBrush, area.X, area.Y + 2);
}

/// <summary>Where an index goes: its cell in the triangle, or on the tower if it's beyond it.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="layout">Where cells go.</param>
/// <param name="tower">Where positions beyond the triangle go.</param>
/// <param name="letter">The password letter the trace is for: its column on the tower.</param>
/// <param name="count">How many letters share the tower.</param>
/// <param name="index">The index.</param>
static PointF PointOf(VisualisationData data, TriangleLayout layout, TowerLayout tower, int letter, int count, long index) =>
    index < data.Part1.GrownLength
        ? CentreOf(layout, data.Seed.Length, index)
        : new(tower.Area.X + (letter + 0.5f) * tower.Area.Width / count, tower.Y(index + 1));

/// <summary>Draws a trace: hops from a password letter back towards the seed.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="layout">Where cells go.</param>
/// <param name="tower">Where positions beyond the triangle go.</param>
/// <param name="part">The part, for the colour.</param>
/// <param name="letter">Which password letter it is.</param>
/// <param name="trace">The indexes, the password letter's first.</param>
/// <param name="hops">The hops completed.</param>
/// <param name="t">How far along the next hop, 0 to 1 (ignored once every hop is done).</param>
/// <param name="alpha">Opacity, 0 to 1.</param>
static void DrawTrace(Graphics graphics, VisualisationData data, TriangleLayout layout, TowerLayout tower,
    int part, int letter, long[] trace, int hops, float t, float alpha)
{
    var colour = Color.FromArgb((int)(255 * alpha), PartColour(part));
    using var pen = new Pen(colour, alpha < 1 ? 1.5f : 2.5f);
    using var brush = new SolidBrush(colour);
    using var cap = new AdjustableArrowCap(3, 4);
    pen.CustomEndCap = cap;
    var count = data.Part2.Traces.Length;
    var points = trace.Select(index => PointOf(data, layout, tower, letter, count, index)).ToArray();
    for (var hop = 0; hop < hops; hop++)
    {
        graphics.DrawLine(pen, points[hop], points[hop + 1]);
    }
    var head = hops < points.Length - 1 ? Lerp(points[hops], points[hops + 1], t) : points[^1];
    if (hops < points.Length - 1)
    {
        graphics.DrawLine(pen, points[hops], head);
    }
    var radius = Math.Max(3, layout.Cell * 0.32f);
    graphics.FillEllipse(brush, head.X - radius, head.Y - radius, 2 * radius, 2 * radius);
    if (alpha == 1 && trace[Math.Min(hops, trace.Length - 1)] >= data.Part1.GrownLength)
    {
        // On the tower, say which position the trace has reached.
        using var labelBrush = new SolidBrush(Theme.Text);
        var index = trace[hops];
        graphics.DrawString($"{index + 1:N0}", Theme.Small, labelBrush, head.X + 8, head.Y - 8);
    }
}

/// <summary>Draws a part's password strip: a slot per letter, filled as letters are traced.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="password">The part's password.</param>
/// <param name="part">The part.</param>
/// <param name="left">The strip's left.</param>
/// <param name="top">The strip's top.</param>
/// <param name="width">The strip's width.</param>
/// <param name="stage">Where the animation is.</param>
/// <param name="layout">Where cells go, to drop each traced letter from its seed cell.</param>
/// <param name="tower">Where positions beyond the triangle go.</param>
static void DrawPassword(Graphics graphics, VisualisationData data, Password password, int part, float left, float top,
    float width, (long Pass, double PassProgress, int Part, int Letter, double TraceStep) stage, TriangleLayout layout,
    TowerLayout tower)
{
    const float LabelWidth = 80;
    var count = password.Traces.Length;
    var slot = Math.Min(34f, (width - LabelWidth) / Math.Max(count, 1) - 4);
    using var labelBrush = new SolidBrush(PartColour(part));
    graphics.DrawString($"Part {part}", Theme.Body, labelBrush, left, top + slot / 2 - 9);
    using var slotBrush = new SolidBrush(Theme.Surface);
    using var slotPen = new Pen(Theme.Border, 1.5f);
    using var letterBrush = new SolidBrush(PartColour(part));
    using var font = new Font("Segoe UI Semibold", slot * 0.62f, GraphicsUnit.Pixel);
    var found = stage.Part == 0 ? 0 : LettersFound(password, part, (stage.Part, stage.Letter, stage.TraceStep));
    for (var i = 0; i < count; i++)
    {
        var box = new RectangleF(left + LabelWidth + i * (slot + 4), top, slot, slot);
        graphics.FillRoundedRectangle(slotBrush, box, new SizeF(6, 6));
        graphics.DrawRoundedRectangle(slotPen, box, new SizeF(6, 6));
        var trace = password.Traces[i];
        var hopsEnd = (trace.Length - 1) * HopSteps;
        if (i < found)
        {
            DrawLetter(graphics, password.Letters[i], box, font, letterBrush, slot);
        }
        else if (stage.Part == part && stage.Letter == i && stage.TraceStep > hopsEnd)
        {
            // Dropping from its seed cell into the slot.
            var t = Smooth((float)((stage.TraceStep - hopsEnd) / SettleSteps));
            var from = PointOf(data, layout, tower, i, count, trace[^1]);
            var centre = Lerp(from, new PointF(box.X + slot / 2, box.Y + slot / 2), t);
            var size = layout.Cell + (slot - layout.Cell) * t;
            DrawLetter(graphics, password.Letters[i],
                new RectangleF(centre.X - size / 2, centre.Y - size / 2, size, size), font, letterBrush, size);
        }
    }
}

/// <summary>Draws a letter centred in a cell, if the cell is big enough to read it.</summary>
static void DrawLetter(Graphics graphics, char letter, RectangleF cell, Font font, Brush brush, float cellSize)
{
    if (cellSize < 9)
    {
        return;
    }
    using var format = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    graphics.DrawString(letter.ToString(), font, brush, cell, format);
}

/// <summary>Fits the triangle into an area, cells as large as fit (up to a maximum).</summary>
/// <param name="data">What to visualise.</param>
/// <param name="area">The area for the cells.</param>
/// <returns>The layout.</returns>
static TriangleLayout FitTriangle(VisualisationData data, RectangleF area)
{
    var columns = Math.Max(data.Seed.Length, data.Part1.Passes);
    var rows = data.Part1.Passes + 1;
    return new(area.X, area.Y, Math.Max(1, Math.Min(MaxCellSize, Math.Min(area.Width / columns, area.Height / rows))));
}

/// <summary>The triangle row (0 for the seed, else the pass) and column of an index.</summary>
static (long Row, long Column) RowAndColumn(int seedLength, long index) =>
    index < seedLength ? (0, index) : PassOf(seedLength, index);

/// <summary>The centre of an index's cell.</summary>
static PointF CentreOf(TriangleLayout layout, int seedLength, long index)
{
    var (row, column) = RowAndColumn(seedLength, index);
    return layout.CellCentre(row, column);
}

/// <summary>The colour that highlights a part's answer.</summary>
static Color PartColour(int part) => part == 1 ? Theme.Part1 : Theme.Part2;

/// <summary>Green, for the slice a pass copies.</summary>
static Color FoundColour() => Color.FromArgb(0x16, 0xA3, 0x4A);

/// <summary>The point a fraction <paramref name="t"/> of the way from one point to another.</summary>
static PointF Lerp(PointF from, PointF to, float t) => new(from.X + (to.X - from.X) * t, from.Y + (to.Y - from.Y) * t);

/// <summary>Eases 0 to 1 in and out.</summary>
static float Smooth(float t) => t * t * (3 - 2 * t);
#endif

/// <summary>Both answers for one input, and the data the visualisation shows.</summary>
/// <param name="Part1">The answer to part 1.</param>
/// <param name="Part2">The answer to part 2.</param>
/// <param name="Visualisation">The data for the day's visualisation.</param>
record Result(Answer Part1, Answer Part2, VisualisationData Visualisation);

/// <summary>One part's answer.</summary>
/// <param name="Value">The answer, as it is submitted.</param>
/// <param name="Detail">A short note on how it was reached, shown with the answer (optional).</param>
record Answer(string Value, string Detail = "");

/// <summary>The puzzle input.</summary>
/// <param name="Seed">The string the growth starts from.</param>
/// <param name="Start">Part 1's password's first position, counting from 1.</param>
/// <param name="Length">The password's length.</param>
record Puzzle(string Seed, long Start, long Length);

/// <summary>A password found by tracing its letters back.</summary>
/// <param name="Start">Its first position, counting from 1.</param>
/// <param name="Length">Its length.</param>
/// <param name="Letters">The password.</param>
/// <param name="Traces">Each letter's trace back to the seed (indexes from 0).</param>
/// <param name="Passes">The passes needed to reach its end.</param>
/// <param name="GrownLength">The string's length after them.</param>
record Password(long Start, long Length, string Letters, long[][] Traces, long Passes, long GrownLength)
{
    /// <summary>Its last position, counting from 1.</summary>
    public long End => Start + Length - 1;
}

/// <summary>The data the day's visualisation shows.</summary>
/// <param name="Seed">The seed.</param>
/// <param name="Part1">Part 1's password.</param>
/// <param name="Part2">Part 2's password.</param>
/// <param name="Grown">Part 1's grown string, if it's small enough to build.</param>
record VisualisationData(string Seed, Password Part1, Password Part2, string? Grown);

#if WINDOWS
/// <summary>Where the triangle's cells go: row 0 is the seed, row n pass n's letters, left-aligned.</summary>
/// <param name="Left">The cells' left edge.</param>
/// <param name="Top">The seed row's top.</param>
/// <param name="Cell">A cell's size, gap included.</param>
readonly record struct TriangleLayout(float Left, float Top, float Cell)
{
    /// <summary>A cell's square, less a small gap.</summary>
    public RectangleF CellRectangle(long row, long column)
    {
        var gap = Cell >= 8 ? 1.5f : Cell >= 4 ? 0.5f : 0;
        return new(Left + column * Cell, Top + row * Cell, Cell - gap, Cell - gap);
    }

    /// <summary>A cell's centre.</summary>
    public PointF CellCentre(long row, long column) => new(Left + (column + 0.5f) * Cell, Top + (row + 0.5f) * Cell);
}

/// <summary>
/// The log-scale tower for positions beyond the triangle: <paramref name="First"/> at the top,
/// <paramref name="Last"/> at the bottom.
/// </summary>
/// <param name="Area">The tower's area.</param>
/// <param name="First">The first position beyond the triangle (its length).</param>
/// <param name="Last">The furthest position shown.</param>
readonly record struct TowerLayout(RectangleF Area, long First, long Last)
{
    /// <summary>Where a position goes, down the tower.</summary>
    public float Y(double position)
    {
        var low = Math.Log10(First);
        var high = Math.Log10(Math.Max(Last, First + 1));
        return Area.Y + (float)((Math.Log10(Math.Max(position, First)) - low) / (high - low)) * Area.Height;
    }
}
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
