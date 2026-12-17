#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 10
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh N` from the repository root builds dayN/publish/dayN.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.
//
// The puzzle: several maps of floor (.) and walls (#), each with robots (@) and as many
// targets (S). Each robot walks to a target of its own, a step at a time up, down, left or
// right. Part 1: a map's number is the fewest steps all its robots take in total, and the
// answer is the product of the maps' numbers. Part 2: every robot on a map hears the same
// instructions (a robot facing a wall stays put); a map's number is the fewest instructions
// that leave every robot on its target at once, and the answer is again their product.

#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 10";
const char RobotCell = '@';
const char TargetCell = 'S';
const char WallCell = Map.Wall;
const int Unreachable = -1;
const int MaxRobotsPerMap = 20;  // The assignment search keeps a table of 2^robots entries.
const string DirectionLetters = "URDL";  // Up, right, down, left: the order of Map.Steps.
#if !WINDOWS
const int InstructionsPerLine = 80;      // The console wraps part 2's instructions at this width.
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
    var maps = ParseInput(filename);
    var solved = maps.Select((map, index) => SolveMap(index + 1, map)).ToArray();
    if (debug)
    {
        foreach (var map in solved)
        {
            Console.WriteLine(
                $"Map {map.Number}: {map.Map.Rows}×{map.Map.Columns}, {map.Routes.Length} robots; " +
                $"targets each robot can reach: {string.Join(", ", map.Routes.Select(route => route.Reachable))}; " +
                $"part 2 searched {map.Shared.Explored:N0} positions of {map.Shared.Distinct} distinct robots");
        }
    }
    return new Result(SolvePart1(solved), SolvePart2(solved), new VisualisationData(solved));
}

/// <summary>Reads the puzzle input: maps separated by blank lines.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The maps, in order.</returns>
static Map[] ParseInput(string filename)
{
    var text = File.ReadAllText(filename).Replace("\r", "").Trim('\n');
    return [.. text.Split("\n\n").Select(block =>
    {
        var rows = block.Split('\n').Select(line => line.ToCharArray()).ToArray();
        if (rows.Any(row => row.Length != rows[0].Length))
        {
            throw new FormatException("A map's rows aren't all the same length");
        }
        return new Map(rows);
    })];
}

/// <summary>
/// Sends each of a map's robots to a target of its own, for the fewest steps in total. A
/// breadth-first search from each target gives its distance to every cell; then
/// <see cref="AssignTargets"/> picks which robot goes where, and each route is followed back
/// down the distances.
/// </summary>
/// <param name="number">The map's number, from 1.</param>
/// <param name="map">The map.</param>
/// <returns>Each robot's route, in reading order of the robots.</returns>
/// <exception cref="InvalidOperationException">If the robots can't each reach a target of their own.</exception>
static MapResult SolveMap(int number, Map map)
{
    var robots = map.Find(RobotCell);
    var targets = map.Find(TargetCell);
    if (robots.Length != targets.Length)
    {
        throw new InvalidOperationException($"Map {number} has {robots.Length} robots but {targets.Length} targets");
    }
    var distances = targets.Select(target => DistancesFrom(map, [target])).ToArray();
    var steps = new int[robots.Length, targets.Length];
    for (var robot = 0; robot < robots.Length; robot++)
    {
        for (var target = 0; target < targets.Length; target++)
        {
            steps[robot, target] = distances[target][robots[robot].Row, robots[robot].Column];
        }
    }
    var assigned = AssignTargets(steps)
        ?? throw new InvalidOperationException($"Map {number}'s robots can't each reach a target of their own");
    var routes = robots.Select((robot, index) => new Route(
        FollowDistances(map, distances[assigned[index]], robot),
        Enumerable.Range(0, targets.Length).Count(target => steps[index, target] != Unreachable))).ToArray();
    return new MapResult(number, map, routes, DistancesFrom(map, targets), FindSharedInstructions(number, map, routes));
}

/// <summary>
/// Part 2: the fewest instructions that, given to every robot at once, leave each on its
/// target. An A* search over all the robots' positions together: each instruction moves every
/// robot that isn't facing a wall. Its guide is the farthest any robot is from its target, which
/// an instruction lowers by at most one, so the first time every robot is home is the fewest.
/// Robots that see the same walls from the same place, with the target in the same place,
/// always move alike, so only one of each kind is searched.
/// </summary>
/// <param name="number">The map's number, from 1.</param>
/// <param name="map">The map.</param>
/// <param name="routes">Part 1's routes, which say which target is each robot's.</param>
/// <returns>The instructions, and where every robot is after each.</returns>
/// <exception cref="InvalidOperationException">If no instructions bring every robot home.</exception>
static SharedInstructions FindSharedInstructions(int number, Map map, Route[] routes)
{
    // Each kind of robot: the cells it can reach, numbered from its start, and how each
    // instruction moves it from each.
    var kinds = routes
        .Select(route => (Start: route.Path[0], Target: route.Path[^1], Region: DistancesFrom(map, [route.Path[0]])))
        .Select(robot => (robot.Start, robot.Target, Cells: map.Find('.', RobotCell, TargetCell)
            .Where(cell => robot.Region[cell.Row, cell.Column] != Unreachable)
            .OrderBy(cell => robot.Region[cell.Row, cell.Column]).ThenBy(cell => cell.Row).ThenBy(cell => cell.Column).ToArray()))
        .DistinctBy(robot => string.Join(";", robot.Cells.Select(cell => (cell.Row - robot.Start.Row, cell.Column - robot.Start.Column)))
            + $"|{robot.Target.Row - robot.Start.Row},{robot.Target.Column - robot.Start.Column}")
        .ToArray();
    var count = kinds.Length;
    var moves = new int[count][,];
    var toTarget = new int[count][];
    var targetIndex = new int[count];
    var weight = new long[count];
    System.Numerics.BigInteger positions = 1;
    for (var kind = 0; kind < count; kind++)
    {
        var cells = kinds[kind].Cells;
        var index = cells.Select((cell, i) => (cell, i)).ToDictionary(pair => pair.cell, pair => pair.i);
        moves[kind] = new int[cells.Length, Map.Steps.Length];
        for (var i = 0; i < cells.Length; i++)
        {
            for (var direction = 0; direction < Map.Steps.Length; direction++)
            {
                moves[kind][i, direction] = index[map.Move(cells[i], direction)];
            }
        }
        var distances = DistancesFrom(map, [kinds[kind].Target]);
        toTarget[kind] = [.. cells.Select(cell => distances[cell.Row, cell.Column])];
        targetIndex[kind] = index[kinds[kind].Target];
        weight[kind] = (long)positions;
        positions *= cells.Length;
    }
    if (positions > long.MaxValue)
    {
        throw new InvalidOperationException($"Map {number}'s robots have too many positions between them to number");
    }

    // A state is every kind's cell index, as digits of a mixed-radix number (kind 0 lowest).
    int Digit(long state, int kind) => (int)(state / weight[kind] % kinds[kind].Cells.Length);
    int Guide(long state) => Enumerable.Range(0, count).Max(kind => toTarget[kind][Digit(state, kind)]);
    var goal = Enumerable.Range(0, count).Sum(kind => targetIndex[kind] * weight[kind]);
    const long Start = 0;  // Every kind's start is its cell 0.

    var visits = new Dictionary<long, (int Instructions, long From, int Direction, bool Done)> { [Start] = (0, -1, -1, false) };
    // Among equal estimates, take the most instructions first: it's nearer the goal.
    var open = new PriorityQueue<long, (int Estimate, int Back)>();
    open.Enqueue(Start, (Guide(Start), 0));
    var explored = 0;
    while (open.TryDequeue(out var state, out _))
    {
        var visit = visits[state];
        if (visit.Done)
        {
            continue;
        }
        visits[state] = visit with { Done = true };
        explored++;
        if (state == goal)
        {
            break;
        }
        for (var direction = 0; direction < Map.Steps.Length; direction++)
        {
            long next = 0;
            for (var kind = 0; kind < count; kind++)
            {
                next += moves[kind][Digit(state, kind), direction] * weight[kind];
            }
            var instructions = visit.Instructions + 1;
            if (visits.TryGetValue(next, out var seen) && seen.Instructions <= instructions)
            {
                continue;
            }
            visits[next] = (instructions, state, direction, false);
            open.Enqueue(next, (instructions + Guide(next), -instructions));
        }
    }
    if (!visits.TryGetValue(goal, out var home) || !home.Done)
    {
        throw new InvalidOperationException($"No instructions bring all of map {number}'s robots home together");
    }

    // Work back from the goal for the instructions, then replay them for every robot.
    var letters = new List<char>();
    for (var state = goal; state != Start; state = visits[state].From)
    {
        letters.Add(DirectionLetters[visits[state].Direction]);
    }
    letters.Reverse();
    var paths = routes.Select(route =>
    {
        var path = new List<Cell> { route.Path[0] };
        foreach (var letter in letters)
        {
            path.Add(map.Move(path[^1], DirectionLetters.IndexOf(letter)));
        }
        return path.ToArray();
    }).ToArray();
    if (paths.Zip(routes).Any(pair => pair.First[^1] != pair.Second.Path[^1]))
    {
        throw new InvalidOperationException($"Map {number}'s instructions don't bring every robot home");
    }
    return new SharedInstructions(new string([.. letters]), paths, explored, count);
}

/// <summary>
/// A breadth-first search: every cell's steps from the nearest start cell. Every step costs
/// the same, so the search reaches cells in order of distance and needs no priority queue.
/// </summary>
/// <param name="map">The map.</param>
/// <param name="starts">The cells at distance 0.</param>
/// <returns>Each cell's distance, or <see cref="Unreachable"/> for walls and cells cut off.</returns>
static int[,] DistancesFrom(Map map, Cell[] starts)
{
    var distances = new int[map.Rows, map.Columns];
    for (var row = 0; row < map.Rows; row++)
    {
        for (var column = 0; column < map.Columns; column++)
        {
            distances[row, column] = Unreachable;
        }
    }
    var queue = new Queue<Cell>();
    foreach (var start in starts)
    {
        distances[start.Row, start.Column] = 0;
        queue.Enqueue(start);
    }
    while (queue.TryDequeue(out var cell))
    {
        foreach (var next in map.Neighbours(cell))
        {
            if (distances[next.Row, next.Column] == Unreachable)
            {
                distances[next.Row, next.Column] = distances[cell.Row, cell.Column] + 1;
                queue.Enqueue(next);
            }
        }
    }
    return distances;
}

/// <summary>
/// Gives each robot a target of its own, for the fewest steps in total. Robots are assigned in
/// order; the table holds, for each set of targets taken, the fewest steps for the first robots
/// to take exactly those, so it has 2^targets entries.
/// </summary>
/// <param name="steps">Each robot's steps to each target, or <see cref="Unreachable"/>.</param>
/// <returns>Each robot's target, or null if they can't each reach one of their own.</returns>
static int[]? AssignTargets(int[,] steps)
{
    var count = steps.GetLength(0);
    if (count > MaxRobotsPerMap)
    {
        throw new InvalidOperationException($"Too many robots on one map to assign: {count}");
    }
    var fewest = new long[1 << count];
    var lastTarget = new int[1 << count];
    Array.Fill(fewest, long.MaxValue);
    fewest[0] = 0;
    for (var taken = 0; taken < 1 << count; taken++)
    {
        var robot = int.PopCount(taken);
        if (fewest[taken] == long.MaxValue || robot == count)
        {
            continue;
        }
        for (var target = 0; target < count; target++)
        {
            if ((taken & (1 << target)) != 0 || steps[robot, target] == Unreachable)
            {
                continue;
            }
            var next = taken | (1 << target);
            var total = fewest[taken] + steps[robot, target];
            if (total < fewest[next])
            {
                fewest[next] = total;
                lastTarget[next] = target;
            }
        }
    }
    var all = (1 << count) - 1;
    if (fewest[all] == long.MaxValue)
    {
        return null;
    }
    // Work back: the last target added to a set went to the last robot assigned.
    var assigned = new int[count];
    for (var (robot, set) = (count - 1, all); robot >= 0; robot--)
    {
        assigned[robot] = lastTarget[set];
        set &= ~(1 << lastTarget[set]);
    }
    return assigned;
}

/// <summary>A route from a cell to the target a distance table counts from, one step closer each time.</summary>
/// <param name="map">The map.</param>
/// <param name="distances">Each cell's distance to the target.</param>
/// <param name="start">Where the route starts.</param>
/// <returns>The cells from the start to the target.</returns>
static Cell[] FollowDistances(Map map, int[,] distances, Cell start)
{
    var path = new List<Cell> { start };
    var cell = start;
    while (distances[cell.Row, cell.Column] > 0)
    {
        cell = map.Neighbours(cell).First(next => distances[next.Row, next.Column] == distances[cell.Row, cell.Column] - 1);
        path.Add(cell);
    }
    return [.. path];
}

/// <summary>Part 1: the product of each map's total steps.</summary>
/// <param name="maps">The solved maps.</param>
/// <returns>The product, with the maps' totals multiplied out.</returns>
static Answer SolvePart1(MapResult[] maps) => new(
    MultiplyTotals(maps.Select(map => map.Total)).ToString(),
    string.Join(" × ", maps.Select(map => map.Total.ToString("N0"))));

/// <summary>Part 2: the product of each map's fewest shared instructions.</summary>
/// <param name="maps">The solved maps.</param>
/// <returns>The product, with the maps' instruction counts multiplied out.</returns>
static Answer SolvePart2(MapResult[] maps) => new(
    MultiplyTotals(maps.Select(map => (long)map.Shared.Moves.Length)).ToString(),
    string.Join(" × ", maps.Select(map => map.Shared.Moves.Length.ToString("N0"))));

/// <summary>Multiplies maps' totals.</summary>
static long MultiplyTotals(IEnumerable<long> totals) => totals.Aggregate(1L, (product, total) => checked(product * total));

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
/// Prints each map with its robots' routes drawn in box-drawing lines, walls as blocks, and
/// the steps each robot takes.
/// </summary>
/// <param name="data">What to visualise.</param>
static void PrintVisualisation(VisualisationData data)
{
    foreach (var map in data.Maps)
    {
        var onlyChoice = map.Routes.All(route => route.Reachable == 1);
        Console.WriteLine(
            $"Map {map.Number}: {map.Map.Rows}×{map.Map.Columns}, {map.Routes.Length} robots" +
            (onlyChoice ? ", each able to reach just one target" : ", some able to reach more than one target"));
        var drawn = map.Map.Cells.Select(row => row.Select(cell => cell == WallCell ? '█' : cell == '.' ? ' ' : cell).ToArray()).ToArray();
        foreach (var route in map.Routes)
        {
            for (var i = 1; i < route.Path.Length - 1; i++)
            {
                var (before, cell, after) = (route.Path[i - 1], route.Path[i], route.Path[i + 1]);
                drawn[cell.Row][cell.Column] = LineThrough(before.Row - cell.Row, before.Column - cell.Column,
                    after.Row - cell.Row, after.Column - cell.Column);
            }
        }
        foreach (var row in drawn)
        {
            Console.WriteLine(new string(row));
        }
        Console.WriteLine(
            $"Steps: {string.Join(" + ", map.Routes.Select(route => route.Steps))} = {map.Total:N0}");
        Console.WriteLine();
    }

    Console.WriteLine("Part 2: the same instructions for every robot on a map (U, R, D, L)");
    foreach (var map in data.Maps)
    {
        var shared = map.Shared;
        Console.WriteLine(
            $"Map {map.Number}: {shared.Moves.Length:N0} instructions, searching {shared.Explored:N0} sets of positions " +
            $"of {shared.Distinct} kinds of robot (Part 1's longest route: {map.Routes.Max(route => route.Steps)})");
        foreach (var line in shared.Moves.Chunk(InstructionsPerLine))
        {
            Console.WriteLine($"  {new string(line)}");
        }
    }
    Console.WriteLine();
}

/// <summary>The box-drawing line that joins a cell to two of its neighbours.</summary>
/// <param name="rowA">The row step to one neighbour.</param>
/// <param name="columnA">The column step to one neighbour.</param>
/// <param name="rowB">The row step to the other neighbour.</param>
/// <param name="columnB">The column step to the other neighbour.</param>
/// <returns>The character.</returns>
static char LineThrough(int rowA, int columnA, int rowB, int columnB)
{
    var up = rowA == -1 || rowB == -1;
    var down = rowA == 1 || rowB == 1;
    var left = columnA == -1 || columnB == -1;
    var right = columnA == 1 || columnB == 1;
    return (up, down, left, right) switch
    {
        (true, true, _, _) => '│',
        (_, _, true, true) => '─',
        (false, true, false, true) => '┌',
        (false, true, true, false) => '┐',
        (true, false, false, true) => '└',
        _ => '┘',
    };
}
#endif

#if WINDOWS
const int CanvasMargin = 16;
const int LabelHeight = 24;       // Room above each map for its label.
const int MapGap = 14;            // Space between one map and the next label.
const float MaxCellSize = 16;
const float MinCellSize = 4;
const int HoldSteps = 30;         // Steps with every robot home, at the end of each part.
const int PauseSteps = 20;        // Steps with part 2's robots at their starts before they move.
const float LetterWidth = 11;     // Spacing of the letters in part 2's instruction strips.
const int ShadeBands = 10;        // Distances are shaded in this many bands.

/// <summary>When the floods have spread to every cell: the largest distance on any map.</summary>
static int FloodSteps(VisualisationData data) =>
    data.Maps.Max(map => map.Flood.Cast<int>().Max()) + 1;

/// <summary>The step at which a map's last robot arrives in part 1.</summary>
static int MapDoneAt(VisualisationData data, MapResult map) => FloodSteps(data) + map.Routes.Max(route => route.Steps);

/// <summary>The step at which part 2's robots start following their instructions.</summary>
static int Part2Start(VisualisationData data) => data.Maps.Max(map => MapDoneAt(data, map)) + HoldSteps + PauseSteps;

/// <summary>The step at which a map's last part 2 instruction has been followed.</summary>
static int SharedDoneAt(VisualisationData data, MapResult map) => Part2Start(data) + map.Shared.Moves.Length;

/// <summary>
/// Part 1: the floods from every map's targets, a ring of cells per step, then every robot
/// walking its own route at a cell per step, then a hold. Part 2: after a pause with the robots
/// back at their starts, every map's instructions, one per step, then a hold.
/// </summary>
/// <param name="data">What to visualise.</param>
/// <returns>The number of steps.</returns>
static int AnimationSteps(VisualisationData data) => data.Maps.Max(map => SharedDoneAt(data, map)) + HoldSteps;

/// <summary>The products over the maps finished so far in each part.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The whole steps completed.</param>
/// <returns>Each part's product so far, or "—" before any map is finished.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    Answer Product(IEnumerable<long> totals)
    {
        var done = totals.ToArray();
        return done.Length == 0 ? new("—") : new(MultiplyTotals(done).ToString(), string.Join(" × ", done.Select(total => total.ToString("N0"))));
    }
    return (
        Product(data.Maps.Where(map => MapDoneAt(data, map) <= step).Select(map => map.Total)),
        Product(data.Maps.Where(map => SharedDoneAt(data, map) <= step).Select(map => (long)map.Shared.Moves.Length)));
}

/// <summary>
/// The cell size that fits every map, stacked, in the window; never smaller than
/// <see cref="MinCellSize"/>, so very tall inputs scroll instead.
/// </summary>
static float CellSize(VisualisationData data, int width, int height)
{
    var rows = data.Maps.Sum(map => map.Map.Rows);
    var columns = data.Maps.Max(map => map.Map.Columns);
    var spare = height - 2 * CanvasMargin - data.Maps.Length * (LabelHeight + MapGap);
    return Math.Clamp(Math.Min((width - 2f * CanvasMargin) / columns, (float)spare / rows), MinCellSize, MaxCellSize);
}

/// <summary>Fits the maps to the window, or scrolls if they'd be too small.</summary>
static int MeasureVisualisation(VisualisationData data, Size available, double step)
{
    var cell = CellSize(data, available.Width, available.Height);
    var needed = 2 * CanvasMargin + data.Maps.Sum(map => LabelHeight + MapGap + map.Map.Rows * cell);
    return Math.Max(available.Height, (int)Math.Ceiling(needed));
}

/// <summary>
/// Draws the maps stacked. Part 1: a flood spreads from each map's targets, shading floor by
/// its distance from the nearest target, with the spreading edge brightest; then every robot
/// walks its route, leaving a trail in part 1's colour, and each map's label adds up its
/// robots' steps as they arrive. Part 2: the robots start again and follow their map's
/// instructions together, leaving trails in part 2's colour and nudging against walls, with the
/// instructions in a strip beside each map's label.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">The animation's position.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    var cell = CellSize(data, bounds.Width, bounds.Height);
    var floodSteps = FloodSteps(data);
    var flood = Math.Min(step, floodSteps);
    var walked = Math.Max(0, step - floodSteps);
    var part2Start = Part2Start(data);
    var inPart2 = step >= part2Start - PauseSteps;
    var followed = Math.Max(0, step - part2Start);
    var y = (float)bounds.Top + CanvasMargin;
    using var text = new SolidBrush(Theme.Text);
    using var muted = new SolidBrush(Theme.MutedText);
    using var part1 = new SolidBrush(Theme.Part1);
    using var part2 = new SolidBrush(Theme.Part2);
    foreach (var map in data.Maps)
    {
        var label = $"Map {map.Number}  ·  {map.Routes.Length} robots";
        graphics.DrawString(label, Theme.Heading, text, bounds.Left + CanvasMargin, y);
        var labelRight = bounds.Left + CanvasMargin + graphics.MeasureString(label, Theme.Heading).Width + 12;
        if (inPart2)
        {
            DrawInstructions(graphics, map.Shared.Moves, followed, new RectangleF(labelRight, y + 3, bounds.Right - CanvasMargin - labelRight, LabelHeight));
        }
        else
        {
            // Part 1: the robots' steps as they arrive.
            var arrived = map.Routes.Where(route => route.Steps <= walked).Select(route => route.Steps).ToArray();
            var finished = arrived.Length == map.Routes.Length;
            if (arrived.Length > 0)
            {
                var sum = string.Join(" + ", arrived) + (finished ? $" = {map.Total:N0}" : " + …");
                graphics.DrawString(sum, Theme.Body, finished ? part1 : muted, labelRight, y + 3);
            }
        }
        y += LabelHeight;
        var origin = new PointF(bounds.Left + CanvasMargin, y);
        DrawMap(graphics, map, origin, cell, flood, inPart2 ? Theme.Part2 : Theme.Part1);
        if (inPart2)
        {
            DrawSharedRobots(graphics, map, origin, cell, followed);
        }
        else
        {
            DrawRobots(graphics, map, origin, cell, walked);
        }
        y += map.Map.Rows * cell + MapGap;
    }
}

/// <summary>
/// Draws a map's part 2 instructions as a strip of letters: those followed in grey, the one
/// being followed highlighted, the rest to come in black, scrolling to keep up; then the count.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="moves">The instructions.</param>
/// <param name="followed">How many have been followed (fractional).</param>
/// <param name="area">Where to draw them.</param>
static void DrawInstructions(Graphics graphics, string moves, double followed, RectangleF area)
{
    var current = (int)followed;
    var counter = current >= moves.Length ? $"{moves.Length:N0} instructions" : $"{current + 1:N0} of {moves.Length:N0}";
    using var muted = new SolidBrush(Theme.MutedText);
    using var text = new SolidBrush(Theme.Text);
    using var part2 = new SolidBrush(Theme.Part2);
    using var highlight = new SolidBrush(Blend(Theme.Part2, Theme.Surface, 0.7));
    var counterWidth = graphics.MeasureString(counter, Theme.Body).Width;
    var shown = Math.Max(0, Math.Min(moves.Length, (int)((area.Width - counterWidth - 16) / LetterWidth)));
    var first = Math.Clamp(current - shown / 3, 0, Math.Max(0, moves.Length - shown));
    for (var i = 0; i < shown; i++)
    {
        var index = first + i;
        var x = area.Left + i * LetterWidth;
        if (index == current)
        {
            graphics.FillRectangle(highlight, x - 1, area.Top, LetterWidth, 17);
        }
        graphics.DrawString(moves[index].ToString(), Theme.Body, index < current ? muted : index == current ? part2 : text, x - 1, area.Top);
    }
    graphics.DrawString(counter, Theme.Body, current >= moves.Length ? part2 : muted, area.Left + shown * LetterWidth + 12, area.Top);
}

/// <summary>
/// Draws one map's walls and floor, shading the floor the flood has reached by distance, and
/// its targets.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="map">The map.</param>
/// <param name="origin">Where the map's top-left cell goes.</param>
/// <param name="cell">The size of a cell.</param>
/// <param name="flood">How far the flood has spread, in steps (fractional).</param>
/// <param name="targetColour">The colour to ring the targets in: the part showing.</param>
static void DrawMap(Graphics graphics, MapResult map, PointF origin, float cell, double flood, Color targetColour)
{
    var maxDistance = Math.Max(1, map.Flood.Cast<int>().Max());
    var walls = new List<RectangleF>();
    var floor = new List<RectangleF>();
    var front = new List<RectangleF>();
    var bands = Enumerable.Range(0, ShadeBands).Select(_ => new List<RectangleF>()).ToArray();
    for (var row = 0; row < map.Map.Rows; row++)
    {
        for (var column = 0; column < map.Map.Columns; column++)
        {
            var area = new RectangleF(origin.X + column * cell, origin.Y + row * cell, cell, cell);
            var distance = map.Flood[row, column];
            if (map.Map.Cells[row][column] == WallCell)
            {
                walls.Add(area);
            }
            else if (distance == Unreachable || distance > flood)
            {
                floor.Add(area);
            }
            else if (flood - distance < 1.5 && flood < map.Flood.Cast<int>().Max() + 1)
            {
                front.Add(area);
            }
            else
            {
                bands[Math.Min(ShadeBands - 1, distance * ShadeBands / (maxDistance + 1))].Add(area);
            }
        }
    }
    void Fill(List<RectangleF> rectangles, Color colour)
    {
        if (rectangles.Count > 0)
        {
            using var brush = new SolidBrush(colour);
            graphics.FillRectangles(brush, [.. rectangles]);
        }
    }
    Fill(walls, Theme.MutedText);
    Fill(floor, Theme.Surface);
    for (var band = 0; band < ShadeBands; band++)
    {
        // Near the targets darker, far away lighter.
        Fill(bands[band], Blend(Theme.Part1, Theme.Surface, 0.55 + 0.35 * band / (ShadeBands - 1)));
    }
    Fill(front, Blend(Theme.Part1, Theme.Surface, 0.25));
    foreach (var route in map.Routes)
    {
        var target = route.Path[^1];
        var area = new RectangleF(origin.X + target.Column * cell, origin.Y + target.Row * cell, cell, cell);
        Fill([RectangleF.Inflate(area, -cell * 0.1f, -cell * 0.1f)], targetColour);
        Fill([RectangleF.Inflate(area, -cell * 0.32f, -cell * 0.32f)], Theme.Surface);
    }
}

/// <summary>
/// Draws one map's robots: waiting at the start, then walking their routes with a trail, and
/// finally home on their targets.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="map">The map.</param>
/// <param name="origin">Where the map's top-left cell goes.</param>
/// <param name="cell">The size of a cell.</param>
/// <param name="walked">How many steps each robot has walked (fractional).</param>
static void DrawRobots(Graphics graphics, MapResult map, PointF origin, float cell, double walked)
{
    PointF Centre(Cell at) => new(origin.X + (at.Column + 0.5f) * cell, origin.Y + (at.Row + 0.5f) * cell);
    var previous = graphics.SmoothingMode;
    graphics.SmoothingMode = SmoothingMode.AntiAlias;
    using var trail = new Pen(Theme.Part1, Math.Max(1.5f, cell * 0.35f)) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round };
    using var robotBrush = new SolidBrush(Theme.Text);
    using var homeBrush = new SolidBrush(Theme.Part1);
    foreach (var route in map.Routes)
    {
        var progress = Math.Min(walked, route.Steps);
        var whole = (int)progress;
        var points = route.Path.Take(whole + 1).Select(Centre).ToList();
        // Between two cells, the robot is part way along.
        if (whole < route.Steps)
        {
            var (from, to) = (Centre(route.Path[whole]), Centre(route.Path[whole + 1]));
            var part = (float)(progress - whole);
            points.Add(new PointF(from.X + (to.X - from.X) * part, from.Y + (to.Y - from.Y) * part));
        }
        if (points.Count > 1)
        {
            graphics.DrawLines(trail, [.. points]);
        }
        var at = points[^1];
        var radius = cell * 0.42f;
        graphics.FillEllipse(progress >= route.Steps ? homeBrush : robotBrush, at.X - radius, at.Y - radius, 2 * radius, 2 * radius);
    }
    graphics.SmoothingMode = previous;
}

/// <summary>
/// Draws one map's robots following part 2's instructions: each moving a cell per instruction,
/// or nudging against the wall it faces, with a trail behind it; on their targets at the end.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="map">The map.</param>
/// <param name="origin">Where the map's top-left cell goes.</param>
/// <param name="cell">The size of a cell.</param>
/// <param name="followed">How many instructions have been followed (fractional).</param>
static void DrawSharedRobots(Graphics graphics, MapResult map, PointF origin, float cell, double followed)
{
    PointF Centre(Cell at) => new(origin.X + (at.Column + 0.5f) * cell, origin.Y + (at.Row + 0.5f) * cell);
    var moves = map.Shared.Moves;
    var whole = Math.Min((int)followed, moves.Length);
    var part = (float)(followed - whole);
    var previous = graphics.SmoothingMode;
    graphics.SmoothingMode = SmoothingMode.AntiAlias;
    using var trail = new Pen(Color.FromArgb(150, Theme.Part2), Math.Max(1.5f, cell * 0.25f))
    {
        LineJoin = LineJoin.Round,
        StartCap = LineCap.Round,
        EndCap = LineCap.Round,
    };
    using var robotBrush = new SolidBrush(Theme.Text);
    using var homeBrush = new SolidBrush(Theme.Part2);
    foreach (var path in map.Shared.Paths)
    {
        var points = new List<PointF>();
        foreach (var at in path.Take(whole + 1))
        {
            var centre = Centre(at);
            if (points.Count == 0 || points[^1] != centre)
            {
                points.Add(centre);
            }
        }
        var robot = points[^1];
        if (whole < moves.Length)
        {
            var (from, to) = (Centre(path[whole]), Centre(path[whole + 1]));
            if (from == to)
            {
                // Facing a wall: a nudge towards it and back.
                var (rowStep, columnStep) = Map.Steps[DirectionLetters.IndexOf(moves[whole])];
                var nudge = (float)Math.Sin(Math.PI * part) * 0.22f * cell;
                robot = new PointF(from.X + columnStep * nudge, from.Y + rowStep * nudge);
            }
            else
            {
                robot = new PointF(from.X + (to.X - from.X) * part, from.Y + (to.Y - from.Y) * part);
                points.Add(robot);
            }
        }
        if (points.Count > 1)
        {
            graphics.DrawLines(trail, [.. points]);
        }
        var radius = cell * 0.42f;
        graphics.FillEllipse(whole >= moves.Length ? homeBrush : robotBrush, robot.X - radius, robot.Y - radius, 2 * radius, 2 * radius);
    }
    graphics.SmoothingMode = previous;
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
#endif

/// <summary>A cell on a map.</summary>
/// <param name="Row">Its row, from 0 at the top.</param>
/// <param name="Column">Its column, from 0 at the left.</param>
readonly record struct Cell(int Row, int Column);

/// <summary>One map.</summary>
/// <param name="Cells">Its rows of characters.</param>
record Map(char[][] Cells)
{
    /// <summary>The character for a wall.</summary>
    public const char Wall = '#';

    /// <summary>The map's rows.</summary>
    public int Rows => Cells.Length;

    /// <summary>The map's columns.</summary>
    public int Columns => Cells[0].Length;

    /// <summary>A step up, right, down and left, as changes in row and column.</summary>
    public static readonly (int Row, int Column)[] Steps = [(-1, 0), (0, 1), (1, 0), (0, -1)];

    /// <summary>Every cell holding one of some characters, in reading order.</summary>
    public Cell[] Find(params char[] wanted) =>
        [.. Enumerable.Range(0, Rows).SelectMany(row => Enumerable.Range(0, Columns)
            .Where(column => wanted.Contains(Cells[row][column])).Select(column => new Cell(row, column)))];

    /// <summary>Whether a cell is on the map and not a wall.</summary>
    public bool IsOpen(int row, int column) => row >= 0 && row < Rows && column >= 0 && column < Columns && Cells[row][column] != Wall;

    /// <summary>The cells a step up, right, down or left that are on the map and not walls.</summary>
    public IEnumerable<Cell> Neighbours(Cell cell) =>
        Steps.Where(step => IsOpen(cell.Row + step.Row, cell.Column + step.Column))
            .Select(step => new Cell(cell.Row + step.Row, cell.Column + step.Column));

    /// <summary>Where an instruction takes a robot: a step that way, unless a wall is there.</summary>
    /// <param name="cell">Where the robot is.</param>
    /// <param name="direction">The direction, as an index into <see cref="Steps"/>.</param>
    /// <returns>The robot's new cell.</returns>
    public Cell Move(Cell cell, int direction)
    {
        var (row, column) = (cell.Row + Steps[direction].Row, cell.Column + Steps[direction].Column);
        return IsOpen(row, column) ? new Cell(row, column) : cell;
    }
}

/// <summary>One robot's route.</summary>
/// <param name="Path">The cells from the robot to its target.</param>
/// <param name="Reachable">How many targets the robot could reach at all.</param>
record Route(Cell[] Path, int Reachable)
{
    /// <summary>The steps the robot takes.</summary>
    public int Steps => Path.Length - 1;
}

/// <summary>A solved map.</summary>
/// <param name="Number">The map's number, from 1.</param>
/// <param name="Map">The map.</param>
/// <param name="Routes">Each robot's route, robots in reading order.</param>
/// <param name="Flood">Each cell's distance to the nearest target, or -1 for walls and cells cut off.</param>
/// <param name="Shared">Part 2's instructions for all the robots at once.</param>
record MapResult(int Number, Map Map, Route[] Routes, int[,] Flood, SharedInstructions Shared)
{
    /// <summary>The steps all the map's robots take.</summary>
    public long Total => Routes.Sum(route => (long)route.Steps);
}

/// <summary>Part 2's instructions for one map, given to every robot at once.</summary>
/// <param name="Moves">The instructions, as letters U, R, D and L.</param>
/// <param name="Paths">Each robot's cell before and after each instruction.</param>
/// <param name="Explored">How many sets of positions the search took from its queue.</param>
/// <param name="Distinct">How many kinds of robot it searched (robots that always move alike count once).</param>
record SharedInstructions(string Moves, Cell[][] Paths, int Explored, int Distinct);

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
/// <param name="Maps">Every map, solved.</param>
record VisualisationData(MapResult[] Maps);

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
