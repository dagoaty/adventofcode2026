#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 7
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh 7` from the repository root builds day7/publish/day7.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.
//
// Every line defines a location: at fixed coordinates, as an offset from another location, or
// halfway between two others. Each part traces a location back through the lines to fixed
// locations, then works forwards to its coordinates: SHOVEL for part 1, X for part 2. X needs
// lines read backwards too, and locations never defined carried as unknowns until they cancel.

using System.Globalization;
using System.Numerics;
using System.Text.RegularExpressions;
#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 7";
/// <summary>The location part 1 asks for.</summary>
const string SoughtPart1 = "SHOVEL";
/// <summary>The location part 2 asks for.</summary>
const string SoughtPart2 = "X";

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
    var equations = ParseInput(filename);
    SearchRun[] runs = [SearchFor(1, SoughtPart1, equations), SearchFor(2, SoughtPart2, equations)];
    var everywhere = LocateEverything(equations);
    var data = new VisualisationData(equations, runs, everywhere);
    return new Result(SolvePart(runs[0]), SolvePart(runs[1]), data);
}

/// <summary>Reads the puzzle input: one line per definition, in one of three forms.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The lines, in input order.</returns>
/// <exception cref="FormatException">A line isn't one of the three forms.</exception>
static IReadOnlyList<Equation> ParseInput(string filename)
{
    var fixedAt = new Regex(@"^(\w+) is at ([+-]?\d+),([+-]?\d+)$");
    var offset = new Regex(@"^(\w+) is ([+-]?\d+),([+-]?\d+) from (\w+)$");
    var midway = new Regex(@"^(\w+) is between (\w+) and (\w+)$");
    static decimal Number(Group group) =>
        decimal.Parse(group.Value, NumberStyles.AllowLeadingSign, CultureInfo.InvariantCulture);

    return File.ReadLines(filename)
        .Select(line => line.Trim())
        .Where(line => line.Length > 0)
        .Select(line =>
            fixedAt.Match(line) is { Success: true } f
                ? new Equation(f.Groups[1].Value, new Fixed(new(Number(f.Groups[2]), Number(f.Groups[3]))))
            : offset.Match(line) is { Success: true } o
                ? new Equation(o.Groups[1].Value, new Offset(new(Number(o.Groups[2]), Number(o.Groups[3])), o.Groups[4].Value))
            : midway.Match(line) is { Success: true } m
                ? new Equation(m.Groups[1].Value, new Midway(m.Groups[2].Value, m.Groups[3].Value))
            : throw new FormatException($"Can't read line: {line}"))
        .ToArray();
}

/// <summary>Searches for one part's location.</summary>
/// <param name="part">The part, 1 or 2.</param>
/// <param name="sought">The location to search for.</param>
/// <param name="equations">The input's lines.</param>
/// <returns>The search, with its steps.</returns>
static SearchRun SearchFor(int part, string sought, IReadOnlyList<Equation> equations)
{
    var search = new Locator(equations);
    search.Locate(sought);
    return new SearchRun(part, sought, search);
}

/// <summary>
/// Locates every location that can be located, for the map, and checks the input is
/// consistent: every line is solved together, and two lines that disagree stop it.
/// </summary>
/// <param name="equations">The input's lines.</param>
/// <returns>The position of every location that can be worked out.</returns>
/// <exception cref="InvalidOperationException">Two lines disagree.</exception>
static IReadOnlyDictionary<string, Position> LocateEverything(IReadOnlyList<Equation> equations)
{
    var locator = new Locator(equations);
    foreach (var name in locator.Names.ToArray())
    {
        locator.Locate(name);
    }
    locator.EquateEverything();
    return locator.Located;
}

/// <summary>A part's answer: where its location is.</summary>
/// <param name="run">The part's search.</param>
/// <returns>The coordinates as <c>x,y</c>, or "—" if the input doesn't mention the location.</returns>
/// <exception cref="InvalidOperationException">The location is mentioned but can't be located.</exception>
static Answer SolvePart(SearchRun run)
{
    var search = run.Search;
    if (!search.Mentions(run.Sought))
    {
        return new("—", $"{run.Sought} isn't in the input");
    }
    if (!search.Located.TryGetValue(run.Sought, out var position))
    {
        throw new InvalidOperationException(
            $"{run.Sought} can't be located: it still depends on {string.Join(", ", search.ValueOf(run.Sought).Terms.Keys)}");
    }
    var traced = search.Events.Count(step => step.Kind == SearchStep.Trace);
    var unknowns = search.UnknownCount;
    return new(position.ToString(),
        $"traced {traced} locations" + (unknowns > 0 ? $", carrying {unknowns} as unknowns" : ""));
}

/// <summary>How a line locates a location: its definition, or the whole line if read backwards.</summary>
/// <param name="equation">The line.</param>
/// <param name="name">The location it located.</param>
static string HowLocated(Equation equation, string name) =>
    equation.Subject == name ? equation.Definition.Text : $"since {equation.Text}";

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
/// Prints a summary of the input, then for each part's search a summary and how its location
/// is worked out: a tree back to fixed locations, each with its position and the line used.
/// </summary>
/// <param name="data">What to visualise.</param>
/// <param name="debug">Whether to list how each search's unknowns were solved.</param>
static void PrintVisualisation(VisualisationData data, bool debug)
{
    var equations = data.Equations;
    var defined = equations.Select(equation => equation.Subject).ToHashSet();
    var mentioned = equations.SelectMany(equation => equation.Names).ToHashSet();
    Console.WriteLine(
        $"{equations.Count} lines define {defined.Count} locations: {equations.Count(e => e.Definition is Fixed)} fixed, " +
        $"{equations.Count(e => e.Definition is Offset)} offsets, {equations.Count(e => e.Definition is Midway)} midpoints.");
    Console.WriteLine(
        $"{mentioned.Count - defined.Count} more are mentioned but never defined. Solving every line together " +
        $"locates {data.Everywhere.Count} of the {mentioned.Count}, and no two lines disagree.");

    foreach (var run in data.Shown)
    {
        var search = run.Search;
        int Count(SearchStep kind) => search.Events.Count(step => step.Kind == kind);
        Console.WriteLine();
        Console.WriteLine(
            $"Part {run.Part}, tracing {run.Sought}: traced {Count(SearchStep.Trace)} locations and tried " +
            $"{Count(SearchStep.Try)} lines; located {search.Located.Count}, and carried {search.UnknownCount} as unknowns.");
        if (debug)
        {
            foreach (var binding in search.Bindings.Where(binding => !binding.Value.IsConstant))
            {
                Console.WriteLine($"  {binding.Name} = {binding.Value}   ({binding.Equation.Text})");
            }
        }
        Console.WriteLine($"How {run.Sought} is located ('above' marks a location already shown):");
        PrintBranch(search, run.Sought, "", "", []);
    }
    Console.WriteLine();
}

/// <summary>Prints one location of a derivation tree, then the locations it comes from.</summary>
/// <param name="search">The search that located it.</param>
/// <param name="name">The location to print.</param>
/// <param name="prefix">The tree lines to the left of its branch.</param>
/// <param name="branch">Its branch: <c>├─ </c>, <c>└─ </c>, or empty for the root.</param>
/// <param name="shown">Locations already printed, which aren't expanded again.</param>
static void PrintBranch(Locator search, string name, string prefix, string branch, HashSet<string> shown)
{
    var position = search.Located.TryGetValue(name, out var found) ? found.ToString() : "unknown";
    var hasLine = search.Used.TryGetValue(name, out var equation);
    var note = !shown.Add(name) ? "(above)"
        : hasLine ? HowLocated(equation!, name)
        : search.Located.ContainsKey(name) ? "(pinned when unknowns cancelled)"
        : "(cancels out)";
    Console.WriteLine($"{prefix}{branch}{name} {position}  {note}");
    if (note == "(above)" || !hasLine)
    {
        return;
    }
    var childPrefix = prefix + branch switch { "├─ " => "│  ", "└─ " => "   ", _ => "" };
    var others = equation!.Others(name).ToArray();
    for (var i = 0; i < others.Length; i++)
    {
        PrintBranch(search, others[i], childPrefix, i == others.Length - 1 ? "└─ " : "├─ ", shown);
    }
}
#endif

#if WINDOWS
/// <summary>Steps after each search, for its location's derivation to light up.</summary>
const int FinaleSteps = 80;
/// <summary>Steps of the search over which a newly located location's lines fade to grey.</summary>
const int FadeSteps = 60;
const int StackPanelWidth = 360;
const int StackRowHeight = 24;
const int StackIndent = 10;
const int PanelPadding = 20;
const int MinCanvasHeight = 540;

/// <summary>Each part's search, a step per step, each followed by its finale.</summary>
/// <param name="data">What to visualise.</param>
/// <returns>The number of steps.</returns>
static int AnimationSteps(VisualisationData data) => data.Shown.Sum(PhaseLength);

/// <summary>The steps one part's search takes in the animation.</summary>
static int PhaseLength(SearchRun run) => run.Replay.EventCount + FinaleSteps;

/// <summary>Which search a step of the animation is in.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The animation's position.</param>
/// <returns>The search, the position within it, and the searches already shown.</returns>
static (SearchRun? Run, double Local, List<SearchRun> Before) PhaseAt(VisualisationData data, double step)
{
    var before = new List<SearchRun>();
    foreach (var run in data.Shown)
    {
        if (step < PhaseLength(run) || run == data.Shown[^1])
        {
            return (run, Math.Min(step, PhaseLength(run)), before);
        }
        step -= PhaseLength(run);
        before.Add(run);
    }
    return (null, 0, before);
}

/// <summary>Each part is its location once its search has located it.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The whole steps completed.</param>
/// <returns>Both provisional answers.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    Answer AnswerFor(SearchRun run)
    {
        if (!data.Shown.Contains(run))
        {
            return SolvePart(run);
        }
        var replay = run.Replay;
        var start = data.Shown.TakeWhile(other => other != run).Sum(PhaseLength);
        var done = Math.Clamp(step - start, 0, replay.EventCount);
        return replay.LocatedAt.TryGetValue(run.Sought, out var at) && at < done
            ? new Answer(run.Search.Located[run.Sought].ToString(), "located")
            : new Answer("—", done == 0 ? "not searched yet"
                : $"{replay.LocatedBefore[done]} located, {replay.UnknownsBefore[done]} unknown");
    }
    return (AnswerFor(data.Runs[0]), AnswerFor(data.Runs[1]));
}

/// <summary>The visualisation fits the window, with a minimum height for the search stack.</summary>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, MinCanvasHeight);

/// <summary>
/// Draws the search under way: on the left, the chain of locations being traced back (the
/// recursion's stack), with the line each is trying; on the right, the map, where each
/// location appears as it's worked out forwards, moving in from the locations its line links
/// it to. After each search, everything it located lights up in its part's colour.
/// </summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">What to visualise.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">The animation's position: a step of a search per step, then its finale.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    var (run, local, before) = PhaseAt(data, step);
    if (run is null)
    {
        return;
    }
    var replay = run.Replay;
    var eventIndex = Math.Min((int)local, replay.EventCount);
    var progress = eventIndex < replay.EventCount ? (float)(local - eventIndex) : 0f;
    var finale = (float)Math.Clamp((local - replay.EventCount) / FinaleSteps, 0, 1);
    var stackArea = new Rectangle(bounds.X, bounds.Y, StackPanelWidth, bounds.Height);
    var mapArea = Rectangle.FromLTRB(bounds.X + StackPanelWidth, bounds.Y, bounds.Right, bounds.Bottom);
    DrawStack(graphics, run, stackArea, eventIndex, progress);
    DrawMap(graphics, data, run, before, mapArea, eventIndex, progress, finale);
}

/// <summary>Draws the left panel: counters, then the stack of locations being traced back.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="run">The search under way.</param>
/// <param name="area">The panel's area.</param>
/// <param name="eventIndex">The step of the search under way.</param>
/// <param name="progress">How far through that step, 0 to 1.</param>
static void DrawStack(Graphics graphics, SearchRun run, Rectangle area, int eventIndex, float progress)
{
    var replay = run.Replay;
    float x = area.X + PanelPadding;
    float y = area.Y + PanelPadding;
    using var textBrush = new SolidBrush(PartColour(run.Part));
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString($"Part {run.Part}: tracing back from {run.Sought}", Theme.Heading, textBrush, x, y);
    y += 26;
    graphics.DrawString(
        $"{replay.LocatedBefore[eventIndex]} located · {replay.UnknownsBefore[eventIndex]} unknown · " +
        $"{replay.TriedBefore[eventIndex]} lines tried",
        Theme.Small, mutedBrush, x, y);
    y += 30;

    var width = area.Width - 2 * PanelPadding;
    var stack = replay.StackBefore[eventIndex];
    var current = eventIndex < replay.EventCount ? run.Search.Events[eventIndex] : null;
    // Deep stacks show their top: the rows that fit, with a note of how many are hidden.
    var fits = Math.Max(1, (int)((area.Bottom - PanelPadding - y) / StackRowHeight) - 2);
    var first = Math.Max(0, stack.Length + 1 - fits);
    if (first > 0)
    {
        graphics.DrawString($"… {first} more below {run.Sought}", Theme.Small, mutedBrush, x, y);
        y += StackRowHeight;
    }
    for (var level = first; level < stack.Length; level++)
    {
        var frame = stack[level];
        var note = frame.Trying is { } trying ? HowLocated(trying, frame.Name) : "";
        var colour = Theme.Text;
        var alpha = 1f;
        var emphasis = 0f;
        if (level == stack.Length - 1 && current is not null)
        {
            switch (current.Kind)
            {
                case SearchStep.Try:
                    note = HowLocated(current.Equation!, current.Name);
                    emphasis = 1 - progress;
                    break;
                case SearchStep.Located:
                    (note, colour, alpha, emphasis) = ($"at {current.Position}", FoundColour(), 1 - progress, 1);
                    break;
                case SearchStep.Unresolved:
                    (note, colour, alpha, emphasis) = ("unknown for now", UnknownColour(), 1 - progress, 1);
                    break;
            }
        }
        var indent = (level - first) * StackIndent;
        DrawStackRow(graphics, x + indent, y + (level - first) * StackRowHeight, width - indent,
            frame.Name, note, colour, alpha, emphasis);
    }

    // A step that doesn't stay on the stack shows beneath it: a location starting to be traced,
    // one already known or still unknown, a loop, or a location pinned by unknowns cancelling.
    if (current is not null && current.Kind is not (SearchStep.Try or SearchStep.Located or SearchStep.Unresolved))
    {
        var fade = 1 - progress * progress;
        var (note, colour, alpha) = current.Kind switch
        {
            SearchStep.Trace => ("", Theme.Text, progress),
            SearchStep.Remembered => ($"already at {current.Position}", FoundColour(), fade),
            SearchStep.Pinned => ($"pinned at {current.Position}: unknowns cancel", FoundColour(), fade),
            SearchStep.Loop => ("loops back: an unknown for now", UnknownColour(), fade),
            _ => ("still unknown", UnknownColour(), fade),
        };
        var indent = (stack.Length - first) * StackIndent;
        DrawStackRow(graphics, x + indent, y + (stack.Length - first) * StackRowHeight, width - indent,
            current.Name, note, colour, alpha, current.Kind == SearchStep.Trace ? 0 : 1);
    }
}

/// <summary>Draws one row of the stack: a location's name and what it's trying or found.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="x">The row's left.</param>
/// <param name="y">The row's top.</param>
/// <param name="width">The row's width.</param>
/// <param name="name">The location.</param>
/// <param name="note">The line being tried, or the outcome.</param>
/// <param name="colour">The name's colour.</param>
/// <param name="alpha">The row's opacity, 0 to 1.</param>
/// <param name="emphasis">How strongly to tint the row's background, 0 to 1.</param>
static void DrawStackRow(
    Graphics graphics, float x, float y, float width, string name, string note, Color colour, float alpha, float emphasis)
{
    var opacity = (int)(255 * Math.Clamp(alpha, 0, 1));
    if (emphasis > 0)
    {
        using var tint = new SolidBrush(Color.FromArgb((int)(opacity * 0.15f * emphasis), colour == Theme.Text ? Theme.Part1 : colour));
        graphics.FillRoundedRectangle(tint, new RectangleF(x - 6, y, width + 6, StackRowHeight - 3), new SizeF(6, 6));
    }
    using var nameBrush = new SolidBrush(Color.FromArgb(opacity, colour));
    using var noteBrush = new SolidBrush(Color.FromArgb(opacity, Theme.MutedText));
    graphics.DrawString(name, Theme.Body, nameBrush, x, y + 2);
    graphics.DrawString(note, Theme.Small, noteBrush, x + 64, y + 3);
}

/// <summary>
/// Draws the map: every location that can be located, faint; earlier parts' locations ringed;
/// the search's located locations with the lines they were worked out along; the one being
/// located now, arriving; and in the finale everything the search located in its part's colour.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="run">The search under way.</param>
/// <param name="before">The searches already shown.</param>
/// <param name="area">The map's area.</param>
/// <param name="eventIndex">The step of the search under way.</param>
/// <param name="progress">How far through that step, 0 to 1.</param>
/// <param name="finale">How far through the finale, 0 to 1.</param>
static void DrawMap(Graphics graphics, VisualisationData data, SearchRun run, IReadOnlyList<SearchRun> before,
    Rectangle area, int eventIndex, float progress, float finale)
{
    var replay = run.Replay;
    var search = run.Search;
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString("Working forwards", Theme.Heading, textBrush, area.X + PanelPadding, area.Y + PanelPadding);
    graphics.DrawString("x across, y down; grey dots: every location that can be located", Theme.Small, mutedBrush,
        area.X + PanelPadding, area.Y + PanelPadding + 26);
    var inner = RectangleF.FromLTRB(area.X + PanelPadding + 10, area.Y + PanelPadding + 64,
        area.Right - PanelPadding - 10, area.Bottom - PanelPadding - 24);
    if (inner.Width <= 0 || inner.Height <= 0 || data.Everywhere.Count == 0)
    {
        return;
    }
    var map = MapFrame.Fit(data.Everywhere.Values, inner);

    // The coordinates of the map's corners.
    var (min, max) = map.Corner;
    var topLeft = map.ToScreen(min);
    var bottomRight = map.ToScreen(max);
    graphics.DrawString($"{min}", Theme.Small, mutedBrush, topLeft.X - 10, topLeft.Y - 18);
    var maxText = $"{max}";
    var maxSize = graphics.MeasureString(maxText, Theme.Small);
    graphics.DrawString(maxText, Theme.Small, mutedBrush, bottomRight.X + 10 - maxSize.Width, bottomRight.Y + 4);

    using (var faint = new SolidBrush(Theme.Neutral))
    {
        foreach (var position in data.Everywhere.Values)
        {
            FillDot(graphics, faint, map.ToScreen(position), 1.6f);
        }
    }
    foreach (var earlier in before)
    {
        DrawSought(graphics, map, earlier, 1, Theme.Small);
    }

    var grey = Color.FromArgb(0x9C, 0xA3, 0xAF);
    foreach (var (name, at) in replay.LocatedAt)
    {
        if (at < eventIndex)
        {
            var freshness = 1 - Math.Min((eventIndex - at) / (float)FadeSteps, 1);
            DrawConstruction(graphics, map, run, name, Blend(grey, FoundColour(), freshness), 1 + freshness, 1);
        }
    }
    if (eventIndex < replay.EventCount && search.Events[eventIndex] is { Kind: SearchStep.Located or SearchStep.Pinned } arriving)
    {
        DrawArrival(graphics, map, run, arriving, eventIndex, Smooth(progress));
    }
    if (finale > 0)
    {
        DrawFinale(graphics, map, run, Smooth(finale));
    }
}

/// <summary>
/// Draws a located location and the line it was worked out along: links to the locations on
/// that line that were located before it.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="map">Where positions go on the screen.</param>
/// <param name="run">The search that located it.</param>
/// <param name="name">The location.</param>
/// <param name="colour">The links' colour.</param>
/// <param name="width">The links' width.</param>
/// <param name="alpha">Opacity, 0 to 1.</param>
static void DrawConstruction(Graphics graphics, MapFrame map, SearchRun run, string name, Color colour, float width, float alpha)
{
    var search = run.Search;
    var opacity = (int)(255 * alpha);
    var position = map.ToScreen(search.Located[name]);
    using var pen = new Pen(Color.FromArgb(opacity, colour), width);
    if (search.Used.TryGetValue(name, out var equation))
    {
        if (equation.IsFixed(name))
        {
            graphics.DrawRectangle(pen, position.X - 4, position.Y - 4, 8, 8);
        }
        foreach (var source in Sources(run, equation, name, run.Replay.LocatedAt[name]))
        {
            graphics.DrawLine(pen, map.ToScreen(search.Located[source]), position);
        }
    }
    using var dot = new SolidBrush(Color.FromArgb(opacity, Theme.Text));
    FillDot(graphics, dot, position, 2.5f);
}

/// <summary>The other locations on a line that a search had located before a given step.</summary>
static IEnumerable<string> Sources(SearchRun run, Equation equation, string name, int before) =>
    equation.Others(name).Where(other => run.Replay.LocatedAt.TryGetValue(other, out var at) && at < before);

/// <summary>
/// Animates a location being worked out: dots moving in from the located locations on its
/// line (one along an offset, two meeting halfway, or one passing through a midpoint to the
/// far end), or a ring closing in on a fixed or pinned location.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="map">Where positions go on the screen.</param>
/// <param name="run">The search.</param>
/// <param name="arriving">The step locating it.</param>
/// <param name="eventIndex">That step's index.</param>
/// <param name="t">How far it has arrived, 0 to 1 (eased).</param>
static void DrawArrival(Graphics graphics, MapFrame map, SearchRun run, SearchEvent arriving, int eventIndex, float t)
{
    var colour = FoundColour();
    var target = map.ToScreen(arriving.Position!.Value);
    using var pen = new Pen(colour, 2);
    using var brush = new SolidBrush(colour);
    var sources = arriving.Equation is { } equation ? Sources(run, equation, arriving.Name, eventIndex).ToArray() : [];
    foreach (var source in sources)
    {
        var from = map.ToScreen(run.Search.Located[source]);
        var head = Lerp(from, target, t);
        graphics.DrawLine(pen, from, head);
        FillDot(graphics, brush, head, 4);
    }
    if (sources.Length == 0)
    {
        var radius = 4 + 18 * (1 - t);
        graphics.DrawEllipse(pen, target.X - radius, target.Y - radius, 2 * radius, 2 * radius);
        FillDot(graphics, brush, target, 4);
    }
    using var labelBrush = new SolidBrush(Color.FromArgb((int)(255 * t), Theme.Text));
    graphics.DrawString($"{arriving.Name} {arriving.Position}", Theme.Small, labelBrush, target.X + 8, target.Y - 8);
}

/// <summary>
/// Draws everything a search located in its part's colour, its fixed locations labelled, and
/// its sought location ringed with its coordinates.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="map">Where positions go on the screen.</param>
/// <param name="run">The search.</param>
/// <param name="t">How far it has lit up, 0 to 1.</param>
static void DrawFinale(Graphics graphics, MapFrame map, SearchRun run, float t)
{
    var search = run.Search;
    var colour = PartColour(run.Part);
    foreach (var name in run.Replay.LocatedAt.Keys)
    {
        DrawConstruction(graphics, map, run, name, colour, 2.5f, t);
    }
    using var labelBrush = new SolidBrush(Color.FromArgb((int)(255 * t), colour));
    foreach (var name in run.Replay.LocatedAt.Keys.Where(name => search.Used.TryGetValue(name, out var used) && used.IsFixed(name)))
    {
        var position = map.ToScreen(search.Located[name]);
        graphics.DrawString(name, Theme.Small, labelBrush, position.X + 7, position.Y - 7);
    }
    DrawSought(graphics, map, run, t, Theme.Heading);
}

/// <summary>Rings a search's sought location, labelled with its coordinates.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="map">Where positions go on the screen.</param>
/// <param name="run">The search.</param>
/// <param name="t">How far it has appeared, 0 to 1: the ring closes in as it does.</param>
/// <param name="font">The label's font.</param>
static void DrawSought(Graphics graphics, MapFrame map, SearchRun run, float t, Font font)
{
    if (!run.Search.Located.TryGetValue(run.Sought, out var position))
    {
        return;
    }
    var colour = Color.FromArgb((int)(255 * t), PartColour(run.Part));
    var sought = map.ToScreen(position);
    using var ring = new Pen(colour, 3);
    var radius = 10 + 30 * (1 - t);
    graphics.DrawEllipse(ring, sought.X - radius, sought.Y - radius, 2 * radius, 2 * radius);
    using var brush = new SolidBrush(colour);
    FillDot(graphics, brush, sought, 5);
    graphics.DrawString($"{run.Sought} {position}", font, brush, sought.X + 14, sought.Y - font.Size / 2 - 4);
}

/// <summary>Fills a circle around a point.</summary>
static void FillDot(Graphics graphics, Brush brush, PointF centre, float radius) =>
    graphics.FillEllipse(brush, centre.X - radius, centre.Y - radius, 2 * radius, 2 * radius);

/// <summary>The colour that highlights a part's answer.</summary>
static Color PartColour(int part) => part == 1 ? Theme.Part1 : Theme.Part2;

/// <summary>Green, for locations found.</summary>
static Color FoundColour() => Color.FromArgb(0x16, 0xA3, 0x4A);

/// <summary>Purple, for locations carried as unknowns.</summary>
static Color UnknownColour() => Color.FromArgb(0x7C, 0x3A, 0xED);

/// <summary>Mixes two colours: 0 gives the first, 1 the second.</summary>
static Color Blend(Color from, Color to, float t) => Color.FromArgb(
    (int)(from.R + (to.R - from.R) * t), (int)(from.G + (to.G - from.G) * t), (int)(from.B + (to.B - from.B) * t));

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

/// <summary>A position on the map, for showing: exact for whole numbers and halves.</summary>
/// <param name="X">Across.</param>
/// <param name="Y">Down.</param>
readonly record struct Position(decimal X, decimal Y)
{
    /// <summary>The position as the puzzle writes it, <c>x,y</c>.</summary>
    public override string ToString() => FormattableString.Invariant($"{X},{Y}");
}

/// <summary>An exact fraction, always in lowest terms with a positive denominator.</summary>
readonly record struct Fraction
{
    public BigInteger Numerator { get; }
    public BigInteger Denominator { get; }

    /// <summary>The fraction <paramref name="numerator"/> / <paramref name="denominator"/>.</summary>
    /// <exception cref="DivideByZeroException">The denominator is 0.</exception>
    public Fraction(BigInteger numerator, BigInteger denominator)
    {
        if (denominator.IsZero)
        {
            throw new DivideByZeroException();
        }
        if (denominator.Sign < 0)
        {
            (numerator, denominator) = (-numerator, -denominator);
        }
        var divisor = BigInteger.GreatestCommonDivisor(numerator, denominator);
        (Numerator, Denominator) = (numerator / divisor, denominator / divisor);
    }

    public static readonly Fraction Zero = new(0, 1);
    public static readonly Fraction One = new(1, 1);
    public static readonly Fraction Half = new(1, 2);

    public bool IsZero => Numerator.IsZero;

    /// <summary>A whole number read from the input.</summary>
    /// <exception cref="ArgumentException">It isn't whole.</exception>
    public static Fraction From(decimal value) =>
        decimal.IsInteger(value) ? new((BigInteger)value, 1) : throw new ArgumentException($"{value} isn't whole");

    public static Fraction operator +(Fraction a, Fraction b) =>
        new(a.Numerator * b.Denominator + b.Numerator * a.Denominator, a.Denominator * b.Denominator);
    public static Fraction operator -(Fraction a) => new(-a.Numerator, a.Denominator);
    public static Fraction operator *(Fraction a, Fraction b) => new(a.Numerator * b.Numerator, a.Denominator * b.Denominator);
    public static Fraction operator /(Fraction a, Fraction b) => new(a.Numerator * b.Denominator, a.Denominator * b.Numerator);

    /// <summary>As a decimal: exact for whole numbers, halves and other short fractions.</summary>
    public decimal ToDecimal() => (decimal)Numerator / (decimal)Denominator;

    public override string ToString() => Denominator.IsOne ? $"{Numerator}" : $"{Numerator}/{Denominator}";
}

/// <summary>
/// A position worked out as far as it can be: a constant position plus multiples of unknown
/// positions (locations not located yet). Coefficients are the same on both axes, as every
/// line relates x and y the same way. Immutable.
/// </summary>
sealed class Linear
{
    readonly Dictionary<string, Fraction> _terms;

    Linear(Fraction x, Fraction y, Dictionary<string, Fraction> terms) => (X, Y, _terms) = (x, y, terms);

    /// <summary>The constant part, across.</summary>
    public Fraction X { get; }

    /// <summary>The constant part, down.</summary>
    public Fraction Y { get; }

    /// <summary>Each unknown, by name, with its coefficient (never 0).</summary>
    public IReadOnlyDictionary<string, Fraction> Terms => _terms;

    /// <summary>Whether it has no unknowns: a position.</summary>
    public bool IsConstant => _terms.Count == 0;

    /// <summary>A known position.</summary>
    public static Linear Constant(Position position) => new(Fraction.From(position.X), Fraction.From(position.Y), []);

    /// <summary>An unknown location's position.</summary>
    public static Linear Unknown(string name) => new(Fraction.Zero, Fraction.Zero, new() { [name] = Fraction.One });

    public static Linear operator +(Linear a, Linear b)
    {
        var terms = new Dictionary<string, Fraction>(a._terms);
        foreach (var (name, coefficient) in b._terms)
        {
            var sum = (terms.TryGetValue(name, out var existing) ? existing : Fraction.Zero) + coefficient;
            if (sum.IsZero)
            {
                terms.Remove(name);
            }
            else
            {
                terms[name] = sum;
            }
        }
        return new(a.X + b.X, a.Y + b.Y, terms);
    }

    public static Linear operator *(Fraction factor, Linear a) => factor.IsZero
        ? new(Fraction.Zero, Fraction.Zero, [])
        : new(factor * a.X, factor * a.Y, a._terms.ToDictionary(term => term.Key, term => factor * term.Value));

    public static Linear operator -(Linear a, Linear b) => a + -Fraction.One * b;

    /// <summary>Replaces an unknown with what it's worth.</summary>
    /// <param name="name">The unknown.</param>
    /// <param name="value">Its value.</param>
    /// <returns>The result; this, if it doesn't contain the unknown.</returns>
    public Linear Substitute(string name, Linear value)
    {
        if (!_terms.TryGetValue(name, out var coefficient))
        {
            return this;
        }
        var rest = new Dictionary<string, Fraction>(_terms);
        rest.Remove(name);
        return new Linear(X, Y, rest) + coefficient * value;
    }

    /// <summary>The constant part as a position.</summary>
    public Position ToPosition() => new(X.ToDecimal(), Y.ToDecimal());

    /// <summary>Written out, e.g. <c>2 WMPV - NPTW + (12,-5)</c>.</summary>
    public override string ToString()
    {
        var parts = _terms.Select(term =>
            (term.Value.Numerator.Sign < 0 ? "- " : "+ ") +
            (term.Value == Fraction.One || term.Value == -Fraction.One ? "" : $"{(term.Value.Numerator.Sign < 0 ? -term.Value : term.Value)} ") +
            term.Key).ToList();
        if (!X.IsZero || !Y.IsZero || parts.Count == 0)
        {
            parts.Add($"+ ({ToPosition()})");
        }
        var text = string.Join(" ", parts);
        return text.StartsWith("+ ") ? text[2..] : "-" + text[2..];
    }
}

/// <summary>One line's definition of a location.</summary>
abstract record Definition
{
    /// <summary>The locations it's worked out from.</summary>
    public abstract IEnumerable<string> References { get; }

    /// <summary>The definition as the input words it, without the location's name.</summary>
    public abstract string Text { get; }

    /// <summary>The position it gives its location, in terms of the locations it's worked out from.</summary>
    public abstract Linear Value { get; }
}

/// <summary><c>X is at x,y</c>.</summary>
/// <param name="At">The position.</param>
sealed record Fixed(Position At) : Definition
{
    public override IEnumerable<string> References => [];
    public override string Text => $"at {At}";
    public override Linear Value => Linear.Constant(At);
}

/// <summary><c>X is +dx,-dy from Y</c>.</summary>
/// <param name="Shift">The offset from <paramref name="From"/>.</param>
/// <param name="From">The location it's measured from.</param>
sealed record Offset(Position Shift, string From) : Definition
{
    public override IEnumerable<string> References => [From];
    public override string Text => FormattableString.Invariant($"{Shift.X:+0;-0;+0},{Shift.Y:+0;-0;+0} from {From}");
    public override Linear Value => Linear.Unknown(From) + Linear.Constant(Shift);
}

/// <summary><c>X is between P and Q</c>: halfway between them.</summary>
/// <param name="First">One end.</param>
/// <param name="Second">The other end.</param>
sealed record Midway(string First, string Second) : Definition
{
    public override IEnumerable<string> References => [First, Second];
    public override string Text => $"between {First} and {Second}";
    public override Linear Value => Fraction.Half * (Linear.Unknown(First) + Linear.Unknown(Second));
}

/// <summary>
/// One line of the input, as an equation: its subject's position equals its definition's
/// value. It can be solved for any location it mentions, not just its subject.
/// </summary>
/// <param name="Subject">The location the line defines.</param>
/// <param name="Definition">How it defines it.</param>
sealed record Equation(string Subject, Definition Definition)
{
    /// <summary>Every location the line mentions, its subject first, each once.</summary>
    public IEnumerable<string> Names => Definition.References.Prepend(Subject).Distinct();

    /// <summary>The locations the line mentions other than <paramref name="name"/>.</summary>
    public IEnumerable<string> Others(string name) => Names.Where(other => other != name);

    /// <summary>The line as the input words it.</summary>
    public string Text => $"{Subject} is {Definition.Text}";

    /// <summary>The equation as one side equal to zero: subject − definition.</summary>
    public Linear Relation => Linear.Unknown(Subject) - Definition.Value;

    /// <summary>Whether this line gives <paramref name="name"/> fixed coordinates.</summary>
    public bool IsFixed(string name) => Subject == name && Definition is Fixed;
}

/// <summary>What happened at one step of the search.</summary>
enum SearchStep
{
    /// <summary>Started tracing a location back: it goes on the stack.</summary>
    Trace,
    /// <summary>Trying a line that mentions the location on top of the stack.</summary>
    Try,
    /// <summary>The location on top of the stack is located: it comes off.</summary>
    Located,
    /// <summary>No line located the location on top of the stack: it comes off, still unknown.</summary>
    Unresolved,
    /// <summary>A location needed was located earlier.</summary>
    Remembered,
    /// <summary>A location needed is already on the stack: it's carried as an unknown for now.</summary>
    Loop,
    /// <summary>A location needed was traced before and is still unknown.</summary>
    StillUnknown,
    /// <summary>Unknowns cancelled, pinning a location other than the one being traced.</summary>
    Pinned,
}

/// <summary>One step of the search, recorded for the visualisation.</summary>
/// <param name="Kind">What happened.</param>
/// <param name="Name">The location it happened to.</param>
/// <param name="Equation">For <see cref="SearchStep.Try"/> and <see cref="SearchStep.Located"/>, the line.</param>
/// <param name="Position">For the steps that find a location, where it is.</param>
sealed record SearchEvent(SearchStep Kind, string Name, Equation? Equation = null, Position? Position = null);

/// <summary>An unknown solved in terms of the others still unknown, by one line.</summary>
/// <param name="Name">The unknown.</param>
/// <param name="Value">What it's worth, when it was solved.</param>
/// <param name="Equation">The line that solved it.</param>
sealed record Binding(string Name, Linear Value, Equation Equation);

/// <summary>
/// Locates locations by depth-first search. To locate one, it tries each line that mentions it
/// (its own definitions first, then lines that use it, which are read backwards): first
/// locating the other locations on the line (tracing back), then solving the line for what's
/// still unknown (working forwards). A location that can't be located yet, because it's never
/// defined or loops back, is carried as an unknown: positions are worked out as a constant
/// plus multiples of unknowns, and when a line relates only unknowns it's solved for one of
/// them (Gaussian elimination, a line at a time), so they can cancel. A location is located
/// when its value has no unknowns left.
/// </summary>
sealed class Locator
{
    readonly Dictionary<string, List<Equation>> _mentions = [];
    readonly Dictionary<string, Linear> _solved = [];
    readonly Dictionary<string, Position> _located = [];
    readonly Dictionary<string, Equation> _used = [];
    readonly HashSet<string> _traced = [];
    readonly HashSet<string> _inProgress = [];
    readonly List<SearchEvent> _events = [];
    readonly List<Binding> _bindings = [];
    string _sought = "";

    /// <summary>Prepares to search a set of lines.</summary>
    /// <param name="equations">The lines.</param>
    public Locator(IReadOnlyList<Equation> equations)
    {
        _equations = equations;
        // Each location's own definitions first, then the lines that use it, in input order.
        foreach (var equation in equations)
        {
            MentionsOf(equation.Subject).Add(equation);
        }
        foreach (var equation in equations)
        {
            foreach (var name in equation.Definition.References.Distinct().Where(name => name != equation.Subject))
            {
                MentionsOf(name).Add(equation);
            }
        }
    }

    readonly IReadOnlyList<Equation> _equations;

    /// <summary>Every location the lines mention.</summary>
    public IEnumerable<string> Names => _mentions.Keys;

    /// <summary>Every location located so far.</summary>
    public IReadOnlyDictionary<string, Position> Located => _located;

    /// <summary>The line that located each location, if one did (rather than unknowns cancelling).</summary>
    public IReadOnlyDictionary<string, Equation> Used => _used;

    /// <summary>Every step of the search so far, in order.</summary>
    public IReadOnlyList<SearchEvent> Events => _events;

    /// <summary>Every unknown solved, in order.</summary>
    public IReadOnlyList<Binding> Bindings => _bindings;

    /// <summary>How many locations the search carried as unknowns at some point.</summary>
    public int UnknownCount => _bindings.Count(binding => !binding.Value.IsConstant);

    /// <summary>Whether the lines mention a location.</summary>
    public bool Mentions(string name) => _mentions.ContainsKey(name);

    /// <summary>A location's value so far: its position, or in terms of unknowns.</summary>
    public Linear ValueOf(string name) => _solved.TryGetValue(name, out var value) ? value : Linear.Unknown(name);

    /// <summary>Locates a location, and what it needs; the search stops once it's located.</summary>
    /// <param name="name">The location.</param>
    /// <returns>Its position, or null if it can't be located.</returns>
    public Position? Locate(string name)
    {
        _sought = name;
        Search(name);
        return _located.TryGetValue(name, out var position) ? position : null;
    }

    /// <summary>Solves every line, to check they all agree.</summary>
    /// <exception cref="InvalidOperationException">A line contradicts the others.</exception>
    public void EquateEverything()
    {
        foreach (var equation in _equations)
        {
            Equate(Reduce(equation.Relation), equation.Subject, equation);
        }
    }

    List<Equation> MentionsOf(string name)
    {
        if (!_mentions.TryGetValue(name, out var equations))
        {
            _mentions[name] = equations = [];
        }
        return equations;
    }

    bool Done => _located.ContainsKey(_sought);

    /// <summary>Traces a location back through the lines that mention it, until it's located.</summary>
    /// <param name="name">The location.</param>
    void Search(string name)
    {
        if (Done)
        {
            // The sought location was pinned deeper down: unwind without tracing more.
            return;
        }
        if (_located.TryGetValue(name, out var known))
        {
            _events.Add(new(SearchStep.Remembered, name, Position: known));
            return;
        }
        if (_inProgress.Contains(name))
        {
            _events.Add(new(SearchStep.Loop, name));
            return;
        }
        if (_traced.Contains(name) || !_mentions.TryGetValue(name, out var equations))
        {
            _events.Add(new(SearchStep.StillUnknown, name));
            return;
        }

        _inProgress.Add(name);
        _events.Add(new(SearchStep.Trace, name));
        var finished = true;
        foreach (var equation in equations)
        {
            if (Done)
            {
                finished = false;
                break;
            }
            _events.Add(new(SearchStep.Try, name, equation));
            foreach (var other in equation.Others(name))
            {
                Search(other);
            }
            Equate(Reduce(equation.Relation), name, equation);
            if (_located.TryGetValue(name, out var found))
            {
                _used.TryAdd(name, equation);
                _events.Add(new(SearchStep.Located, name, equation, found));
                _inProgress.Remove(name);
                _traced.Add(name);
                return;
            }
        }
        _inProgress.Remove(name);
        if (finished)
        {
            // Every line was tried: tracing it again would find nothing new.
            _traced.Add(name);
        }
        _events.Add(new(SearchStep.Unresolved, name));
    }

    /// <summary>Replaces every solved unknown in a value with what it's worth.</summary>
    Linear Reduce(Linear value)
    {
        var result = value;
        foreach (var name in value.Terms.Keys)
        {
            if (_solved.TryGetValue(name, out var solved))
            {
                result = result.Substitute(name, solved);
            }
        }
        return result;
    }

    /// <summary>
    /// Takes in a line, reduced to <c>value = 0</c> in unknowns not yet solved: solves it for
    /// one of them (the location being traced, if it's there), and substitutes that into every
    /// other solved unknown. Any location left without unknowns is located.
    /// </summary>
    /// <param name="relation">The reduced line; it equals zero.</param>
    /// <param name="preferred">The location to solve for, if the line still has it.</param>
    /// <param name="equation">The line, for the record.</param>
    /// <exception cref="InvalidOperationException">The line contradicts the others.</exception>
    void Equate(Linear relation, string preferred, Equation equation)
    {
        if (relation.IsConstant)
        {
            if (!relation.X.IsZero || !relation.Y.IsZero)
            {
                throw new InvalidOperationException($"'{equation.Text}' contradicts the other lines");
            }
            return;
        }
        var unknown = relation.Terms.ContainsKey(preferred) ? preferred : relation.Terms.Keys.First();
        var coefficient = relation.Terms[unknown];
        // c·u + rest = 0, so u = −rest / c.
        var value = -(Fraction.One / coefficient) * (relation - coefficient * Linear.Unknown(unknown));
        foreach (var name in _solved.Keys.ToArray())
        {
            _solved[name] = _solved[name].Substitute(unknown, value);
        }
        _solved[unknown] = value;
        _bindings.Add(new(unknown, value, equation));

        foreach (var (name, solved) in _solved)
        {
            if (solved.IsConstant && !_located.ContainsKey(name))
            {
                var position = solved.ToPosition();
                _located[name] = position;
                if (name != preferred)
                {
                    _events.Add(new(SearchStep.Pinned, name, equation, position));
                }
            }
        }
    }
}

/// <summary>One part's search.</summary>
/// <param name="Part">The part, 1 or 2.</param>
/// <param name="Sought">The location it looks for.</param>
/// <param name="Search">The search, with its steps.</param>
record SearchRun(int Part, string Sought, Locator Search)
{
#if WINDOWS
    /// <summary>The search replayed step by step, for the animation.</summary>
    public SearchReplay Replay => field ??= new SearchReplay(Search.Events);
#endif
}

/// <summary>The data the day's visualisation shows.</summary>
/// <param name="Equations">The input's lines.</param>
/// <param name="Runs">Each part's search, part 1 first.</param>
/// <param name="Everywhere">Every location that can be located.</param>
record VisualisationData(
    IReadOnlyList<Equation> Equations, IReadOnlyList<SearchRun> Runs, IReadOnlyDictionary<string, Position> Everywhere)
{
    /// <summary>The searches to show: those whose location the input mentions.</summary>
    public IReadOnlyList<SearchRun> Shown => field ??= Runs.Where(run => run.Search.Mentions(run.Sought)).ToArray();
}

#if WINDOWS
/// <summary>A location on the search's stack, and the line it's trying.</summary>
/// <param name="Name">The location.</param>
/// <param name="Trying">The line being tried, once one is.</param>
readonly record struct SearchFrame(string Name, Equation? Trying);

/// <summary>The search's state before each of its steps, for drawing any step directly.</summary>
sealed class SearchReplay
{
    /// <summary>How many steps the search took.</summary>
    public int EventCount { get; }

    /// <summary>The stack before each step; the last entry is after the search.</summary>
    public SearchFrame[][] StackBefore { get; }

    /// <summary>Locations located before each step.</summary>
    public int[] LocatedBefore { get; }

    /// <summary>Locations left unknown after tracing, before each step.</summary>
    public int[] UnknownsBefore { get; }

    /// <summary>Lines tried before each step.</summary>
    public int[] TriedBefore { get; }

    /// <summary>The step at which each location was located (or pinned).</summary>
    public Dictionary<string, int> LocatedAt { get; } = [];

    /// <summary>Replays a search's steps.</summary>
    /// <param name="events">The steps.</param>
    public SearchReplay(IReadOnlyList<SearchEvent> events)
    {
        EventCount = events.Count;
        StackBefore = new SearchFrame[EventCount + 1][];
        LocatedBefore = new int[EventCount + 1];
        UnknownsBefore = new int[EventCount + 1];
        TriedBefore = new int[EventCount + 1];
        var stack = new List<SearchFrame>();
        int located = 0, unknowns = 0, tried = 0;
        for (var i = 0; i <= EventCount; i++)
        {
            StackBefore[i] = [.. stack];
            (LocatedBefore[i], UnknownsBefore[i], TriedBefore[i]) = (located, unknowns, tried);
            if (i == EventCount)
            {
                break;
            }
            var step = events[i];
            switch (step.Kind)
            {
                case SearchStep.Trace:
                    stack.Add(new(step.Name, null));
                    break;
                case SearchStep.Try:
                    stack[^1] = stack[^1] with { Trying = step.Equation };
                    tried++;
                    break;
                case SearchStep.Located:
                    stack.RemoveAt(stack.Count - 1);
                    if (LocatedAt.TryAdd(step.Name, i))
                    {
                        located++;
                    }
                    break;
                case SearchStep.Pinned:
                    if (LocatedAt.TryAdd(step.Name, i))
                    {
                        located++;
                    }
                    break;
                case SearchStep.Unresolved:
                    stack.RemoveAt(stack.Count - 1);
                    unknowns++;
                    break;
            }
        }
    }
}

/// <summary>Maps positions to the screen, keeping their proportions.</summary>
/// <param name="MinX">The smallest x shown.</param>
/// <param name="MinY">The smallest y shown.</param>
/// <param name="Scale">Pixels per unit.</param>
/// <param name="Left">Where <paramref name="MinX"/> is on the screen.</param>
/// <param name="Top">Where <paramref name="MinY"/> is on the screen.</param>
/// <param name="Corner">The smallest and largest coordinates of the positions fitted.</param>
readonly record struct MapFrame(decimal MinX, decimal MinY, float Scale, float Left, float Top, (Position Min, Position Max) Corner)
{
    /// <summary>Where a position goes on the screen.</summary>
    public PointF ToScreen(Position position) =>
        new(Left + (float)(position.X - MinX) * Scale, Top + (float)(position.Y - MinY) * Scale);

    /// <summary>Fits positions into an area, centred, as large as their proportions allow.</summary>
    /// <param name="positions">The positions (at least one).</param>
    /// <param name="area">The area to fit them in.</param>
    /// <returns>The mapping.</returns>
    public static MapFrame Fit(IEnumerable<Position> positions, RectangleF area)
    {
        var all = positions.ToArray();
        var min = new Position(all.Min(p => p.X), all.Min(p => p.Y));
        var max = new Position(all.Max(p => p.X), all.Max(p => p.Y));
        var width = Math.Max((float)(max.X - min.X), 1);
        var height = Math.Max((float)(max.Y - min.Y), 1);
        var scale = Math.Min(area.Width / width, area.Height / height);
        return new(min.X, min.Y, scale,
            area.X + (area.Width - width * scale) / 2, area.Y + (area.Height - height * scale) / 2, (min, max));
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
