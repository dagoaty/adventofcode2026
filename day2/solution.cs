#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 2
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh 2` from the repository root builds day2/publish/day2.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.

#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 2";

// The track's letters, in order. It repeats forever: after the last letter comes the first.
const string Track = "roygbv";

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
/// <returns>Both answers, and both walks: part 1's in the given order, part 2's in the best arrangement.</returns>
static Result Solve(string filename, bool debug)
{
    var program = ParseInput(filename);
    var arrangement = BestArrangement(program);
    if (debug)
    {
        Console.WriteLine($"Loaded a program of {program.Length} stops");
        Console.WriteLine($"Best arrangement: {DescribeArrangement(arrangement)}");
    }
    var given = MakeWalk(program);
    var arranged = MakeWalk(arrangement);
    return new Result(
        TotalHops(given, $"{program.Length} stops in the given order"),
        TotalHops(arranged, $"Rearranged: {DescribeArrangement(arrangement)}"),
        new VisualisationData(given, arranged));
}

/// <summary>Reads the puzzle input: one line, the program's letters.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The program, without its trailing newline.</returns>
static string ParseInput(string filename) => File.ReadAllText(filename).Trim();

/// <summary>Walks a program, recording everything the answers and visualisations need.</summary>
/// <param name="program">The stops to visit, in order.</param>
/// <returns>The walk: its hops per stop, running distances and hop histogram.</returns>
static Walk MakeWalk(string program)
{
    var hops = WalkProgram(program);
    var distances = new long[hops.Length + 1];
    for (var stop = 0; stop < hops.Length; stop++)
    {
        distances[stop + 1] = distances[stop] + hops[stop];
    }
    return new Walk(program, hops, distances, CountStopsByHops(hops));
}

/// <summary>Follows the program along the track, starting on its first letter.</summary>
/// <param name="program">The stops to visit, in order.</param>
/// <returns>How many hops each stop took, in program order: always 1 to the track's length.</returns>
static int[] WalkProgram(string program)
{
    var hops = new int[program.Length];
    var position = 0;
    for (var stop = 0; stop < program.Length; stop++)
    {
        var target = Track.IndexOf(program[stop]);
        hops[stop] = HopsForward(position, target);
        position = target;
    }
    return hops;
}

/// <summary>
/// The forward distance from one track position to the next stop. Every stop moves at least
/// one hop, so a stop on the current letter is a full lap rather than zero.
/// </summary>
/// <param name="from">The current position on the track.</param>
/// <param name="to">The position of the next stop.</param>
/// <returns>The hops taken: 1 to the track's length.</returns>
static int HopsForward(int from, int to) =>
    // Adding (length - 1) before the modulo keeps it non-negative, and maps "no move" to the
    // full lap: the result is 0 to length - 1, then + 1 makes it 1 to length.
    (to - from + Track.Length - 1) % Track.Length + 1;

/// <summary>
/// Rearranges the program's letters to take the most hops. Each stop costs a full lap minus
/// how far the next letter is behind the current one, so the total is (stops × track length)
/// minus all those backward steps. Repeating a letter costs no backward steps, so each letter's
/// copies go together; visiting the groups backwards from the start (r, v, b, g, y, o) makes
/// the backward steps add up to just the distance back to the furthest letter, which every
/// arrangement must cover at least once.
/// </summary>
/// <param name="program">The program's letters, in any order.</param>
/// <returns>The same letters, grouped and in backward track order from the start.</returns>
static string BestArrangement(string program)
{
    var counts = program.CountBy(letter => letter).ToDictionary();
    // stepsBack 0 is the start letter itself, then the letter behind it, and so on.
    var backwardOrder = Enumerable.Range(0, Track.Length)
        .Select(stepsBack => Track[(Track.Length - stepsBack) % Track.Length]);
    return string.Concat(backwardOrder.Select(letter => new string(letter, counts.GetValueOrDefault(letter))));
}

/// <summary>Summarises an arrangement as its letter groups, such as "r×3 v×2 o×1".</summary>
/// <param name="arrangement">An arrangement with each letter's copies together.</param>
/// <returns>Each letter with its count, in arrangement order.</returns>
static string DescribeArrangement(string arrangement) =>
    string.Join(" ", arrangement.CountBy(letter => letter).Select(group => $"{group.Key}×{group.Value}"));

/// <summary>Totals the hops for a walk.</summary>
/// <param name="walk">The walk.</param>
/// <param name="detail">How the walk was made, shown with the answer.</param>
/// <returns>The total hops: the distance after the last stop.</returns>
static Answer TotalHops(Walk walk, string detail) => new(walk.Distances[^1].ToString(), detail);

/// <summary>Counts how many stops took each number of hops.</summary>
/// <param name="hops">The hops each stop took.</param>
/// <returns>Indexed by hops - 1: the number of stops that took 1 hop, 2 hops, and so on.</returns>
static int[] CountStopsByHops(int[] hops)
{
    var stopsByHops = new int[Track.Length];
    foreach (var hop in hops)
    {
        stopsByHops[hop - 1]++;
    }
    return stopsByHops;
}

/// <summary>Describes a quantity, such as "1 hop" or "6 hops".</summary>
/// <param name="count">How many.</param>
/// <param name="unit">What is counted, in the singular.</param>
/// <returns>The count with the unit, plural unless the count is 1.</returns>
static string Quantity(long count, string unit) => count == 1 ? $"1 {unit}" : $"{count} {unit}s";

#if !WINDOWS
// The longest bar in the console histogram, in characters.
const int ConsoleBarWidth = 50;

/// <summary>Describes one histogram bar: its stops, and the hops they add to its part's total.</summary>
/// <param name="hops">The bar's number of hops per stop.</param>
/// <param name="stops">How many stops took that many hops.</param>
/// <returns>Text such as "412 stops = 1236 hops".</returns>
static string BarTotals(int hops, int stops) => $"{Quantity(stops, "stop")} = {Quantity((long)stops * hops, "hop")}";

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
/// Prints a histogram of hop sizes with two bars per size, the given order (part 1) and the
/// best arrangement (part 2). Bars are as long as their number of stops, scaled so the longest
/// is <c>ConsoleBarWidth</c>, followed by the hops they add up to.
/// </summary>
/// <param name="data">The two walks.</param>
static void PrintVisualisation(VisualisationData data)
{
    var maxStops = Math.Max(1, Math.Max(data.Given.StopsByHops.Max(), data.Arranged.StopsByHops.Max()));
    Console.WriteLine("Hop sizes: given order (part 1) and best arrangement (part 2)");
    for (var index = 0; index < Track.Length; index++)
    {
        var hops = index + 1;
        PrintBar(Quantity(hops, "hop"), "given", hops, data.Given.StopsByHops[index], maxStops);
        PrintBar("", "best", hops, data.Arranged.StopsByHops[index], maxStops);
    }
    Console.WriteLine();
}

/// <summary>Prints one bar of the console histogram.</summary>
/// <param name="hopLabel">The hop size, on its first bar only.</param>
/// <param name="series">Which walk the bar is for.</param>
/// <param name="hops">The bar's number of hops per stop.</param>
/// <param name="stops">How many stops took that many hops.</param>
/// <param name="maxStops">The longest bar's number of stops, for scaling.</param>
static void PrintBar(string hopLabel, string series, int hops, int stops, int maxStops)
{
    // Round up, so a bar with any stops always shows at least one block.
    var barLength = (stops * ConsoleBarWidth + maxStops - 1) / maxStops;
    Console.WriteLine(
        $"{hopLabel,-6} {series,-5} │{new string('█', barLength).PadRight(ConsoleBarWidth)} {BarTotals(hops, stops)}");
}
#endif

#if WINDOWS
// Layout of the race, in 96-DPI pixels.
const int RaceMargin = 20;
const int RaceMinHeight = 440;
const float RingThickness = 22;
const float RingGap = 18;
const float SegmentGapDegrees = 2.5f;
const float RunnerRadius = 8;
// How far a runner bounces off its ring mid-hop: outward on the outer ring, inward on the inner.
const float HopHeight = 15;
const float BeadSize = 14;
const float BeadSpacing = 20;
const float BeadRowHeight = 34;
const float BeadLabelWidth = 60;
const float ScoreboardRowHeight = 128;
// How far behind its runner a trail reaches, in hops, and how many pieces fade it out.
const double TrailLength = 1.5;
const int TrailPieces = 16;

/// <summary>The race animates one stop per step.</summary>
/// <param name="data">The two walks.</param>
/// <returns>The number of stops: both walks have the same.</returns>
static int AnimationSteps(VisualisationData data) => data.Given.Program.Length;

/// <summary>Both answers so far: each walk's hops after the stops reached, as its scoreboard shows.</summary>
/// <param name="data">The two walks.</param>
/// <param name="step">How many stops have been reached.</param>
/// <returns>Both walks' hops so far.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step) =>
    (HopsSoFar(data.Given, step), HopsSoFar(data.Arranged, step));

/// <summary>A walk's hops after some of its stops, as a provisional answer.</summary>
/// <param name="walk">The walk.</param>
/// <param name="stops">How many stops have been reached.</param>
/// <returns>The hops so far, with the stops reached as its detail.</returns>
static Answer HopsSoFar(Walk walk, int stops) =>
    new(walk.Distances[stops].ToString(), $"Stop {stops} of {walk.Program.Length}");

/// <summary>The race fits the window, unless the window is too small for it.</summary>
/// <param name="data">The two walks.</param>
/// <param name="available">The visible area, in 96-DPI pixels.</param>
/// <param name="step">Unused: the race is the same size throughout.</param>
/// <returns>The height to draw in, in 96-DPI pixels.</returns>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, RaceMinHeight);

/// <summary>
/// Draws the race: the two walks as runners hopping round rainbow rings (the given order on the
/// outer ring, the best arrangement on the inner), a scoreboard for each, and a strip of each
/// program's stops sliding past.
/// </summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">The two walks.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How far through the program the runners are: stop n is reached at step n.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    (Walk Walk, Color Colour, string Name)[] runners =
        [(data.Given, Theme.Part1, "given order"), (data.Arranged, Theme.Part2, "best arrangement")];

    // The bead strips sit along the bottom; the rings fill a square above them on the left,
    // with the scoreboard to their right.
    var beadsTop = bounds.Height - RaceMargin - runners.Length * BeadRowHeight;
    var ringArea = Math.Min(beadsTop - RaceMargin * 2, bounds.Width * 0.55f);
    var centre = new PointF(RaceMargin + ringArea / 2, beadsTop / 2f);
    var outerRadius = ringArea / 2 - RingThickness / 2 - HopHeight - RunnerRadius;

    var positions = runners.Select(runner => PositionAt(runner.Walk, step)).ToArray();
    for (var index = 0; index < runners.Length; index++)
    {
        var radius = outerRadius - index * (RingThickness + RingGap);
        DrawRing(graphics, centre, radius, runners[index].Walk, positions[index]);
        DrawTrail(graphics, centre, radius, runners[index].Colour, positions[index]);
    }
    // Runners last, so neither ring is drawn over them.
    for (var index = 0; index < runners.Length; index++)
    {
        var radius = outerRadius - index * (RingThickness + RingGap);
        var bounceDirection = index == 0 ? 1 : -1;
        DrawRunner(graphics, centre, radius, bounceDirection, runners[index].Colour, positions[index]);
    }

    var boardLeft = centre.X + ringArea / 2 + 28;
    var boardTop = centre.Y - runners.Length * ScoreboardRowHeight / 2;
    for (var index = 0; index < runners.Length; index++)
    {
        var (walk, colour, name) = runners[index];
        var ring = index == 0 ? "outer ring" : "inner ring";
        DrawScore(
            graphics, new PointF(boardLeft, boardTop + index * ScoreboardRowHeight),
            $"Part {index + 1} · {name}", ring, colour, walk, positions[index]);
    }

    for (var index = 0; index < runners.Length; index++)
    {
        var row = new RectangleF(RaceMargin, beadsTop + index * BeadRowHeight, bounds.Width - RaceMargin * 2, BeadRowHeight);
        DrawBeads(graphics, row, $"Part {index + 1}", runners[index].Walk, step);
    }
}

/// <summary>Where a walk's runner is at an animation step.</summary>
/// <param name="walk">The walk.</param>
/// <param name="step">The animation step: stop n is reached at step n.</param>
/// <returns>The stops completed, how far through the next hop, and the distance travelled.</returns>
static RacePosition PositionAt(Walk walk, double step)
{
    var stops = walk.Program.Length;
    var completed = Math.Clamp((int)Math.Floor(step), 0, stops);
    var progress = completed < stops ? step - completed : 0;
    // Ease in and out of each hop, so the runner takes off and lands rather than sliding.
    var eased = progress * progress * (3 - 2 * progress);
    var distance = walk.Distances[completed] + (completed < stops ? eased * walk.Hops[completed] : 0);
    return new RacePosition(completed, progress, distance);
}

/// <summary>
/// The point at a distance along a ring. Distance counts in hops from the start letter at the
/// top, clockwise, so one hop is a sixth of the way round.
/// </summary>
/// <param name="centre">The ring's centre.</param>
/// <param name="radius">The ring's radius.</param>
/// <param name="distance">Hops from the start, possibly fractional.</param>
/// <returns>The point on the ring.</returns>
static PointF PointOnRing(PointF centre, float radius, double distance)
{
    var radians = DegreesAlongRing(distance) * Math.PI / 180;
    return new PointF((float)(centre.X + radius * Math.Cos(radians)), (float)(centre.Y + radius * Math.Sin(radians)));
}

/// <summary>The angle for a distance along a ring, as GDI+ measures it: clockwise from 3 o'clock.</summary>
/// <param name="distance">Hops from the start letter, which is at 12 o'clock.</param>
/// <returns>The angle in degrees.</returns>
static float DegreesAlongRing(double distance) => (float)(distance * 360 / Track.Length - 90);

/// <summary>The colour each track letter stands for: red, orange, yellow, green, blue, violet.</summary>
/// <param name="position">The letter's position on the track.</param>
/// <returns>Its colour.</returns>
static Color TrackColour(int position) => position switch
{
    0 => Color.FromArgb(0xE5, 0x39, 0x35),
    1 => Color.FromArgb(0xFB, 0x8C, 0x00),
    2 => Color.FromArgb(0xFD, 0xD8, 0x35),
    3 => Color.FromArgb(0x43, 0xA0, 0x47),
    4 => Color.FromArgb(0x1E, 0x88, 0xE5),
    _ => Color.FromArgb(0x8E, 0x24, 0xAA),
};

/// <summary>
/// Draws a ring of the track's six letters in their colours, softened, with the letter the
/// runner last landed on lit up and fading as it sets off again.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="centre">The ring's centre.</param>
/// <param name="radius">The radius of the ring's middle.</param>
/// <param name="walk">The walk on this ring.</param>
/// <param name="position">Where its runner is.</param>
static void DrawRing(Graphics graphics, PointF centre, float radius, Walk walk, RacePosition position)
{
    const int RestingAlpha = 90;
    var landed = position.CompletedStops > 0 ? Track.IndexOf(walk.Program[position.CompletedStops - 1]) : -1;
    var glow = 1 - position.HopProgress;
    var circle = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
    var segmentDegrees = 360f / Track.Length;
    using var letterFont = new Font("Segoe UI Semibold", 12, GraphicsUnit.Pixel);
    using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };

    for (var letter = 0; letter < Track.Length; letter++)
    {
        var alpha = letter == landed ? (int)(RestingAlpha + (255 - RestingAlpha) * glow) : RestingAlpha;
        using var pen = new Pen(Color.FromArgb(alpha, TrackColour(letter)), RingThickness);
        // Each letter's segment is centred on its position, with a small gap either side.
        graphics.DrawArc(
            pen, circle, DegreesAlongRing(letter) - segmentDegrees / 2 + SegmentGapDegrees / 2,
            segmentDegrees - SegmentGapDegrees);

        var labelCentre = PointOnRing(centre, radius, letter);
        // Dark letters on the pale resting colours; white on a lit-up segment, except yellow.
        var lit = alpha > 170 && Track[letter] != 'y';
        using var labelBrush = new SolidBrush(lit ? Color.White : Theme.Text);
        graphics.DrawString(
            Track[letter].ToString(), letterFont, labelBrush,
            new RectangleF(labelCentre.X - 10, labelCentre.Y - 10, 20, 20), centred);
    }
}

/// <summary>Draws the fading trail behind a runner, along the middle of its ring.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="centre">The ring's centre.</param>
/// <param name="radius">The radius of the ring's middle.</param>
/// <param name="colour">The runner's colour.</param>
/// <param name="position">Where the runner is.</param>
static void DrawTrail(Graphics graphics, PointF centre, float radius, Color colour, RacePosition position)
{
    var trailStart = Math.Max(0, position.Distance - TrailLength);
    var length = position.Distance - trailStart;
    if (length <= 0)
    {
        return;
    }
    var circle = new RectangleF(centre.X - radius, centre.Y - radius, radius * 2, radius * 2);
    var pieceDegrees = (float)(length / TrailPieces * 360 / Track.Length);
    for (var piece = 0; piece < TrailPieces; piece++)
    {
        // Faintest at the tail, strongest just behind the runner.
        using var pen = new Pen(Color.FromArgb(180 * (piece + 1) / TrailPieces, colour), 6);
        graphics.DrawArc(pen, circle, DegreesAlongRing(trailStart + length * piece / TrailPieces), pieceDegrees);
    }
}

/// <summary>Draws a runner on its ring, bouncing off it mid-hop.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="centre">The ring's centre.</param>
/// <param name="radius">The radius of the ring's middle.</param>
/// <param name="bounceDirection">1 to bounce outward, -1 inward.</param>
/// <param name="colour">The runner's colour.</param>
/// <param name="position">Where the runner is.</param>
static void DrawRunner(Graphics graphics, PointF centre, float radius, int bounceDirection, Color colour, RacePosition position)
{
    var bounce = (float)(Math.Sin(Math.PI * position.HopProgress) * HopHeight) * bounceDirection;
    var point = PointOnRing(centre, radius + bounce, position.Distance);
    using var outline = new SolidBrush(Color.White);
    using var fill = new SolidBrush(colour);
    const float OutlineWidth = 2.5f;
    graphics.FillEllipse(
        outline, point.X - RunnerRadius - OutlineWidth, point.Y - RunnerRadius - OutlineWidth,
        (RunnerRadius + OutlineWidth) * 2, (RunnerRadius + OutlineWidth) * 2);
    graphics.FillEllipse(fill, point.X - RunnerRadius, point.Y - RunnerRadius, RunnerRadius * 2, RunnerRadius * 2);
}

/// <summary>Draws one runner's scoreboard: its hops so far, laps and stops.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="origin">The scoreboard's top left.</param>
/// <param name="heading">Which part and walk it is.</param>
/// <param name="ring">Which ring it's on.</param>
/// <param name="colour">The runner's colour.</param>
/// <param name="walk">The walk.</param>
/// <param name="position">Where the runner is.</param>
static void DrawScore(Graphics graphics, PointF origin, string heading, string ring, Color colour, Walk walk, RacePosition position)
{
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var colourBrush = new SolidBrush(colour);
    var (x, y) = (origin.X, origin.Y);
    var stops = walk.Program.Length;

    graphics.FillEllipse(colourBrush, x, y + 5, 10, 10);
    graphics.DrawString(heading, Theme.Body, textBrush, x + 16, y);
    var finished = stops > 0 && position.CompletedStops == stops;
    graphics.DrawString(finished ? $"{ring} · finished" : ring, Theme.Small, finished ? colourBrush : mutedBrush, x + 16, y + 19);

    var hops = ((long)Math.Floor(position.Distance)).ToString();
    graphics.DrawString(hops, Theme.Answer, textBrush, x + 10, y + 38);
    var hopsWidth = graphics.MeasureString(hops, Theme.Answer).Width;
    graphics.DrawString("hops", Theme.Body, mutedBrush, x + 10 + hopsWidth, y + 56);

    var laps = (long)(position.Distance / Track.Length);
    graphics.DrawString(
        $"{Quantity(laps, "lap")} · stop {position.CompletedStops} of {stops}", Theme.Small, mutedBrush, x + 16, y + 84);
}

/// <summary>
/// Draws a strip of a walk's stops as beads in their letters' colours, sliding past a marker
/// that sits on the stop just reached. Stops still to come are faded.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="row">The strip's area, label included.</param>
/// <param name="label">The strip's label.</param>
/// <param name="walk">The walk.</param>
/// <param name="step">The animation step: stop n is reached at step n.</param>
static void DrawBeads(Graphics graphics, RectangleF row, string label, Walk walk, double step)
{
    using var textBrush = new SolidBrush(Theme.Text);
    using var leftAligned = new StringFormat { LineAlignment = StringAlignment.Center };
    graphics.DrawString(label, Theme.Small, textBrush, new RectangleF(row.X, row.Y, BeadLabelWidth, row.Height), leftAligned);

    var strip = new RectangleF(row.X + BeadLabelWidth, row.Y, row.Width - BeadLabelWidth, row.Height);
    var marker = strip.X + strip.Width / 2;
    var middle = row.Y + row.Height / 2;
    var state = graphics.Save();
    graphics.SetClip(strip, CombineMode.Intersect);

    // Stop n (bead n - 1) is reached at step n, and sits under the marker at that moment: so
    // the strip slides smoothly by one bead per step.
    var reach = (int)(strip.Width / BeadSpacing / 2) + 2;
    var first = Math.Max(0, (int)step - reach);
    var last = Math.Min(walk.Program.Length - 1, (int)step + reach);
    for (var bead = first; bead <= last; bead++)
    {
        var x = marker + (float)((bead + 1 - step) * BeadSpacing);
        var alpha = bead + 1 <= step ? 255 : 70;
        using var brush = new SolidBrush(Color.FromArgb(alpha, TrackColour(Track.IndexOf(walk.Program[bead]))));
        graphics.FillEllipse(brush, x - BeadSize / 2, middle - BeadSize / 2, BeadSize, BeadSize);
    }
    graphics.Restore(state);

    using var markerPen = new Pen(Theme.Text, 1.5f);
    graphics.DrawEllipse(markerPen, marker - BeadSize / 2 - 3, middle - BeadSize / 2 - 3, BeadSize + 6, BeadSize + 6);
}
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

/// <summary>The data the day's visualisation shows: both walks.</summary>
/// <param name="Given">The program in its given order (part 1).</param>
/// <param name="Arranged">The program's best arrangement (part 2).</param>
record VisualisationData(Walk Given, Walk Arranged);

/// <summary>A program walked along the track.</summary>
/// <param name="Program">The stops, in order.</param>
/// <param name="Hops">How many hops each stop took.</param>
/// <param name="Distances">The total hops after each number of stops: index 0 is the start, 0.</param>
/// <param name="StopsByHops">Indexed by hops - 1: how many stops took 1 hop, 2 hops, and so on.</param>
record Walk(string Program, int[] Hops, long[] Distances, int[] StopsByHops);

#if WINDOWS
/// <summary>Where a runner is in the race.</summary>
/// <param name="CompletedStops">How many stops it has reached.</param>
/// <param name="HopProgress">How far through its next hop, 0 to 1 (0 once finished).</param>
/// <param name="Distance">The hops travelled, fractional mid-hop.</param>
readonly record struct RacePosition(int CompletedStops, double HopProgress, double Distance);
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
