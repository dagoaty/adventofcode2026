#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 11
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh N` from the repository root builds dayN/publish/dayN.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.
//
// The puzzle: a program for one register, acc, which starts at 2026. Each line either slides
// it (acc = acc + n) or mirrors it (acc = n - acc), optionally only if acc < n or acc > n.
// Part 1: acc after the whole program. Part 2: how many starting values end at 2026.

using System.Text.RegularExpressions;
#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 11";
const long StartValue = 2026;
const long TargetValue = 2026;   // Part 2's value at the end of the program.
const int ListedStarts = 5;       // Part 2's detail lists the starts if there are no more than this.
#if !WINDOWS
const int ReportEvery = 16;       // The console reports part 2's candidates every this many lines.
#endif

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
/// <returns>Both answers, and the data to visualise.</returns>
static Result Solve(string filename, bool debug)
{
    var program = ParseInput(filename);
    var trace = Run(program, StartValue);
    if (debug)
    {
        Console.WriteLine($"Loaded {program.Length} lines; {trace.Count(step => step.Applied)} apply when run from {StartValue}");
    }
    var backwards = RunBackwards(program, TargetValue);
    if (debug)
    {
        Console.WriteLine($"Running backwards from {TargetValue}: at most {backwards.Max(layer => layer.Ranges.Length):N0} ranges at once");
    }
    return new Result(SolvePart1(trace), SolvePart2(program, backwards), new VisualisationData(trace, backwards));
}

/// <summary>Reads the program.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>Its instructions, in order.</returns>
/// <exception cref="FormatException">If a line isn't one of the two instructions, with an optional condition.</exception>
static Instruction[] ParseInput(string filename) =>
    [.. File.ReadAllText(filename).Replace("\r", "").TrimEnd('\n').Split('\n').Select((text, index) => ParseInstruction(index + 1, text))];

/// <summary>
/// Reads one line: <c>acc = acc + n</c> or <c>acc = n - acc</c>, optionally followed by
/// <c>if acc &lt; n</c> or <c>if acc &gt; n</c>.
/// </summary>
/// <param name="line">The line's number, from 1.</param>
/// <param name="text">The line.</param>
/// <returns>The instruction.</returns>
/// <exception cref="FormatException">If the line is anything else.</exception>
static Instruction ParseInstruction(int line, string text)
{
    var match = Regex.Match(text,
        @"^acc = (?:acc \+ (?<add>-?\d+)|(?<mirror>-?\d+) - acc)(?: if acc (?<compare>[<>]) (?<limit>-?\d+))?$");
    if (!match.Success)
    {
        throw new FormatException($"Line {line} isn't an instruction: {text}");
    }
    var (operation, value) = match.Groups["add"].Success
        ? (Operation.Add, long.Parse(match.Groups["add"].Value))
        : (Operation.Mirror, long.Parse(match.Groups["mirror"].Value));
    var condition = match.Groups["compare"].Success
        ? new Condition(match.Groups["compare"].Value == "<" ? Comparison.Less : Comparison.Greater, long.Parse(match.Groups["limit"].Value))
        : null;
    return new Instruction(line, operation, value, condition, text);
}

/// <summary>Runs the program, recording acc before and after every line.</summary>
/// <param name="program">The instructions.</param>
/// <param name="start">acc's starting value.</param>
/// <returns>A step per line: whether it applied, and acc before and after.</returns>
static Step[] Run(Instruction[] program, long start)
{
    var trace = new Step[program.Length];
    var acc = start;
    for (var i = 0; i < program.Length; i++)
    {
        var instruction = program[i];
        var applies = instruction.Condition?.Holds(acc) ?? true;
        var after = applies ? instruction.Apply(acc) : acc;
        trace[i] = new Step(instruction, acc, after, applies);
        acc = after;
    }
    return trace;
}

/// <summary>
/// Runs the program backwards from its final value, keeping consecutive candidates together as
/// ranges. Before a line, acc could have been the line undone, where its condition holds, or
/// unchanged, where its condition fails on the value after; so a range gives at most two
/// ranges, and ranges that touch merge, which keeps the copies from doubling at every line.
/// Each start has only one forward run, so no start is counted twice.
/// </summary>
/// <param name="program">The instructions.</param>
/// <param name="end">acc's value after the last line.</param>
/// <returns>
/// The candidates before each line, from line 1 to after the last (which holds just the end
/// value): merged ranges, and the pieces they came from.
/// </returns>
static BackwardLayer[] RunBackwards(Instruction[] program, long end)
{
    var layers = new BackwardLayer[program.Length + 1];
    layers[program.Length] = new BackwardLayer([new ValueRange(end, end)], []);
    for (var line = program.Length - 1; line >= 0; line--)
    {
        var after = layers[line + 1].Ranges;
        var pieces = new List<Piece>();
        for (var index = 0; index < after.Length; index++)
        {
            pieces.AddRange(Predecessors(program[line], after[index], index));
        }
        layers[line] = new BackwardLayer(Merge(pieces.Select(piece => piece.Range)), [.. pieces]);
    }
    return layers;
}

/// <summary>The values acc could have had before a line, given a range of values after it.</summary>
/// <param name="instruction">The line.</param>
/// <param name="after">A range of acc's values after it.</param>
/// <param name="parent">The range's index among those after the line.</param>
/// <returns>
/// The range undone, where the condition holds; and the range unchanged, where the condition
/// fails. Without a condition, just the range undone.
/// </returns>
static IEnumerable<Piece> Predecessors(Instruction instruction, ValueRange after, int parent)
{
    var undone = instruction.Undo(after);
    var condition = instruction.Condition;
    if ((condition is null ? undone : undone.Intersect(condition.Holding)) is { } applied)
    {
        yield return new Piece(applied, instruction.Apply(applied.Low), instruction.Apply(applied.High), parent, Applied: true);
    }
    if (condition is not null && after.Intersect(condition.Failing) is { } skipped)
    {
        yield return new Piece(skipped, skipped.Low, skipped.High, parent, Applied: false);
    }
}

/// <summary>Merges ranges that overlap or touch.</summary>
/// <param name="ranges">The ranges, in any order.</param>
/// <returns>Ranges that neither overlap nor touch, in order.</returns>
static ValueRange[] Merge(IEnumerable<ValueRange> ranges)
{
    var merged = new List<ValueRange>();
    foreach (var range in ranges.OrderBy(range => range.Low))
    {
        if (merged.Count > 0 && range.Low <= merged[^1].High + 1)
        {
            merged[^1] = merged[^1] with { High = Math.Max(merged[^1].High, range.High) };
        }
        else
        {
            merged.Add(range);
        }
    }
    return [.. merged];
}

/// <summary>Part 1: acc after the whole program.</summary>
/// <param name="trace">The program's run.</param>
/// <returns>acc at the end, with how many lines applied.</returns>
static Answer SolvePart1(Step[] trace) => new(
    (trace.Length == 0 ? StartValue : trace[^1].After).ToString(),
    $"{trace.Count(step => step.Applied)} of {trace.Length} lines applied");

/// <summary>
/// Part 2: how many starting values end at the target. Each range's ends and middle are
/// checked by running them forwards.
/// </summary>
/// <param name="program">The instructions.</param>
/// <param name="layers">The backward run.</param>
/// <returns>The count, with the starts' ranges and the most ranges alive at once.</returns>
/// <exception cref="InvalidOperationException">If a start doesn't end at the target when run forwards.</exception>
static Answer SolvePart2(Instruction[] program, BackwardLayer[] layers)
{
    var starts = layers[0].Ranges;
    foreach (var start in starts.SelectMany(range => new[] { range.Low, range.Low + (range.High - range.Low) / 2, range.High }))
    {
        var end = Run(program, start) is { Length: > 0 } run ? run[^1].After : start;
        if (end != TargetValue)
        {
            throw new InvalidOperationException($"Start {start} ends at {end}, not {TargetValue}");
        }
    }
    var which = starts.Length == 0 ? "none"
        : starts.Length <= ListedStarts ? string.Join(", ", starts.Select(range => range.Text))
        : $"{starts.Length:N0} ranges from {starts[0].Low:N0} to {starts[^1].High:N0}";
    return new(
        CountValues(starts).ToString(),
        $"{which}; at most {layers.Max(layer => layer.Ranges.Length):N0} ranges at once");
}

/// <summary>How many values some ranges hold between them.</summary>
static long CountValues(IEnumerable<ValueRange> ranges) => ranges.Aggregate(0L, (total, range) => checked(total + range.Count));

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

/// <summary>Prints the run as a table: each line, whether it applied, and acc after it.</summary>
/// <param name="data">What to visualise.</param>
static void PrintVisualisation(VisualisationData data)
{
    var steps = data.Trace;
    var textWidth = steps.Length == 0 ? 0 : steps.Max(step => step.Instruction.Text.Length);
    var valueWidth = Math.Max(StartValue.ToString("N0").Length, steps.Length == 0 ? 0 : steps.Max(step => step.After.ToString("N0").Length));
    Console.WriteLine($"{"Line",4}  {"Instruction".PadRight(textWidth)}  {"Applied",-7}  {"acc".PadLeft(valueWidth)}");
    Console.WriteLine($"{"",4}  {"start".PadRight(textWidth)}  {"",-7}  {StartValue.ToString("N0").PadLeft(valueWidth)}");
    foreach (var step in steps)
    {
        Console.WriteLine(
            $"{step.Instruction.Line,4}  {step.Instruction.Text.PadRight(textWidth)}  {(step.Applied ? "yes" : "no"),-7}  " +
            $"{step.After.ToString("N0").PadLeft(valueWidth)}");
    }
    Console.WriteLine();

    // Part 2: the backward run's growth, every few lines, then the starts.
    var layers = data.Backwards;
    Console.WriteLine($"Part 2: running backwards from {TargetValue:N0}, the values acc could have had");
    Console.WriteLine($"{"Before line",11}  {"Ranges",9}  {"Values",22}");
    for (var line = layers.Length - 1; line >= 0; line--)
    {
        if (line % ReportEvery == 0 || line == layers.Length - 1)
        {
            var where = line == layers.Length - 1 ? "end" : (line + 1).ToString();
            Console.WriteLine($"{where,11}  {layers[line].Ranges.Length,9:N0}  {CountValues(layers[line].Ranges),22:N0}");
        }
    }
    var starts = layers[0].Ranges;
    Console.WriteLine(starts.Length <= 2 * ListedStarts
        ? $"Starts: {string.Join(", ", starts.Select(range => range.Text))}"
        : $"Starts: {string.Join(", ", starts.Take(ListedStarts).Select(range => range.Text))}, … " +
            $"{starts.Length - 2 * ListedStarts:N0} more ranges …, {string.Join(", ", starts.TakeLast(ListedStarts).Select(range => range.Text))}");
    Console.WriteLine();
}
#endif

#if WINDOWS
const int StepsPerLine = 10;      // Part 1's animation steps for each line of the program.
const int BackStepsPerLine = 4;   // Part 2's animation steps for each line, running backwards.
const int HoldSteps = 30;         // Steps at the end of each part with its answer showing.
const double DecideUntil = 0.3;   // Of a line's steps in part 1: first the condition is checked...
const double MoveUntil = 0.8;     // ...then acc moves; then it settles.
const int CanvasMargin = 16;
const int AxisWidth = 84;         // Room left of the chart for the value labels.
const int InfoHeight = 86;        // Room below the chart for the line being run.
const int MinCanvasHeight = 420;
const int MaxTicks = 14;          // More grid lines than this, and only every second decade is drawn.

/// <summary>Steps for part 1: a few for every line, then a hold.</summary>
static int Part1Steps(VisualisationData data) => data.Trace.Length * StepsPerLine + HoldSteps;

/// <summary>Part 1 running forwards, then part 2 running backwards, a few steps per line each.</summary>
/// <param name="data">What to visualise.</param>
/// <returns>The number of steps.</returns>
static int AnimationSteps(VisualisationData data) =>
    Part1Steps(data) + data.Trace.Length * BackStepsPerLine + HoldSteps;

/// <summary>How many lines part 2 has run backwards by a step (fractional), or -1 during part 1.</summary>
static double LinesBack(VisualisationData data, double step) =>
    step < Part1Steps(data) ? -1 : Math.Min(data.Trace.Length, (step - Part1Steps(data)) / BackStepsPerLine);

/// <summary>
/// Part 1: acc after the lines run so far. Part 2, once it starts: how many values could have
/// been acc before the line it has run back to.
/// </summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The whole steps completed.</param>
/// <returns>Both answers so far.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var lines = data.Trace.Length;
    var done = Math.Min(lines, step / StepsPerLine);
    var part1 = new Answer((done == 0 ? StartValue : data.Trace[done - 1].After).ToString(), $"after {done} of {lines} lines");
    var back = LinesBack(data, step);
    if (back < 0)
    {
        return (part1, new("—"));
    }
    var layer = lines - (int)back;
    var ranges = data.Backwards[layer].Ranges.Length;
    var where = layer == 0 ? "starts" : $"before line {layer}";
    return (part1, new(data.ValuesAlive[layer].ToString(), $"{ranges:N0} ranges {where}"));
}

/// <summary>Fits the chart to the window, unless the window is very short.</summary>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, MinCanvasHeight);

/// <summary>
/// Draws a chart of acc's values against the lines of the program, on a symmetric log scale.
/// Part 1 runs forwards: acc after each line, drawn line by line. Part 2 runs backwards from the
/// target: for each line, a strip covering every value acc could have had before it.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">The animation's position.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    if (data.Trace.Length == 0)
    {
        return;
    }
    var frame = new ChartFrame(
        new RectangleF(bounds.Left + CanvasMargin + AxisWidth, bounds.Top + CanvasMargin,
            bounds.Width - 2 * CanvasMargin - AxisWidth - 10, bounds.Height - 2 * CanvasMargin - InfoHeight),
        data.Scale, data.Trace.Length);
    DrawFrame(graphics, frame);
    var info = new PointF(bounds.Left + CanvasMargin, frame.Chart.Bottom + 14);
    var previous = graphics.SmoothingMode;
    graphics.SmoothingMode = SmoothingMode.AntiAlias;
    var back = LinesBack(data, step);
    if (back < 0)
    {
        DrawForwards(graphics, data, frame, step / StepsPerLine, info);
    }
    else
    {
        DrawBackwards(graphics, data, frame, back, info);
    }
    graphics.SmoothingMode = previous;
}

/// <summary>Draws the chart's background, its grid lines with their values, and a note of the scale.</summary>
static void DrawFrame(Graphics graphics, ChartFrame frame)
{
    var chart = frame.Chart;
    using var surface = new SolidBrush(Theme.Surface);
    using var muted = new SolidBrush(Theme.MutedText);
    using var gridPen = new Pen(Theme.Border);
    graphics.FillRectangle(surface, chart);
    foreach (var tick in Ticks(frame.Scale))
    {
        var y = frame.Y(tick);
        graphics.DrawLine(gridPen, chart.Left, y, chart.Right, y);
        var label = FormatShort(tick);
        var width = graphics.MeasureString(label, Theme.Small).Width;
        graphics.DrawString(label, Theme.Small, muted, chart.Left - width - 6, y - 8);
    }
    const string ScaleNote = "symmetric log scale";
    graphics.DrawString(ScaleNote, Theme.Small, muted, chart.Right - graphics.MeasureString(ScaleNote, Theme.Small).Width - 4, chart.Bottom - 18);
}

/// <summary>
/// Draws a line's condition as a threshold across the chart, with the side where it holds
/// shaded, and its mirror point (n / 2) as a dashed line if it's a mirror.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="frame">The chart.</param>
/// <param name="instruction">The line.</param>
/// <param name="colour">The condition's colour.</param>
/// <param name="opacity">How strongly to draw it, 0 to 1.</param>
/// <param name="showMirror">Whether to draw the mirror point.</param>
static void DrawLineGuides(Graphics graphics, ChartFrame frame, Instruction instruction, Color colour, double opacity, bool showMirror)
{
    var chart = frame.Chart;
    var alpha = (int)(255 * Math.Clamp(opacity, 0, 1));
    if (instruction.Condition is { } condition)
    {
        var y = frame.ClampY(condition.Limit);
        var holds = condition.Comparison == Comparison.Less
            ? RectangleF.FromLTRB(chart.Left, y, chart.Right, chart.Bottom)
            : RectangleF.FromLTRB(chart.Left, chart.Top, chart.Right, y);
        using var shade = new SolidBrush(Color.FromArgb(alpha * 28 / 255, colour));
        graphics.FillRectangle(shade, holds);
        using var threshold = new Pen(Color.FromArgb(alpha, colour), 1.5f) { DashStyle = DashStyle.Dash };
        graphics.DrawLine(threshold, chart.Left, y, chart.Right, y);
        using var label = new SolidBrush(Color.FromArgb(alpha, colour));
        graphics.DrawString(condition.Text + frame.OffChart(condition.Limit), Theme.Small, label, chart.Left + 6,
            y + (condition.Comparison == Comparison.Less ? 2 : -16));
    }
    if (showMirror && instruction.Operation == Operation.Mirror)
    {
        var mirror = instruction.Value / 2.0;
        var y = frame.ClampY(mirror);
        using var mirrorPen = new Pen(Color.FromArgb(alpha, Theme.Part2), 1.5f) { DashStyle = DashStyle.DashDot };
        graphics.DrawLine(mirrorPen, chart.Left, y, chart.Right, y);
        using var label = new SolidBrush(Color.FromArgb(alpha, Theme.Part2));
        graphics.DrawString($"mirror at {FormatShort(mirror)}{frame.OffChart(mirror)}", Theme.Small, label, chart.Right - 170, y - 16);
    }
}

/// <summary>
/// Part 1: acc after each line, line by line. For the line being run, its condition is drawn
/// as a threshold with the side where it holds shaded, then acc moves: sliding, or mirrored
/// through the mirror point. Below the chart, the line and what it did.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="frame">The chart.</param>
/// <param name="position">How many lines have been run (fractional).</param>
/// <param name="info">Where the text below the chart goes.</param>
static void DrawForwards(Graphics graphics, VisualisationData data, ChartFrame frame, double position, PointF info)
{
    var trace = data.Trace;
    position = Math.Min(position, trace.Length);
    var current = Math.Min((int)position, trace.Length - 1);
    var progress = position >= trace.Length ? 1 : position - current;
    var running = position < trace.Length;
    var now = trace[current];
    var decided = progress >= DecideUntil;
    var moved = Ease(Math.Clamp((progress - DecideUntil) / (MoveUntil - DecideUntil), 0, 1));
    if (running)
    {
        var fade = 1 - Math.Clamp((progress - MoveUntil) / (1 - MoveUntil), 0, 1);
        DrawLineGuides(graphics, frame, now.Instruction, decided && !now.Applied ? Theme.MutedText : Theme.Part1, fade,
            showMirror: now.Applied && decided);
    }

    // The history: a segment per line, blue where it applied and grey where it was skipped.
    using var appliedPen = new Pen(Theme.Part1, 2);
    using var skippedPen = new Pen(Theme.Neutral, 2);
    using var appliedDot = new SolidBrush(Theme.Part1);
    using var skippedDot = new SolidBrush(Theme.Neutral);
    var dot = Math.Clamp(frame.Chart.Width / trace.Length * 0.35f, 1.5f, 4f);
    for (var i = 0; i < (int)position; i++)
    {
        var line = trace[i];
        graphics.DrawLine(line.Applied ? appliedPen : skippedPen, frame.X(i), frame.Y(line.Before), frame.X(i + 1), frame.Y(line.After));
        graphics.FillEllipse(line.Applied ? appliedDot : skippedDot, frame.X(i + 1) - dot, frame.Y(line.After) - dot, 2 * dot, 2 * dot);
    }

    // The marker: acc, moving in a straight line on screen along the current line.
    var scale = frame.Scale;
    var markerScaled = running ? scale.Of(now.Before) + (scale.Of(now.After) - scale.Of(now.Before)) * moved : scale.Of(trace[^1].After);
    var markerLine = running ? current + moved : trace.Length;
    if (running && moved > 0)
    {
        graphics.DrawLine(now.Applied ? appliedPen : skippedPen, frame.X(current), frame.Y(now.Before), frame.X(markerLine), frame.ScaledY(markerScaled));
    }
    var (markerX, markerY) = (frame.X(markerLine), frame.ScaledY(markerScaled));
    using var markerBrush = new SolidBrush(running && decided && !now.Applied ? Theme.MutedText : Theme.Text);
    graphics.FillEllipse(markerBrush, markerX - 6, markerY - 6, 12, 12);
    // Exact values at rest; while moving, the value at the marker's height.
    var valueLabel = !running ? trace[^1].After.ToString("N0")
        : moved <= 0 ? now.Before.ToString("N0")
        : moved >= 1 ? now.After.ToString("N0")
        : Math.Round(scale.ValueAt(markerScaled)).ToString("N0");
    using var text = new SolidBrush(Theme.Text);
    using var muted = new SolidBrush(Theme.MutedText);
    var valueWidth = graphics.MeasureString(valueLabel, Theme.Body).Width;
    var labelX = markerX + 10 + valueWidth > frame.Chart.Right ? markerX - 10 - valueWidth : markerX + 10;
    graphics.DrawString(valueLabel, Theme.Body, text, labelX, markerY - 9);

    // Below the chart: the line being run and what it does.
    if (!running)
    {
        graphics.DrawString($"Part 1 finished: acc = {trace[^1].After:N0}", Theme.Heading, text, info);
        graphics.DrawString($"{trace.Count(line => line.Applied)} of {trace.Length} lines applied, starting from {StartValue:N0}",
            Theme.Body, muted, info.X, info.Y + 26);
        return;
    }
    graphics.DrawString($"Line {now.Instruction.Line} of {trace.Length}:  {now.Instruction.Text}", Theme.Heading, text, info);
    var check = now.Instruction.Condition is { } test
        ? $"Is {now.Before:N0} {(test.Comparison == Comparison.Less ? "<" : ">")} {test.Limit:N0}?  " +
            (decided ? now.Applied ? "Yes, so it applies." : "No, so it's skipped." : "…")
        : "No condition, so it applies.";
    graphics.DrawString(check, Theme.Body, muted, info.X, info.Y + 26);
    if (decided && now.Applied)
    {
        var effect = now.Instruction.Operation == Operation.Add
            ? $"Slide by {now.Instruction.Value:+#,0;-#,0;0}: {now.Before:N0} → {now.After:N0}"
            : $"Mirror about {now.Instruction.Value / 2.0:#,0.#}: {now.Before:N0} → {now.After:N0}";
        using var part1 = new SolidBrush(Theme.Part1);
        graphics.DrawString(effect, Theme.Body, part1, info.X, info.Y + 46);
    }
}

/// <summary>
/// Part 2: running backwards from the target at the last line. For each line run back, a strip
/// in part 2's colour covers every value acc could have had before it, spreading left as copies
/// split and die; part 1's run stays faintly behind. Below the chart, the line and how many
/// values are still possible.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="frame">The chart.</param>
/// <param name="back">How many lines have been run backwards (fractional).</param>
/// <param name="info">Where the text below the chart goes.</param>
static void DrawBackwards(Graphics graphics, VisualisationData data, ChartFrame frame, double back, PointF info)
{
    var lines = data.Trace.Length;
    var done = (int)back;
    var finished = done >= lines;
    var progress = back - done;
    if (!finished)
    {
        DrawLineGuides(graphics, frame, data.Trace[lines - done - 1].Instruction, Theme.Part2, 0.8, showMirror: true);
    }

    // Part 1's run, faintly, for reference.
    using var faint = new Pen(Color.FromArgb(70, Theme.MutedText), 1);
    for (var i = 0; i < lines; i++)
    {
        graphics.DrawLine(faint, frame.X(i), frame.Y(data.Trace[i].Before), frame.X(i + 1), frame.Y(data.Trace[i].After));
    }

    // A strip per layer run back so far; the newest fades in. Every covered bin is filled.
    var width = Math.Max(1.5f, frame.Chart.Width / lines * 0.8f);
    var bins = VisualisationData.CoverageBins;
    var scale = frame.Scale;
    for (var layer = lines; layer >= Math.Max(0, lines - done - 1); layer--)
    {
        var alpha = layer == lines - done - 1 ? progress : 1;
        if (alpha <= 0)
        {
            continue;
        }
        var colour = finished && layer == 0 ? Theme.Part2 : Blend(Theme.Part2, Theme.Surface, 0.25);
        using var strip = new SolidBrush(Color.FromArgb((int)(255 * alpha), colour));
        var x = frame.X(layer) - width / 2;
        foreach (var (from, to) in data.Coverage[layer])
        {
            var yTop = frame.ScaledY(scale.Bottom + (scale.Top - scale.Bottom) * (to + 1) / bins);
            var yBottom = frame.ScaledY(scale.Bottom + (scale.Top - scale.Bottom) * from / bins);
            graphics.FillRectangle(strip, x, yTop, finished && layer == 0 ? width * 2 : width, Math.Max(1.5f, yBottom - yTop));
        }
    }
    using var target = new SolidBrush(Theme.Part2);
    graphics.FillEllipse(target, frame.X(lines) - 5, frame.Y(TargetValue) - 5, 10, 10);

    // Below the chart: the line being run back and what's still possible.
    using var text = new SolidBrush(Theme.Text);
    using var muted = new SolidBrush(Theme.MutedText);
    using var part2 = new SolidBrush(Theme.Part2);
    var layerShown = lines - done;
    var ranges = data.Backwards[layerShown].Ranges.Length;
    if (finished)
    {
        graphics.DrawString($"Part 2 finished: {data.ValuesAlive[0]:N0} starts end at {TargetValue:N0}", Theme.Heading, text, info);
        graphics.DrawString($"in {ranges:N0} ranges, from {data.Backwards[0].Ranges[0].Low:N0} to {data.Backwards[0].Ranges[^1].High:N0}; " +
            $"at most {data.Backwards.Max(layer => layer.Ranges.Length):N0} ranges at once", Theme.Body, muted, info.X, info.Y + 26);
        return;
    }
    var instruction = data.Trace[lines - done - 1].Instruction;
    graphics.DrawString($"Backwards from {TargetValue:N0}, line {instruction.Line}:  {instruction.Text}", Theme.Heading, text, info);
    graphics.DrawString("Before it, acc was the line undone where its condition holds, or the same where its condition fails.",
        Theme.Body, muted, info.X, info.Y + 26);
    graphics.DrawString($"After line {instruction.Line}: {data.ValuesAlive[layerShown]:N0} values in {ranges:N0} ranges",
        Theme.Body, part2, info.X, info.Y + 46);
}

/// <summary>
/// The chart's grid lines on a symmetric log scale: 0 and ±10^k from the linear range up, every
/// second decade if there would be too many.
/// </summary>
/// <param name="scale">The chart's scale.</param>
/// <returns>The values to draw grid lines at.</returns>
static IEnumerable<double> Ticks(SymLogScale scale)
{
    var decades = new List<double>();
    for (var power = Math.Log10(scale.Linear); power <= 19; power++)
    {
        decades.Add(Math.Pow(10, power));
    }
    var ticks = decades.SelectMany(size => new[] { size, -size }).Append(0)
        .Where(value => scale.Of(value) >= scale.Bottom && scale.Of(value) <= scale.Top).Order().ToList();
    return ticks.Count > MaxTicks ? ticks.Where(value => value == 0 || Math.Round(Math.Log10(Math.Abs(value))) % 2 == 0) : ticks;
}

/// <summary>A value in a few characters: 4.4T, 870M, 25k.</summary>
static string FormatShort(double value)
{
    var size = Math.Abs(value);
    return size >= 1e12 ? $"{value / 1e12:0.##}T"
        : size >= 1e9 ? $"{value / 1e9:0.##}B"
        : size >= 1e6 ? $"{value / 1e6:0.##}M"
        : size >= 1e4 ? $"{value / 1e3:0.##}k"
        : $"{value:0.#}";
}

/// <summary>Mixes two colours.</summary>
/// <param name="from">The colour at 0.</param>
/// <param name="to">The colour at 1.</param>
/// <param name="amount">How far from <paramref name="from"/> to <paramref name="to"/>.</param>
/// <returns>The mixed colour.</returns>
static Color Blend(Color from, Color to, double amount) => Color.FromArgb(
    (int)(from.R + (to.R - from.R) * amount),
    (int)(from.G + (to.G - from.G) * amount),
    (int)(from.B + (to.B - from.B) * amount));

/// <summary>Smooth start and stop for movement, 0 to 1.</summary>
static double Ease(double t) => t * t * (3 - 2 * t);
#endif

/// <summary>What an instruction does to acc.</summary>
enum Operation
{
    /// <summary><c>acc = acc + n</c>: a slide by n.</summary>
    Add,

    /// <summary><c>acc = n - acc</c>: a mirror about n / 2.</summary>
    Mirror,
}

/// <summary>How a condition compares acc.</summary>
enum Comparison { Less, Greater }

/// <summary>A condition on an instruction: <c>if acc &lt; n</c> or <c>if acc &gt; n</c>.</summary>
/// <param name="Comparison">Less or greater.</param>
/// <param name="Limit">The value compared with.</param>
record Condition(Comparison Comparison, long Limit)
{
    /// <summary>Whether the condition holds for a value of acc.</summary>
    public bool Holds(long acc) => Comparison == Comparison.Less ? acc < Limit : acc > Limit;

    /// <summary>Every value for which the condition holds.</summary>
    public ValueRange Holding => Comparison == Comparison.Less ? new(long.MinValue, Limit - 1) : new(Limit + 1, long.MaxValue);

    /// <summary>Every value for which the condition fails.</summary>
    public ValueRange Failing => Comparison == Comparison.Less ? new(Limit, long.MaxValue) : new(long.MinValue, Limit);

    /// <summary>The condition as written.</summary>
    public string Text => $"if acc {(Comparison == Comparison.Less ? "<" : ">")} {Limit}";
}

/// <summary>One line of the program.</summary>
/// <param name="Line">Its line number, from 1.</param>
/// <param name="Operation">A slide or a mirror.</param>
/// <param name="Value">The n in <c>acc + n</c> or <c>n - acc</c>.</param>
/// <param name="Condition">When it applies, or null for always.</param>
/// <param name="Text">The line as written.</param>
record Instruction(int Line, Operation Operation, long Value, Condition? Condition, string Text)
{
    /// <summary>acc after the instruction, if it applies.</summary>
    public long Apply(long acc) => checked(Operation == Operation.Add ? acc + Value : Value - acc);

    /// <summary>acc before the instruction, if it applied: a slide back, or the same mirror again.</summary>
    public long Undo(long acc) => checked(Operation == Operation.Add ? acc - Value : Value - acc);

    /// <summary>A range of values before the instruction, if it applied to them all.</summary>
    public ValueRange Undo(ValueRange after) => Operation == Operation.Add
        ? new(Undo(after.Low), Undo(after.High))
        : new(Undo(after.High), Undo(after.Low));
}

/// <summary>One line of a run.</summary>
/// <param name="Instruction">The line.</param>
/// <param name="Before">acc before it.</param>
/// <param name="After">acc after it.</param>
/// <param name="Applied">Whether its condition held, so it changed acc.</param>
record Step(Instruction Instruction, long Before, long After, bool Applied);

/// <summary>A range of whole numbers, both ends included.</summary>
/// <param name="Low">The lowest.</param>
/// <param name="High">The highest.</param>
readonly record struct ValueRange(long Low, long High)
{
    /// <summary>How many numbers it holds.</summary>
    public long Count => checked(High - Low + 1);

    /// <summary>The numbers in both ranges, or null if none.</summary>
    public ValueRange? Intersect(ValueRange other)
    {
        var (low, high) = (Math.Max(Low, other.Low), Math.Min(High, other.High));
        return low <= high ? new ValueRange(low, high) : null;
    }

    /// <summary>The range written out: a single number, or low–high.</summary>
    public string Text => Low == High ? Low.ToString("N0") : $"{Low:N0}–{High:N0}";
}

/// <summary>
/// Part of a range of candidates before a line, running backwards, and where it came from.
/// </summary>
/// <param name="Range">The values before the line.</param>
/// <param name="FromLow">Where the line takes <c>Range.Low</c> (above <see cref="FromHigh"/> for a mirror).</param>
/// <param name="FromHigh">Where the line takes <c>Range.High</c>.</param>
/// <param name="Parent">The range after the line it came from, by index.</param>
/// <param name="Applied">Whether the line applied to these values (or skipped them).</param>
readonly record struct Piece(ValueRange Range, long FromLow, long FromHigh, int Parent, bool Applied);

/// <summary>Part 2's candidates before one line, running backwards.</summary>
/// <param name="Ranges">The candidates, merged into ranges that neither overlap nor touch.</param>
/// <param name="Pieces">The pieces they were merged from, each from a range after the line.</param>
record BackwardLayer(ValueRange[] Ranges, Piece[] Pieces);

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
/// <param name="Trace">The program's run: a step per line.</param>
/// <param name="Backwards">Part 2's candidates before each line, running backwards from the target.</param>
record VisualisationData(Step[] Trace, BackwardLayer[] Backwards)
{
#if WINDOWS
    /// <summary>How finely part 2's coverage strips are worked out: this many bins down the chart.</summary>
    public const int CoverageBins = 1200;

    /// <summary>The chart's scale: fitted to part 1's values and every range part 2 finds.</summary>
    public SymLogScale Scale => field ??= SymLogScale.Fit(
        [.. Trace.Select(step => step.After).Prepend(Trace.Length == 0 ? 0 : Trace[0].Before)],
        Backwards.SelectMany(layer => layer.Ranges).SelectMany(range => new[] { range.Low, range.High }));

    /// <summary>How many values part 2 has alive before each line.</summary>
    public long[] ValuesAlive => field ??= [.. Backwards.Select(layer => layer.Ranges.Aggregate(0L, (total, range) => checked(total + range.Count)))];

    /// <summary>
    /// For each of part 2's layers, the bins of the chart's height that hold any of its values,
    /// as runs of bins; worked out once, as the last layers have over 100,000 ranges.
    /// </summary>
    public (int From, int To)[][] Coverage => field ??= [.. Backwards.Select(layer =>
    {
        var covered = new bool[CoverageBins];
        foreach (var range in layer.Ranges)
        {
            var (from, to) = (Scale.BinOf(range.Low, CoverageBins), Scale.BinOf(range.High, CoverageBins));
            Array.Fill(covered, true, from, to - from + 1);
        }
        var runs = new List<(int From, int To)>();
        for (var bin = 0; bin < CoverageBins; bin++)
        {
            if (covered[bin] && (bin == 0 || !covered[bin - 1]))
            {
                runs.Add((bin, bin));
            }
            if (covered[bin])
            {
                runs[^1] = (runs[^1].From, bin);
            }
        }
        return runs.ToArray();
    })];
#endif
}

#if WINDOWS
/// <summary>
/// A symmetric log scale: decades either side of 0, linear within ±<see cref="Linear"/> of it,
/// so values from hundreds to hundreds of trillions, positive and negative, all show.
/// </summary>
/// <param name="Linear">How far either side of 0 the scale is linear.</param>
/// <param name="Bottom">The scaled value at the bottom of the chart.</param>
/// <param name="Top">The scaled value at the top of the chart.</param>
record SymLogScale(double Linear, double Bottom, double Top)
{
    /// <summary>A value's height on the scale.</summary>
    public double Of(double value) => Math.Sign(value) * Math.Log10(1 + Math.Abs(value) / Linear);

    /// <summary>The value at a height on the scale.</summary>
    public double ValueAt(double scaled) => Math.Sign(scaled) * (Math.Pow(10, Math.Abs(scaled)) - 1) * Linear;

    /// <summary>Which of some equal bins, from the bottom of the chart, a value falls in.</summary>
    public int BinOf(double value, int bins) => Math.Clamp((int)((Of(value) - Bottom) / (Top - Bottom) * bins), 0, bins - 1);

    /// <summary>
    /// A scale for some values. It's linear to a decade below the size of a typical small value
    /// (the tenth smallest of the sizes), so the values fill the chart instead of empty decades
    /// near 0, and it reaches a little past the lowest and highest values.
    /// </summary>
    /// <param name="typical">The values that set the linear range.</param>
    /// <param name="others">More values the chart must reach.</param>
    /// <returns>The scale.</returns>
    public static SymLogScale Fit(long[] typical, IEnumerable<long> others)
    {
        var sizes = typical.Select(value => Math.Abs((double)value)).Where(size => size > 0).Order().ToArray();
        var linear = sizes.Length == 0 ? 1 : Math.Max(1, Math.Pow(10, Math.Floor(Math.Log10(sizes[sizes.Length / 10])) - 1));
        var all = typical.Concat(others).ToArray();
        var scale = new SymLogScale(linear, 0, 0);
        var (low, high) = (scale.Of(all.Min()), scale.Of(all.Max()));
        var pad = Math.Max(0.1, (high - low) * 0.06);
        return scale with { Bottom = low - pad, Top = high + pad };
    }
}

/// <summary>Where the chart is, and its scales across and up.</summary>
/// <param name="Chart">The chart's area.</param>
/// <param name="Scale">Its scale up.</param>
/// <param name="Lines">The program's lines, across.</param>
record ChartFrame(RectangleF Chart, SymLogScale Scale, int Lines)
{
    /// <summary>The x of a point after some lines (fractional).</summary>
    public float X(double line) => Chart.Left + (float)(line / Lines * Chart.Width);

    /// <summary>The y of a height on the scale.</summary>
    public float ScaledY(double scaled) => Chart.Bottom - (float)((scaled - Scale.Bottom) / (Scale.Top - Scale.Bottom) * Chart.Height);

    /// <summary>The y of a value.</summary>
    public float Y(double value) => ScaledY(Scale.Of(value));

    /// <summary>The y of a value, kept on the chart.</summary>
    public float ClampY(double value) => Math.Clamp(Y(value), Chart.Top, Chart.Bottom);

    /// <summary>A note for a line drawn at the chart's edge because its value is beyond it.</summary>
    public string OffChart(double value) =>
        Scale.Of(value) > Scale.Top ? "  (above the chart)" : Scale.Of(value) < Scale.Bottom ? "  (below the chart)" : "";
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
