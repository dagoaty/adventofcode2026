#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 6
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh 6` from the repository root builds day6/publish/day6.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.

#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Runtime.CompilerServices;
using System.Windows.Forms;
#endif

const string Title = "Day 6";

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
/// <returns>Both answers, with the IDs' links and the grid rebuilt from them.</returns>
static Result Solve(string filename, bool debug)
{
    var network = ParseInput(filename);
    if (debug)
    {
        Console.WriteLine(
            $"Loaded {network.Lines.Length} lines naming {network.Ids.Length} IDs and {network.LinkCount} links");
    }
    var grid = BuildGrid(network);
    var placed = PlaceGrid(network, grid);
    var data = new VisualisationData(network, grid, placed);
#if WINDOWS
    // Simulate the window's map now, while the window shows it's busy, not on its first frame.
    _ = data.Layout;
#endif
    return new Result(SolvePart1(network, grid), SolvePart2(placed), data);
}

/// <summary>
/// Reads the puzzle input: each line is an ID, a dash, and the IDs next to it, comma-separated,
/// such as <c>5-7,6,2</c>. Each pair of neighbours is listed once, from either side, so some
/// IDs never start a line.
/// </summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The IDs in the order they're first named, who's next to whom, and each line's links.</returns>
/// <exception cref="InvalidDataException">If a line has no dash.</exception>
static Network ParseInput(string filename)
{
    var indexes = new Dictionary<string, int>();
    var neighbours = new List<List<int>>();
    var lines = new List<Link[]>();

    // IDs are kept as text, and numbered in the order they're first named.
    int IndexOf(string id)
    {
        if (!indexes.TryGetValue(id, out var index))
        {
            index = indexes.Count;
            indexes[id] = index;
            neighbours.Add([]);
        }
        return index;
    }

    foreach (var text in File.ReadLines(filename).Select(line => line.Trim()).Where(line => line.Length > 0))
    {
        var parts = text.Split('-', 2);
        if (parts.Length != 2)
        {
            throw new InvalidDataException($"Expected an ID, a dash and its neighbours, not \"{text}\"");
        }
        var from = IndexOf(parts[0].Trim());
        var links = parts[1].Split(',').Select(id => new Link(from, IndexOf(id.Trim()))).ToArray();
        foreach (var (a, b) in links)
        {
            neighbours[a].Add(b);
            neighbours[b].Add(a);
        }
        lines.Add(links);
    }
    return new Network([.. indexes.Keys], [.. neighbours.Select(list => list.ToArray())], [.. lines]);
}

/// <summary>Counts the steps along links from one ID to every other (a breadth-first search).</summary>
/// <param name="network">The IDs and their links.</param>
/// <param name="start">The ID to count from.</param>
/// <returns>The steps to each ID, by index: -1 for an ID that can't be reached.</returns>
static int[] StepsFrom(Network network, int start)
{
    var steps = new int[network.Ids.Length];
    Array.Fill(steps, -1);
    steps[start] = 0;
    var queue = new Queue<int>([start]);
    while (queue.TryDequeue(out var id))
    {
        foreach (var neighbour in network.Neighbours[id])
        {
            if (steps[neighbour] < 0)
            {
                steps[neighbour] = steps[id] + 1;
                queue.Enqueue(neighbour);
            }
        }
    }
    return steps;
}

/// <summary>
/// Rebuilds the grid the IDs sit in from who's next to whom. A corner has 2 neighbours. Put
/// one corner, A, top left, and the corner nearest it, B, top right: those two share the
/// grid's shorter side, so the steps from A to B make the width less 1. An ID at row r and
/// column c is then r + c steps from A and r + (width − 1 − c) from B, which gives r and c.
/// The links can't tell a grid from its rotations and mirror images; this builds one of them.
/// </summary>
/// <param name="network">The IDs and their links.</param>
/// <returns>The index of the ID in each square, by row and column.</returns>
/// <exception cref="InvalidDataException">If the links don't make a rectangular grid.</exception>
static int[,] BuildGrid(Network network)
{
    var count = network.Ids.Length;
    var corners = Enumerable.Range(0, count).Where(id => network.Neighbours[id].Length == 2).ToArray();
    if (corners.Length != 4)
    {
        throw new InvalidDataException(
            $"A grid has 4 corners (IDs with 2 neighbours), but these links have {corners.Length}");
    }
    var fromA = StepsFrom(network, corners[0]);
    var cornerB = corners[1..].MinBy(corner => fromA[corner]);
    var width = fromA[cornerB] + 1;
    if (width < 2 || count % width != 0)
    {
        throw new InvalidDataException($"{count} IDs can't fill a grid {width} wide");
    }
    var height = count / width;
    var fromB = StepsFrom(network, cornerB);

    var grid = new int[height, width];
    var rows = new int[count];
    var columns = new int[count];
    var filled = new bool[height, width];
    for (var id = 0; id < count; id++)
    {
        // From the two step counts: row × 2 and column × 2, which must both be even.
        var twiceRow = fromA[id] + fromB[id] - (width - 1);
        var twiceColumn = fromA[id] - fromB[id] + (width - 1);
        var (row, column) = (twiceRow / 2, twiceColumn / 2);
        if (fromA[id] < 0 || twiceRow % 2 != 0 || twiceColumn % 2 != 0
            || row < 0 || row >= height || column < 0 || column >= width || filled[row, column])
        {
            throw new InvalidDataException($"ID {network.Ids[id]} has no place in a {width} × {height} grid");
        }
        grid[row, column] = id;
        filled[row, column] = true;
        (rows[id], columns[id]) = (row, column);
    }

    // Every square is filled once; the links must be exactly the grid's: each joins two
    // squares side by side, and there are as many as the grid has.
    foreach (var (a, b) in network.Lines.SelectMany(links => links))
    {
        if (Math.Abs(rows[a] - rows[b]) + Math.Abs(columns[a] - columns[b]) != 1)
        {
            throw new InvalidDataException($"IDs {network.Ids[a]} and {network.Ids[b]} are linked but not side by side");
        }
    }
    var gridLinks = height * (width - 1) + width * (height - 1);
    if (network.LinkCount != gridLinks)
    {
        throw new InvalidDataException($"A {width} × {height} grid has {gridLinks} links, not {network.LinkCount}");
    }
    return grid;
}

/// <summary>Finds the grid's middle square.</summary>
/// <param name="grid">The grid.</param>
/// <returns>The middle square's row and column, counted from 0.</returns>
/// <exception cref="InvalidDataException">If a side has an even length, so there's no single middle.</exception>
static (int Row, int Column) Middle(int[,] grid)
{
    var (height, width) = (grid.GetLength(0), grid.GetLength(1));
    if (height % 2 == 0 || width % 2 == 0)
    {
        throw new InvalidDataException($"A {width} × {height} grid has no single middle square");
    }
    return (height / 2, width / 2);
}

/// <summary>Part 1: the ID in the middle of the grid.</summary>
/// <param name="network">The IDs and their links.</param>
/// <param name="grid">The grid rebuilt from the links.</param>
/// <returns>The middle ID, with where it is.</returns>
static Answer SolvePart1(Network network, int[,] grid)
{
    var (row, column) = Middle(grid);
    return new(
        network.Ids[grid[row, column]],
        $"row {row + 1}, column {column + 1} of {grid.GetLength(1)} × {grid.GetLength(0)}");
}

/// <summary>
/// The coordinates the puzzle gives some lights, and the light whose coordinates it asks for:
/// for the real input, then for the example. Whichever fits the grid is used.
/// </summary>
/// <returns>The placements.</returns>
static Placement[] Placements() =>
[
    new([new("1", 47, 30), new("2", 29, 59), new("3", 56, 35)], "2026"),
    new([new("1", 11, 20), new("2", 10, 22), new("3", 12, 20)], "7"),
];

/// <summary>
/// Places the rebuilt grid on the puzzle's coordinates. For each placement, it tries the 8
/// ways to turn or mirror the grid, each shifted so the first anchor lands on its coordinates,
/// and keeps the way that puts every anchor on its coordinates. Three anchors not in a line
/// allow only one way.
/// </summary>
/// <param name="network">The IDs.</param>
/// <param name="grid">The rebuilt grid.</param>
/// <returns>The grid on the coordinates, from the first placement that fits exactly one way; null if none does.</returns>
static PlacedGrid? PlaceGrid(Network network, int[,] grid)
{
    var (height, width) = (grid.GetLength(0), grid.GetLength(1));
    var indexOf = new Dictionary<string, int>();
    for (var id = 0; id < network.Ids.Length; id++)
    {
        indexOf[network.Ids[id]] = id;
    }
    var squareOf = new (int Row, int Column)[network.Ids.Length];
    for (var row = 0; row < height; row++)
    {
        for (var column = 0; column < width; column++)
        {
            squareOf[grid[row, column]] = (row, column);
        }
    }

    foreach (var placement in Placements())
    {
        var anchors = placement.Anchors;
        if (!anchors.All(anchor => indexOf.ContainsKey(anchor.Id)) || !indexOf.ContainsKey(placement.SoughtId))
        {
            continue;
        }
        var start = squareOf[indexOf[anchors[0].Id]];
        var fits = new List<Orientation>();
        foreach (var swapped in new[] { false, true })
        {
            foreach (var (firstSign, secondSign) in new[] { (1, 1), (1, -1), (-1, 1), (-1, -1) })
            {
                var (along, across) = swapped ? (start.Column, start.Row) : (start.Row, start.Column);
                var orientation = new Orientation(
                    swapped, firstSign, secondSign, anchors[0].First - firstSign * along, anchors[0].Second - secondSign * across);
                if (anchors.All(anchor => orientation.Apply(squareOf[indexOf[anchor.Id]]) == (anchor.First, anchor.Second)))
                {
                    fits.Add(orientation);
                }
            }
        }
        if (fits.Count != 1)
        {
            continue;
        }

        // The grid as placed: rows by first coordinate, columns by second.
        var placedAs = fits[0];
        var (placedHeight, placedWidth) = placedAs.Swapped ? (width, height) : (height, width);
        var origin = (First: int.MaxValue, Second: int.MaxValue);
        for (var id = 0; id < network.Ids.Length; id++)
        {
            var (first, second) = placedAs.Apply(squareOf[id]);
            origin = (Math.Min(origin.First, first), Math.Min(origin.Second, second));
        }
        var squares = new int[placedHeight, placedWidth];
        for (var id = 0; id < network.Ids.Length; id++)
        {
            var (first, second) = placedAs.Apply(squareOf[id]);
            squares[first - origin.First, second - origin.Second] = id;
        }
        var sought = indexOf[placement.SoughtId];
        return new PlacedGrid(placement, placedAs, squares, origin, sought, placedAs.Apply(squareOf[sought]));
    }
    return null;
}

/// <summary>Part 2: the sought light's coordinates, once the grid is placed on the puzzle's coordinates.</summary>
/// <param name="placed">The grid on the coordinates, if a placement fitted.</param>
/// <returns>The coordinates as <c>first,second</c>, with how the grid was turned.</returns>
static Answer SolvePart2(PlacedGrid? placed) =>
    placed is null
        ? new("—", "none of the given coordinates fit this grid")
        : new(
            $"{placed.SoughtAt.First},{placed.SoughtAt.Second}",
            $"ID {placed.Placement.SoughtId}, with the grid {placed.Orientation.Description}");

/// <summary>Lists a placement's anchors and their coordinates.</summary>
/// <param name="placement">The placement.</param>
/// <returns>Such as "1 at 11,20, 2 at 10,22 and 3 at 12,20".</returns>
static string AnchorList(Placement placement)
{
    var anchors = placement.Anchors.Select(anchor => $"{anchor.Id} at {anchor.First},{anchor.Second}").ToArray();
    return anchors.Length == 1 ? anchors[0] : string.Join(", ", anchors[..^1]) + " and " + anchors[^1];
}

#if !WINDOWS
/// <summary>How many rows and columns either side of the middle the console map shows, without --debug.</summary>
const int ConsoleMapReach = 4;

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
/// Prints the grid as a map: placed on the puzzle's coordinates (first down, second across)
/// if they fit, with the area around the middle boxed, then the area around the sought light.
/// With <c>--debug</c>, each map is the whole grid.
/// </summary>
/// <param name="data">The IDs' links, the grid rebuilt from them, and the grid placed.</param>
/// <param name="debug">Whether to show the whole grid.</param>
static void PrintVisualisation(VisualisationData data, bool debug)
{
    var (network, placed) = (data.Network, data.Placed);
    var grid = placed?.Squares ?? data.Grid;
    var (height, width) = (grid.GetLength(0), grid.GetLength(1));
    Console.WriteLine(
        $"{network.Lines.Length:N0} lines link {network.Ids.Length:N0} IDs into a {width} × {height} grid "
        + $"({network.LinkCount:N0} links).");
    if (placed is null)
    {
        Console.WriteLine("None of the given coordinates fit it, so it's shown as rebuilt.");
    }
    else
    {
        Console.WriteLine(
            $"Placed on the coordinates by {AnchorList(placed.Placement)}: the grid {placed.Orientation.Description}. "
            + $"First coordinate down ({placed.Origin.First}–{placed.Origin.First + height - 1}), "
            + $"second across ({placed.Origin.Second}–{placed.Origin.Second + width - 1}).");
    }
    Console.WriteLine();
    PrintMapAround(network, grid, Middle(grid), "the middle", placed?.Origin, debug);
    if (placed is not null)
    {
        var sought = (placed.SoughtAt.First - placed.Origin.First, placed.SoughtAt.Second - placed.Origin.Second);
        PrintMapAround(network, grid, sought, $"ID {placed.Placement.SoughtId}", placed.Origin, debug);
    }
}

/// <summary>Prints the map around one square, which is boxed: a few squares either side, or with --debug the whole grid.</summary>
/// <param name="network">The IDs.</param>
/// <param name="grid">The grid.</param>
/// <param name="centre">The square to box and show around.</param>
/// <param name="name">What the square is, for the heading.</param>
/// <param name="origin">The coordinates of the grid's top-left square, if it's placed on coordinates.</param>
/// <param name="debug">Whether to show the whole grid.</param>
static void PrintMapAround(
    Network network, int[,] grid, (int Row, int Column) centre, string name, (int First, int Second)? origin, bool debug)
{
    var (height, width) = (grid.GetLength(0), grid.GetLength(1));
    var reach = debug ? Math.Max(height, width) : ConsoleMapReach;
    var rows = (First: Math.Max(0, centre.Row - reach), Last: Math.Min(height - 1, centre.Row + reach));
    var columns = (First: Math.Max(0, centre.Column - reach), Last: Math.Min(width - 1, centre.Column + reach));

    string Span((int First, int Last) range, int start) => $"{range.First + start}–{range.Last + start}";
    var where = origin is { } placedAt
        ? $"first {Span(rows, placedAt.First)}, second {Span(columns, placedAt.Second)}"
        : $"rows {Span(rows, 1)}, columns {Span(columns, 1)}";
    Console.WriteLine(rows == (0, height - 1) && columns == (0, width - 1)
        ? $"The whole grid, with {name} boxed:"
        : $"Around {name} (boxed): {where}. --debug shows the whole grid.");
    Console.WriteLine();
    foreach (var line in MapText(network, grid, rows, columns, centre, origin))
    {
        Console.WriteLine(line);
    }
    Console.WriteLine();
}

/// <summary>
/// Draws part of the grid as text: the IDs joined by box-drawing lines, and one square in a
/// heavy box. Each square takes a slot: a space, the ID centred, a space. Its box replaces
/// those spaces and the spacer rows' characters above and below it. When the grid is placed on
/// coordinates, they're written down the left (first) and along the top (second).
/// </summary>
/// <param name="network">The IDs.</param>
/// <param name="grid">The grid.</param>
/// <param name="rows">The first and last rows to draw.</param>
/// <param name="columns">The first and last columns to draw.</param>
/// <param name="boxed">The square to box.</param>
/// <param name="origin">The coordinates of the grid's top-left square, if it's placed on coordinates.</param>
/// <returns>The map's lines.</returns>
static IEnumerable<string> MapText(
    Network network, int[,] grid, (int First, int Last) rows, (int First, int Last) columns, (int Row, int Column) boxed,
    (int First, int Second)? origin)
{
    const string Across = "───";
    const string Gap = "   ";
    var cellWidth = 0;
    for (var row = rows.First; row <= rows.Last; row++)
    {
        for (var column = columns.First; column <= columns.Last; column++)
        {
            cellWidth = Math.Max(cellWidth, network.Ids[grid[row, column]].Length);
        }
    }
    // Where, within the ID, a link up or down meets it.
    var linkOffset = (cellWidth - 1) / 2;
    // The margin for the first coordinates, and a square's slot with the gap after it.
    var marginWidth = origin is { } leftOrigin
        ? Math.Max($"{leftOrigin.First + rows.First}".Length, $"{leftOrigin.First + rows.Last}".Length) + 1
        : 0;
    var stride = cellWidth + 2 + Gap.Length;

    string Margin(int? row) => row is { } labelled && origin is { } rowOrigin
        ? $"{rowOrigin.First + labelled}".PadLeft(marginWidth - 1) + " "
        : new string(' ', marginWidth);

    // The second coordinates, each centred over where its column's links meet the IDs.
    string Ruler((int First, int Second) topOrigin)
    {
        var text = new char[marginWidth + (columns.Last - columns.First + 1) * stride + 8];
        Array.Fill(text, ' ');
        for (var column = columns.First; column <= columns.Last; column++)
        {
            var label = $"{topOrigin.Second + column}";
            var centre = marginWidth + (column - columns.First) * stride + 1 + linkOffset;
            label.CopyTo(text.AsSpan(Math.Max(0, centre - (label.Length - 1) / 2)));
        }
        return new string(text).TrimEnd();
    }

    string Centred(string id) => id.PadLeft((cellWidth + id.Length) / 2).PadRight(cellWidth);

    string Spanning(char fill, char link) => new string(fill, linkOffset) + link + new string(fill, cellWidth - linkOffset - 1);

    string IdRow(int row)
    {
        var text = new System.Text.StringBuilder();
        for (var column = columns.First; column <= columns.Last; column++)
        {
            var isBoxed = (row, column) == boxed;
            if (column > columns.First)
            {
                text.Append(Across);
            }
            text.Append(!isBoxed ? ' ' : column > columns.First ? '┨' : '┃');
            text.Append(Centred(network.Ids[grid[row, column]]));
            text.Append(!isBoxed ? ' ' : column < columns.Last ? '┠' : '┃');
        }
        return text.ToString().TrimEnd();
    }

    // The spacer row below a row: links down to the next row, and the box's border.
    string SpacerRow(int row)
    {
        var text = new System.Text.StringBuilder();
        var linksDown = row >= rows.First && row < rows.Last;
        for (var column = columns.First; column <= columns.Last; column++)
        {
            if (column > columns.First)
            {
                text.Append(Gap);
            }
            if ((row, column) == boxed)
            {
                text.Append('┗').Append(Spanning('━', linksDown ? '┯' : '━')).Append('┛');
            }
            else if ((row + 1, column) == boxed)
            {
                text.Append('┏').Append(Spanning('━', linksDown ? '┷' : '━')).Append('┓');
            }
            else
            {
                text.Append(' ').Append(linksDown ? Spanning(' ', '│') : new string(' ', cellWidth)).Append(' ');
            }
        }
        return text.ToString().TrimEnd();
    }

    if (origin is { } rulerOrigin)
    {
        yield return Ruler(rulerOrigin);
    }
    for (var row = rows.First - 1; row <= rows.Last; row++)
    {
        if (row >= rows.First)
        {
            yield return Margin(row) + IdRow(row);
        }
        var spacer = SpacerRow(row);
        if (spacer.Length > 0)
        {
            yield return Margin(null) + spacer;
        }
    }
}
#endif

#if WINDOWS
/// <summary>Steps after the last line for the map to ease from where the springs left it into the exact grid.</summary>
const int StraightenSteps = 100;
/// <summary>Steps for the straightened grid to turn onto the puzzle's coordinates, when they fit.</summary>
const int OrientSteps = 100;
/// <summary>How many lines a new link or ID stays highlighted for, fading.</summary>
const double NewFadeLines = 30;
const int MapMargin = 28;
/// <summary>Height of the status text above the map.</summary>
const int StatusHeight = 56;
const int MinCanvasHeight = 420;
/// <summary>The largest a grid square is drawn, in pixels, so small inputs aren't drawn huge.</summary>
const float MaxSquareSize = 80;
/// <summary>Squares at least this big, in pixels, have their IDs written on them.</summary>
const float LabelledSquareSize = 34;
/// <summary>A link this much longer than the typical link (as a fraction) is drawn fully red.</summary>
const float FullStrain = 1.2f;
/// <summary>How many shades links are drawn in, from at rest to fully stretched.</summary>
const int StrainShades = 8;

/// <summary>
/// A step per line of the input, then the steps easing into the exact grid, then those turning
/// it onto the puzzle's coordinates.
/// </summary>
/// <param name="data">The IDs' links and the grid.</param>
/// <returns>The number of steps.</returns>
static int AnimationSteps(VisualisationData data) =>
    data.Network.Lines.Length + StraightenSteps + (data.Placed is null ? 0 : OrientSteps);

/// <summary>
/// The middle isn't known until every line is read and the grid rebuilt, so part 1 shows how
/// far the reading has got; it's known while the grid turns, but part 2 isn't until it's placed.
/// </summary>
/// <param name="data">The IDs' links and the grid.</param>
/// <param name="step">How many steps have been done.</param>
/// <returns>Both answers so far.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var lines = data.Network.Lines.Length;
    if (step < lines)
    {
        return (new Answer("—", $"{step:N0} of {lines:N0} lines read"), new Answer("—"));
    }
    return step < lines + StraightenSteps
        ? (new Answer("—", "straightening the grid"), new Answer("—"))
        : (SolvePart1(data.Network, data.Grid), new Answer("—", "turning the grid onto the coordinates"));
}

/// <summary>The map fits the window, unless the window is too small for it.</summary>
/// <param name="data">The IDs' links and the grid.</param>
/// <param name="available">The visible area, in 96-DPI pixels.</param>
/// <param name="step">Unused: the layout is the same throughout.</param>
/// <returns>The height to draw in, in 96-DPI pixels.</returns>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, MinCanvasHeight);

/// <summary>
/// Draws the map at a step: while lines are being read, the spring simulation's map, with the
/// links coloured by how stretched they are and the newest highlighted; then the map easing
/// into the exact grid, and the middle lighting up; then the grid turning onto the puzzle's
/// coordinates, which appear round it, with the anchors and the sought light marked.
/// </summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">The IDs' links and the grid.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">How many steps have been done, fractional while doing the next.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    var (network, layout) = (data.Network, data.Layout);
    var lines = network.Lines.Length;
    var count = network.Ids.Length;

    // Where each ID is, and how far it has faded in, between the two frames either side of
    // the step; after the last line, between the last frame and the exact grid.
    var position = new PointF[count];
    var shown = new float[count];
    RectangleF view;
    float spacing;
    var straightened = 0f;
    var turned = 0f;
    if (step < lines)
    {
        var frame = (int)Math.Floor(step);
        var progress = (float)(step - frame);
        var (from, to) = (layout.Frames[frame], layout.Frames[frame + 1]);
        for (var id = 0; id < count; id++)
        {
            var appears = layout.AppearsAt[id];
            if (appears <= frame)
            {
                shown[id] = 1;
                position[id] = new(Lerp(from[2 * id], to[2 * id], progress), Lerp(from[2 * id + 1], to[2 * id + 1], progress));
            }
            else if (appears == frame + 1)
            {
                shown[id] = progress;
                position[id] = new(to[2 * id], to[2 * id + 1]);
            }
        }
        view = LerpRectangle(layout.Views[frame], layout.Views[frame + 1], progress);
        spacing = Lerp(layout.Spacings[frame], layout.Spacings[frame + 1], progress);
    }
    else if (data.Placed is null || step < lines + StraightenSteps)
    {
        straightened = Smooth((float)Math.Min(1, (step - lines) / StraightenSteps));
        var (from, to) = (layout.Frames[lines], layout.Target);
        for (var id = 0; id < count; id++)
        {
            shown[id] = 1;
            position[id] = new(Lerp(from[2 * id], to[2 * id], straightened), Lerp(from[2 * id + 1], to[2 * id + 1], straightened));
        }
        view = LerpRectangle(layout.Views[lines], layout.TargetView, straightened);
        spacing = Lerp(layout.Spacings[lines], layout.TargetSpacing, straightened);
    }
    else
    {
        // Mirror the grid, if it needs it, like a card turning over (squeezing across, then
        // widening the other way round), while turning it.
        straightened = 1;
        turned = Smooth((float)Math.Min(1, (step - lines - StraightenSteps) / OrientSteps));
        var (angle, mirrored) = TurnOntoCoordinates(data);
        var (cos, sin) = (MathF.Cos(angle * turned), MathF.Sin(angle * turned));
        var squeeze = mirrored ? MathF.Cos(MathF.PI * turned) : 1;
        var target = layout.Target;
        for (var id = 0; id < count; id++)
        {
            shown[id] = 1;
            var (x, y) = (target[2 * id] * squeeze, target[2 * id + 1]);
            position[id] = new(x * cos - y * sin, x * sin + y * cos);
        }
        // The view turns with the grid (not squeezing with it, so it doesn't zoom in and out).
        var (halfWidth, halfHeight) = (layout.TargetView.Width / 2, layout.TargetView.Height / 2);
        var (turnedWidth, turnedHeight) = (
            halfWidth * MathF.Abs(cos) + halfHeight * MathF.Abs(sin), halfWidth * MathF.Abs(sin) + halfHeight * MathF.Abs(cos));
        view = new RectangleF(-turnedWidth, -turnedHeight, 2 * turnedWidth, 2 * turnedHeight);
        spacing = layout.TargetSpacing;
    }

    // Fit the view to the map area, no bigger than the largest square size, and turn map
    // positions into pixels.
    var area = RectangleF.FromLTRB(
        bounds.Left + MapMargin, bounds.Top + StatusHeight + MapMargin / 2f, bounds.Right - MapMargin, bounds.Bottom - MapMargin);
    var scale = Math.Min(
        MaxSquareSize / spacing, Math.Min(area.Width / Math.Max(view.Width, 0.01f), area.Height / Math.Max(view.Height, 0.01f)));
    var viewCentre = new PointF(view.X + view.Width / 2, view.Y + view.Height / 2);
    var areaCentre = new PointF(area.X + area.Width / 2, area.Y + area.Height / 2);
    for (var id = 0; id < count; id++)
    {
        position[id] = new(
            areaCentre.X + (position[id].X - viewCentre.X) * scale, areaCentre.Y + (position[id].Y - viewCentre.Y) * scale);
    }
    var squareSize = spacing * scale;
    var labelled = squareSize >= LabelledSquareSize;

    DrawLinks(graphics, network, position, shown, step, squareSize);
    DrawIds(graphics, network, layout, position, shown, step, squareSize, labelled);
    if (straightened > 0)
    {
        DrawMiddle(graphics, data, position, squareSize, labelled, Math.Clamp((straightened - 0.6f) / 0.4f, 0, 1));
    }
    if (turned > 0)
    {
        DrawPlacement(graphics, data, position, squareSize, labelled, Math.Clamp((turned - 0.6f) / 0.4f, 0, 1));
    }
    DrawStatus(graphics, data, bounds, step, straightened, turned);
}

/// <summary>
/// Draws the links read so far: grey at rest, redder the more a link is stretched beyond the
/// typical link, and the newest in green, fading over the next lines.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="network">The IDs' links, line by line.</param>
/// <param name="position">Each ID's position, in pixels.</param>
/// <param name="shown">How far each ID has faded in: 0 if it isn't on the map yet.</param>
/// <param name="step">How many steps have been done.</param>
/// <param name="squareSize">The typical link's length, in pixels.</param>
static void DrawLinks(Graphics graphics, Network network, PointF[] position, float[] shown, double step, float squareSize)
{
    var shades = new GraphicsPath[StrainShades];
    for (var shade = 0; shade < StrainShades; shade++)
    {
        shades[shade] = new GraphicsPath();
    }
    var newest = new List<(PointF From, PointF To, float Newness)>();
    var linesRead = Math.Min(network.Lines.Length, (int)Math.Ceiling(step));
    for (var line = 0; line < linesRead; line++)
    {
        var newness = 1 - (float)Math.Clamp((step - line) / NewFadeLines, 0, 1);
        foreach (var (a, b) in network.Lines[line])
        {
            if (shown[a] == 0 || shown[b] == 0)
            {
                continue;
            }
            var (from, to) = (position[a], position[b]);
            var length = MathF.Sqrt((to.X - from.X) * (to.X - from.X) + (to.Y - from.Y) * (to.Y - from.Y));
            var strain = Math.Clamp((length / squareSize - 1) / FullStrain, 0, 1);
            var shade = shades[(int)MathF.Round(strain * (StrainShades - 1))];
            shade.StartFigure();
            shade.AddLine(from, to);
            if (newness > 0)
            {
                newest.Add((from, to, newness));
            }
        }
    }

    var width = Math.Clamp(squareSize / 12, 1, 2.5f);
    for (var shade = 0; shade < StrainShades; shade++)
    {
        using var pen = new Pen(StrainColour(shade / (float)(StrainShades - 1)), width);
        graphics.DrawPath(pen, shades[shade]);
        shades[shade].Dispose();
    }
    foreach (var (from, to, newness) in newest)
    {
        using var pen = new Pen(Color.FromArgb((int)(255 * newness), NewColour()), width + 2 * newness);
        graphics.DrawLine(pen, from, to);
    }
}

/// <summary>
/// Draws the IDs on the map: dots, or circles with the ID written in when the squares are big
/// enough; the newest green, fading over the next lines.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="network">The IDs.</param>
/// <param name="layout">The simulated map, for when each ID appears.</param>
/// <param name="position">Each ID's position, in pixels.</param>
/// <param name="shown">How far each ID has faded in: 0 if it isn't on the map yet.</param>
/// <param name="step">How many steps have been done.</param>
/// <param name="squareSize">The typical link's length, in pixels.</param>
/// <param name="labelled">Whether to write the IDs in.</param>
static void DrawIds(
    Graphics graphics, Network network, SpringLayout layout, PointF[] position, float[] shown, double step,
    float squareSize, bool labelled)
{
    var radius = labelled ? Math.Min(squareSize * 0.32f, 18) : Math.Clamp(squareSize * 0.12f, 1.6f, 5);
    using var textBrush = new SolidBrush(Theme.Text);
    using var dots = new GraphicsPath();
    using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    using var outline = new Pen(Theme.MutedText, 1.2f);
    for (var id = 0; id < position.Length; id++)
    {
        if (shown[id] == 0)
        {
            continue;
        }
        // An ID grows in as it appears.
        var size = radius * shown[id];
        var circle = new RectangleF(position[id].X - size, position[id].Y - size, 2 * size, 2 * size);
        var newness = 1 - (float)Math.Clamp((step - (layout.AppearsAt[id] - 1)) / NewFadeLines, 0, 1);
        if (labelled)
        {
            using var fill = new SolidBrush(Blend(Theme.Surface, NewColour(), newness * 0.35f));
            graphics.FillEllipse(fill, circle);
            graphics.DrawEllipse(outline, circle);
            graphics.DrawString(network.Ids[id], Theme.Small, textBrush, position[id], centred);
        }
        else if (newness > 0)
        {
            using var fill = new SolidBrush(Blend(Theme.Text, NewColour(), newness));
            graphics.FillEllipse(fill, circle);
        }
        else
        {
            dots.AddEllipse(circle);
        }
    }
    graphics.FillPath(textBrush, dots);
}

/// <summary>Lights up the middle ID and its links to its neighbours, in part 1's colour.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">The IDs and the grid.</param>
/// <param name="position">Each ID's position, in pixels.</param>
/// <param name="squareSize">A grid square's size, in pixels.</param>
/// <param name="labelled">Whether the IDs are written in.</param>
/// <param name="strength">How far it has lit up, from 0 to 1.</param>
static void DrawMiddle(Graphics graphics, VisualisationData data, PointF[] position, float squareSize, bool labelled, float strength)
{
    if (strength <= 0)
    {
        return;
    }
    var grid = data.Grid;
    var (row, column) = Middle(grid);
    var middle = grid[row, column];
    var colour = Color.FromArgb((int)(255 * strength), Theme.Part1);
    using var pen = new Pen(colour, Math.Clamp(squareSize / 6, 2, 4)) { StartCap = LineCap.Round, EndCap = LineCap.Round };
    foreach (var (rowStep, columnStep) in new[] { (-1, 0), (1, 0), (0, -1), (0, 1) })
    {
        graphics.DrawLine(pen, position[middle], position[grid[row + rowStep, column + columnStep]]);
    }

    DrawHighlight(graphics, position[middle], data.Network.Ids[middle], null, Theme.Part1, squareSize, labelled, strength);
}

/// <summary>
/// Marks the grid's place on the puzzle's coordinates: the first coordinates down the left and
/// the second along the top (every so many, so they don't crowd), the anchors ringed with their
/// coordinates, and the sought light lit up in part 2's colour.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">The IDs and the grid placed on the coordinates.</param>
/// <param name="position">Each ID's position, in pixels.</param>
/// <param name="squareSize">A grid square's size, in pixels.</param>
/// <param name="labelled">Whether the IDs are written in.</param>
/// <param name="strength">How far it has appeared, from 0 to 1.</param>
static void DrawPlacement(Graphics graphics, VisualisationData data, PointF[] position, float squareSize, bool labelled, float strength)
{
    if (strength <= 0 || data.Placed is not { } placed)
    {
        return;
    }
    var (network, squares) = (data.Network, placed.Squares);
    var (height, width) = (squares.GetLength(0), squares.GetLength(1));
    var alpha = (int)(255 * strength);
    using var muted = new SolidBrush(Color.FromArgb(alpha, Theme.MutedText));
    var every = new[] { 1, 2, 5, 10, 20 }.FirstOrDefault(gap => gap * squareSize >= 28, 50);
    var clearance = labelled ? Math.Min(squareSize * 0.32f, 18) + 8 : Math.Max(squareSize * 0.5f, 8);
    for (var row = 0; row < height; row++)
    {
        var first = placed.Origin.First + row;
        if (first % every == 0)
        {
            var text = $"{first}";
            var size = graphics.MeasureString(text, Theme.Small);
            var square = position[squares[row, 0]];
            graphics.DrawString(text, Theme.Small, muted, square.X - clearance - size.Width, square.Y - size.Height / 2);
        }
    }
    for (var column = 0; column < width; column++)
    {
        var second = placed.Origin.Second + column;
        if (second % every == 0)
        {
            var text = $"{second}";
            var size = graphics.MeasureString(text, Theme.Small);
            var square = position[squares[0, column]];
            graphics.DrawString(text, Theme.Small, muted, square.X - size.Width / 2, square.Y - clearance - size.Height);
        }
    }

    using var ring = new Pen(Color.FromArgb(alpha, Theme.Part2), 2);
    using var anchorText = new SolidBrush(Color.FromArgb(alpha, Theme.Part2));
    var ringRadius = labelled ? Math.Min(squareSize * 0.32f, 18) + 4 : Math.Clamp(squareSize * 0.35f, 5, 9);
    foreach (var anchor in placed.Placement.Anchors)
    {
        var centre = position[Array.IndexOf(network.Ids, anchor.Id)];
        graphics.DrawEllipse(ring, centre.X - ringRadius, centre.Y - ringRadius, 2 * ringRadius, 2 * ringRadius);
        graphics.DrawString(
            $"{anchor.Id}: {anchor.First},{anchor.Second}", Theme.Small, anchorText, centre.X + ringRadius, centre.Y + ringRadius - 2);
    }
    var (soughtFirst, soughtSecond) = placed.SoughtAt;
    DrawHighlight(
        graphics, position[placed.Sought], network.Ids[placed.Sought], $"{placed.Placement.SoughtId} at {soughtFirst},{soughtSecond}",
        Theme.Part2, squareSize, labelled, strength);
}

/// <summary>
/// Lights up an ID in a colour: a filled circle with the ID written in, if the IDs are, else a
/// dot; and a label above it.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="centre">The ID's position, in pixels.</param>
/// <param name="id">The ID.</param>
/// <param name="label">The label above it; if null, the ID, or none if the ID is written in.</param>
/// <param name="colour">The colour to light it up in.</param>
/// <param name="squareSize">A grid square's size, in pixels.</param>
/// <param name="labelled">Whether the IDs are written in.</param>
/// <param name="strength">How far it has lit up, from 0 to 1.</param>
static void DrawHighlight(
    Graphics graphics, PointF centre, string id, string? label, Color colour, float squareSize, bool labelled, float strength)
{
    using var fill = new SolidBrush(Color.FromArgb((int)(255 * strength), colour));
    using var white = new SolidBrush(Color.FromArgb((int)(255 * strength), Color.White));
    using var centred = new StringFormat { Alignment = StringAlignment.Center, LineAlignment = StringAlignment.Center };
    float radius;
    if (labelled)
    {
        radius = Math.Min(squareSize * 0.32f, 18);
        graphics.FillEllipse(fill, centre.X - radius, centre.Y - radius, 2 * radius, 2 * radius);
        graphics.DrawString(id, Theme.Small, white, centre, centred);
    }
    else
    {
        radius = Math.Clamp(squareSize * 0.25f, 4, 8);
        graphics.FillEllipse(fill, centre.X - radius, centre.Y - radius, 2 * radius, 2 * radius);
        label ??= id;
    }
    if (label is null)
    {
        return;
    }
    var textSize = graphics.MeasureString(label, Theme.Heading);
    var box = new RectangleF(
        centre.X - textSize.Width / 2 - 6, centre.Y - radius - textSize.Height - 12, textSize.Width + 12, textSize.Height + 4);
    graphics.FillRoundedRectangle(fill, box, new SizeF(10, 10));
    graphics.DrawString(label, Theme.Heading, white, new PointF(box.X + box.Width / 2, box.Y + box.Height / 2), centred);
}

/// <summary>Describes how the window turns the grid onto the coordinates.</summary>
/// <param name="angle">The angle it turns by, in radians: clockwise, as the window's y axis points down.</param>
/// <param name="mirrored">Whether it's mirrored too.</param>
/// <returns>Such as "flipping it over and turning it a quarter clockwise".</returns>
static string TurnDescription(float angle, bool mirrored)
{
    var turn = (int)MathF.Round(angle / (MathF.PI / 2)) switch
    {
        0 => "",
        1 => "turning it a quarter clockwise",
        -1 => "turning it a quarter anticlockwise",
        _ => "turning it half round",
    };
    string[] moves = [.. new[] { mirrored ? "flipping it over" : "", turn }.Where(move => move.Length > 0)];
    return moves.Length == 0 ? "it's already the right way round" : string.Join(" and ", moves);
}

/// <summary>
/// How to turn the straightened grid in the window onto the puzzle's coordinates (the first
/// down, the second across): mirror it or not, then turn it by a multiple of a quarter. Found
/// by trying each way on three of the grid's corners.
/// </summary>
/// <param name="data">The grids and the simulated map.</param>
/// <returns>The angle to turn by, in radians, and whether to mirror it (across) first.</returns>
static (float Angle, bool Mirrored) TurnOntoCoordinates(VisualisationData data)
{
    var (grid, placed, layout) = (data.Grid, data.Placed!, data.Layout);
    var (height, width) = (grid.GetLength(0), grid.GetLength(1));
    var (placedHeight, placedWidth) = (placed.Squares.GetLength(0), placed.Squares.GetLength(1));
    var spacing = layout.TargetSpacing;

    // Where a square of the rebuilt grid ends up, about the placed grid's centre.
    PointF Wanted((int Row, int Column) square)
    {
        var (first, second) = placed.Orientation.Apply(square);
        return new(
            (second - placed.Origin.Second - (placedWidth - 1) / 2f) * spacing,
            (first - placed.Origin.First - (placedHeight - 1) / 2f) * spacing);
    }

    (int Row, int Column)[] corners = [(0, 0), (0, width - 1), (height - 1, 0)];
    foreach (var mirrored in new[] { false, true })
    {
        foreach (var angle in new[] { 0, MathF.PI / 2, -MathF.PI / 2, MathF.PI })
        {
            var (cos, sin) = (MathF.Round(MathF.Cos(angle)), MathF.Round(MathF.Sin(angle)));
            var fits = corners.All(corner =>
            {
                var id = grid[corner.Row, corner.Column];
                var (x, y) = (layout.Target[2 * id] * (mirrored ? -1 : 1), layout.Target[2 * id + 1]);
                var wanted = Wanted(corner);
                return MathF.Abs(x * cos - y * sin - wanted.X) + MathF.Abs(x * sin + y * cos - wanted.Y) < spacing / 2;
            });
            if (fits)
            {
                return (angle, mirrored);
            }
        }
    }
    return (0, false);
}

/// <summary>
/// Draws the text above the map: the line being read and the counts so far, or once every
/// line is read, what's happening to the grid; and the colours' legend on the right.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">The IDs' links, the grid and the simulated map.</param>
/// <param name="bounds">The area being drawn in.</param>
/// <param name="step">How many steps have been done.</param>
/// <param name="straightened">How far the map has eased into the grid, from 0 to 1.</param>
/// <param name="turned">How far the grid has turned onto the coordinates, from 0 to 1.</param>
static void DrawStatus(Graphics graphics, VisualisationData data, Rectangle bounds, double step, float straightened, float turned)
{
    var (network, grid, layout, placed) = (data.Network, data.Grid, data.Layout, data.Placed);
    var lines = network.Lines.Length;
    var (height, width) = (grid.GetLength(0), grid.GetLength(1));
    string heading, detail;
    if (step < lines)
    {
        var current = (int)Math.Floor(step);
        var links = network.Lines[current];
        var read = current + 1;
        heading = $"Line {read:N0} of {lines:N0}: {network.Ids[links[0].From]} is next to "
            + string.Join(", ", links.Select(link => network.Ids[link.To]));
        var idsShown = layout.AppearsAt.Count(appears => appears <= read);
        var linksShown = network.Lines.Take(read).Sum(line => line.Length);
        detail = $"{idsShown:N0} of {network.Ids.Length:N0} IDs, {linksShown:N0} of {network.LinkCount:N0} links, "
            + Quantity(layout.Pieces[read], "piece");
    }
    else if (straightened < 1)
    {
        heading = $"All {lines:N0} lines read: {network.Ids.Length:N0} IDs in one piece";
        detail = $"Easing the springs' map into the {width} × {height} grid";
    }
    else if (placed is null)
    {
        var (row, column) = Middle(grid);
        heading = $"The {width} × {height} grid: its middle is {network.Ids[grid[row, column]]}";
        detail = $"Row {row + 1}, column {column + 1}. None of the given coordinates fit it.";
    }
    else if (turned < 1)
    {
        var (angle, mirrored) = TurnOntoCoordinates(data);
        heading = $"Placing the grid on the puzzle's coordinates: {TurnDescription(angle, mirrored)}";
        detail = $"First coordinate down, second across, as {AnchorList(placed.Placement)}";
    }
    else
    {
        var middle = Middle(grid);
        var (middleFirst, middleSecond) = placed.Orientation.Apply(middle);
        heading = $"ID {placed.Placement.SoughtId} is at {placed.SoughtAt.First},{placed.SoughtAt.Second}; "
            + $"the middle, {network.Ids[grid[middle.Row, middle.Column]]}, is at {middleFirst},{middleSecond}";
        detail = $"Placed by {AnchorList(placed.Placement)}";
    }

    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString(heading, Theme.Heading, textBrush, bounds.Left + MapMargin, bounds.Top + 10);
    graphics.DrawString(detail, Theme.Body, mutedBrush, bounds.Left + MapMargin, bounds.Top + 32);

    // The legend, right-aligned on the detail's line: a sample of each colour, then its meaning.
    (Color Colour, string Meaning)[] legend =
    [
        (NewColour(), "just read"), (StrainColour(0), "at rest"), (StrainColour(1), "stretched"), (Theme.Part1, "middle"),
        .. placed is null ? [] : new[] { (Theme.Part2, $"ID {placed.Placement.SoughtId}, anchors") },
    ];
    float right = bounds.Right - MapMargin;
    foreach (var (colour, meaning) in Enumerable.Reverse(legend))
    {
        var textWidth = graphics.MeasureString(meaning, Theme.Small).Width;
        graphics.DrawString(meaning, Theme.Small, mutedBrush, right - textWidth, bounds.Top + 33);
        using var pen = new Pen(colour, 3) { StartCap = LineCap.Round, EndCap = LineCap.Round };
        graphics.DrawLine(pen, right - textWidth - 22, bounds.Top + 41, right - textWidth - 6, bounds.Top + 41);
        right -= textWidth + 36;
    }
}

/// <summary>The colour of new links and IDs.</summary>
/// <returns>Green.</returns>
static Color NewColour() => Color.FromArgb(0x16, 0xA3, 0x4A);

/// <summary>A link's colour: grey at rest, through to red when fully stretched.</summary>
/// <param name="strain">How stretched, from 0 (at rest) to 1 (fully).</param>
/// <returns>The colour.</returns>
static Color StrainColour(float strain) =>
    Blend(Color.FromArgb(0xA8, 0xAF, 0xBA), Color.FromArgb(0xDC, 0x26, 0x26), strain);

/// <summary>Mixes two colours.</summary>
/// <param name="from">The colour at 0.</param>
/// <param name="to">The colour at 1.</param>
/// <param name="amount">How far from one to the other, from 0 to 1.</param>
/// <returns>The mix.</returns>
static Color Blend(Color from, Color to, float amount) => Color.FromArgb(
    (int)Lerp(from.R, to.R, amount), (int)Lerp(from.G, to.G, amount), (int)Lerp(from.B, to.B, amount));

/// <summary>Moves part way from one value to another.</summary>
/// <param name="from">The value at 0.</param>
/// <param name="to">The value at 1.</param>
/// <param name="amount">How far, from 0 to 1.</param>
/// <returns>The value part way.</returns>
static float Lerp(float from, float to, float amount) => from + (to - from) * amount;

/// <summary>Moves part way from one rectangle to another, edge by edge.</summary>
/// <param name="from">The rectangle at 0.</param>
/// <param name="to">The rectangle at 1.</param>
/// <param name="amount">How far, from 0 to 1.</param>
/// <returns>The rectangle part way.</returns>
static RectangleF LerpRectangle(RectangleF from, RectangleF to, float amount) => RectangleF.FromLTRB(
    Lerp(from.Left, to.Left, amount), Lerp(from.Top, to.Top, amount),
    Lerp(from.Right, to.Right, amount), Lerp(from.Bottom, to.Bottom, amount));

/// <summary>Eases a movement in and out, so it starts and stops gently.</summary>
/// <param name="amount">How far through, from 0 to 1.</param>
/// <returns>How far to have moved, from 0 to 1.</returns>
static float Smooth(float amount) => amount * amount * (3 - 2 * amount);

/// <summary>A count with its noun, pluralised when needed.</summary>
/// <param name="count">How many.</param>
/// <param name="noun">What, singular.</param>
/// <returns>Such as "1 piece" or "12 pieces".</returns>
static string Quantity(long count, string noun) => count == 1 ? $"1 {noun}" : $"{count:N0} {noun}s";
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

/// <summary>A pair of IDs next to each other in the grid, by their indexes.</summary>
/// <param name="From">The ID that starts the line listing the pair.</param>
/// <param name="To">The ID listed after the dash.</param>
record struct Link(int From, int To);

/// <summary>The input: the IDs, and which are next to which.</summary>
/// <param name="Ids">Each ID's text, by index: numbered in the order they're first named.</param>
/// <param name="Neighbours">The IDs next to each ID, by index, from both sides of every link.</param>
/// <param name="Lines">Each line's links, in input order.</param>
record Network(string[] Ids, int[][] Neighbours, Link[][] Lines)
{
    /// <summary>How many links there are: each is listed once.</summary>
    public int LinkCount { get; } = Lines.Sum(links => links.Length);
}

/// <summary>A light the puzzle gives coordinates for.</summary>
/// <param name="Id">The light's ID.</param>
/// <param name="First">Its first coordinate: down the grid.</param>
/// <param name="Second">Its second coordinate: across the grid.</param>
record struct Anchor(string Id, int First, int Second);

/// <summary>The coordinates the puzzle gives some lights, and the light whose coordinates it asks for.</summary>
/// <param name="Anchors">The lights with coordinates: three, not in a line, fix the grid's orientation.</param>
/// <param name="SoughtId">The light whose coordinates are wanted.</param>
record Placement(Anchor[] Anchors, string SoughtId);

/// <summary>
/// One of the 8 ways to turn or mirror the rebuilt grid onto the puzzle's coordinates, with the
/// shift that places it: the first coordinate is ±(row, or column if swapped) + a shift, and the
/// second ±(the other) + a shift.
/// </summary>
/// <param name="Swapped">Whether rows become the second coordinate and columns the first.</param>
/// <param name="FirstSign">1 if the first coordinate counts the same way, −1 if backwards.</param>
/// <param name="SecondSign">The same for the second coordinate.</param>
/// <param name="FirstShift">Added to the first coordinate.</param>
/// <param name="SecondShift">Added to the second coordinate.</param>
record Orientation(bool Swapped, int FirstSign, int SecondSign, int FirstShift, int SecondShift)
{
    /// <summary>A square of the rebuilt grid's coordinates.</summary>
    /// <param name="square">The square's row and column in the rebuilt grid.</param>
    /// <returns>Its first and second coordinates.</returns>
    public (int First, int Second) Apply((int Row, int Column) square)
    {
        var (along, across) = Swapped ? (square.Column, square.Row) : (square.Row, square.Column);
        return (FirstSign * along + FirstShift, SecondSign * across + SecondShift);
    }

    /// <summary>How the rebuilt grid, shown with rows down, is turned to show the first coordinate down.</summary>
    public string Description => (Swapped, FirstSign, SecondSign) switch
    {
        (false, 1, 1) => "as rebuilt",
        (false, -1, -1) => "turned half round",
        (false, -1, 1) => "flipped upside down",
        (false, 1, -1) => "flipped left to right",
        (true, 1, -1) => "turned a quarter clockwise",
        (true, -1, 1) => "turned a quarter anticlockwise",
        (true, 1, 1) => "mirrored on its leading diagonal",
        _ => "mirrored on its other diagonal",
    };
}

/// <summary>The grid placed on the puzzle's coordinates.</summary>
/// <param name="Placement">The coordinates that fitted, and the light sought.</param>
/// <param name="Orientation">How the rebuilt grid was turned or mirrored, and shifted.</param>
/// <param name="Squares">The grid as placed: the index of the ID in each square, rows by first coordinate and columns by second.</param>
/// <param name="Origin">The coordinates of the top-left square.</param>
/// <param name="Sought">The sought light's index.</param>
/// <param name="SoughtAt">The sought light's coordinates.</param>
record PlacedGrid(
    Placement Placement, Orientation Orientation, int[,] Squares, (int First, int Second) Origin, int Sought,
    (int First, int Second) SoughtAt);

/// <summary>The data the day's visualisation shows.</summary>
/// <param name="Network">The IDs and their links, line by line.</param>
/// <param name="Grid">The grid rebuilt from the links: the index of the ID in each square.</param>
/// <param name="Placed">The grid placed on the puzzle's coordinates, if any fit.</param>
record VisualisationData(Network Network, int[,] Grid, PlacedGrid? Placed)
{
#if WINDOWS
    /// <summary>The window's map of the IDs after each line, simulated the first time it's needed.</summary>
    public SpringLayout Layout => field ??= new SpringLayout(Network, Grid);
#endif
}

#if WINDOWS
/// <summary>
/// The window's map: where each ID is drawn after each line of the input is read. The links
/// read so far are springs pulling their IDs one grid square apart, every ID pushes the others
/// away, and a weak pull towards the centre keeps separate pieces together. After each line, the
/// simulation runs a few rounds from where the last line left it, so the map rearranges as pieces
/// join. Then the exact grid is turned and scaled to sit as close as it can to the last map, for
/// the window to ease into.
/// </summary>
sealed class SpringLayout
{
    /// <summary>The length a link pulls to, in map units.</summary>
    const float RestLength = 1;
    /// <summary>How hard a link pulls, per unit it's stretched.</summary>
    const float SpringStrength = 0.4f;
    /// <summary>How hard two IDs push apart: the push is this × (1 / distance² − 1 / reach²).</summary>
    const float Repulsion = 0.15f;
    /// <summary>Landmark IDs: every ID is pulled to sit as many units from each as it is steps along the links.</summary>
    const int Landmarks = 32;
    /// <summary>How hard an ID is pulled towards its distance from the landmarks, per unit wrong per step.</summary>
    const float StressStrength = 3f;
    /// <summary>How hard every ID is pulled towards the centre, per unit away.</summary>
    const float CentrePull = 0.004f;
    /// <summary>Rounds of the simulation after each line.</summary>
    const int RoundsPerLine = 6;
    /// <summary>The furthest an ID moves in one round, in map units, to keep the simulation steady.</summary>
    const float MaxMove = 0.25f;
    /// <summary>How far an ID's push on others reaches, in map units.</summary>
    const float PushReach = 2.5f;
    /// <summary>The most buckets across or down, should an ID stray far.</summary>
    const int MaxBucketsAcross = 256;
    /// <summary>The closest two IDs count as, so the push between them stays finite.</summary>
    const float MinDistance = 0.1f;
    /// <summary>A new ID with no neighbour on the map is put within this × √(IDs shown) of the centre.</summary>
    const float SpawnSpread = 0.8f;
    /// <summary>Lines ahead the view looks, so it widens before IDs arrive rather than after.</summary>
    const int ViewLookAhead = 12;
    /// <summary>How quickly the view follows the map: the share of the gap it closes each line.</summary>
    const float ViewSmoothing = 0.08f;
    /// <summary>The smallest view, in map units, so the first few IDs aren't zoomed in on.</summary>
    const float MinViewSize = 3;
    /// <summary>Links sampled to find a frame's typical link length.</summary>
    const int SpacingSamples = 255;
    const int Seed = 2026;

    /// <summary>Each ID's position after each line: frame k holds x then y, by ID, after k lines.</summary>
    public float[][] Frames { get; }
    /// <summary>The frame each ID first appears in: the line that first names it, counted from 1.</summary>
    public int[] AppearsAt { get; }
    /// <summary>How many separate pieces the map is in, at each frame.</summary>
    public int[] Pieces { get; }
    /// <summary>The typical link's length at each frame, in map units.</summary>
    public float[] Spacings { get; }
    /// <summary>The area to show at each frame: the map's extent, eased from frame to frame.</summary>
    public RectangleF[] Views { get; }
    /// <summary>The exact grid's positions, as a frame: turned and scaled to match the last frame.</summary>
    public float[] Target { get; }
    /// <summary>A grid square's size in <see cref="Target"/>.</summary>
    public float TargetSpacing { get; }
    /// <summary>The area to show for <see cref="Target"/>.</summary>
    public RectangleF TargetView { get; }

    readonly float[] _x;
    readonly float[] _y;
    readonly float[] _moveX;
    readonly float[] _moveY;
    /// <summary>The IDs on the map, in the order they appeared.</summary>
    readonly int[] _shown;
    int _shownCount;
    readonly List<Link> _springs = [];
    /// <summary>The IDs linked to each so far.</summary>
    readonly List<int>[] _linked;
    readonly int[] _landmarks;
    /// <summary>The steps from each landmark to each ID, along the links so far: -1 if it can't be reached.</summary>
    readonly int[][] _landmarkSteps;

    // The buckets the IDs are sorted into each round, for the push: their extent, the IDs
    // grouped by bucket (with where each bucket starts), and each ID's bucket.
    float _bucketsLeft;
    float _bucketsTop;
    int _bucketColumns;
    int _bucketRows;
    readonly int[] _bucketStart = new int[MaxBucketsAcross * MaxBucketsAcross + 1];
    readonly int[] _bucketFill = new int[MaxBucketsAcross * MaxBucketsAcross];
    readonly int[] _bucketIds;
    readonly int[] _bucketOf;

    /// <summary>Runs the simulation over every line of the input.</summary>
    /// <param name="network">The IDs and their links, line by line.</param>
    /// <param name="grid">The exact grid, to finish on.</param>
    public SpringLayout(Network network, int[,] grid)
    {
        var count = network.Ids.Length;
        var lines = network.Lines;
        _x = new float[count];
        _y = new float[count];
        _moveX = new float[count];
        _moveY = new float[count];
        _shown = new int[count];
        _linked = [.. Enumerable.Range(0, count).Select(_ => new List<int>())];
        var random = new Random(Seed);
        _landmarks = [.. Enumerable.Range(0, count).OrderBy(_ => random.Next()).Take(Math.Min(Landmarks, count))];
        _landmarkSteps = [.. _landmarks.Select(_ => new int[count])];
        _bucketIds = new int[count];
        _bucketOf = new int[count];

        AppearsAt = new int[count];
        Frames = new float[lines.Length + 1][];
        Frames[0] = new float[2 * count];
        Pieces = new int[lines.Length + 1];
        // Union–find, to count the pieces: each ID's parent, up to its piece's root.
        var parent = Enumerable.Range(0, count).ToArray();
        int Root(int id)
        {
            while (parent[id] != id)
            {
                parent[id] = parent[parent[id]];
                id = parent[id];
            }
            return id;
        }
        var pieces = 0;

        for (var line = 0; line < lines.Length; line++)
        {
            foreach (var link in lines[line])
            {
                pieces += Show(link.From, link.To, line + 1, random) + Show(link.To, link.From, line + 1, random);
                var (rootFrom, rootTo) = (Root(link.From), Root(link.To));
                if (rootFrom != rootTo)
                {
                    parent[rootFrom] = rootTo;
                    pieces--;
                }
                _springs.Add(link);
                _linked[link.From].Add(link.To);
                _linked[link.To].Add(link.From);
            }
            CountLandmarkSteps();
            for (var round = 0; round < RoundsPerLine; round++)
            {
                Relax();
            }
            Frames[line + 1] = Snapshot();
            Pieces[line + 1] = pieces;
        }

        var links = network.Lines.SelectMany(line => line).ToArray();
        var linksBefore = new int[Frames.Length];
        for (var line = 0; line < lines.Length; line++)
        {
            linksBefore[line + 1] = linksBefore[line] + lines[line].Length;
        }
        Spacings = [.. Enumerable.Range(0, Frames.Length).Select(frame => TypicalLinkLength(Frames[frame], links.AsSpan(0, linksBefore[frame])))];
        TargetSpacing = Spacings[^1];
        Target = FitGrid(grid, TargetSpacing);
        Views = SmoothedViews();
        TargetView = Expanded(Extent(Target, Frames.Length), TargetSpacing / 2);
    }

    /// <summary>Puts an ID on the map, if it isn't already: next to its partner if that's on the map, else somewhere near the centre.</summary>
    /// <param name="id">The ID.</param>
    /// <param name="partner">The ID it's linked to.</param>
    /// <param name="frame">The frame it appears in.</param>
    /// <param name="random">Chooses where.</param>
    /// <returns>1 if the ID is new, as it's a new piece of its own; else 0.</returns>
    int Show(int id, int partner, int frame, Random random)
    {
        if (AppearsAt[id] > 0)
        {
            return 0;
        }
        AppearsAt[id] = frame;
        var angle = random.NextDouble() * 2 * Math.PI;
        var (distance, centreX, centreY) = AppearsAt[partner] > 0
            ? (RestLength, _x[partner], _y[partner])
            : (SpawnSpread * MathF.Sqrt(_shownCount + 1) * MathF.Sqrt((float)random.NextDouble()), 0f, 0f);
        _x[id] = centreX + distance * (float)Math.Cos(angle);
        _y[id] = centreY + distance * (float)Math.Sin(angle);
        _shown[_shownCount++] = id;
        return 1;
    }

    /// <summary>
    /// One round of the simulation: every ID moves a little with the forces on it. This and
    /// the other methods run every round are compiled fully optimised from the start: left to
    /// .NET's tiered compilation, they spend a while unoptimised, which adds a third to the time.
    /// </summary>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void Relax()
    {
        SortIntoBuckets();
        // In a few large chunks, one per processor: a round is too little work to split finer.
        var chunks = Math.Clamp(_shownCount / 64, 1, Environment.ProcessorCount);
        Parallel.For(0, chunks, chunk =>
            AddForces(chunk * _shownCount / chunks, (chunk + 1) * _shownCount / chunks));
        foreach (var (from, to) in _springs)
        {
            var (dx, dy) = (_x[to] - _x[from], _y[to] - _y[from]);
            var length = MathF.Max(MathF.Sqrt(dx * dx + dy * dy), MinDistance);
            var pull = SpringStrength * (length - RestLength) / length;
            _moveX[from] += dx * pull;
            _moveY[from] += dy * pull;
            _moveX[to] -= dx * pull;
            _moveY[to] -= dy * pull;
        }
        for (var index = 0; index < _shownCount; index++)
        {
            var id = _shown[index];
            var move = MathF.Sqrt(_moveX[id] * _moveX[id] + _moveY[id] * _moveY[id]);
            var share = move > MaxMove ? MaxMove / move : 1;
            _x[id] += _moveX[id] * share;
            _y[id] += _moveY[id] * share;
        }
    }

    /// <summary>Counts the steps from each landmark on the map to every ID, along the links so far (breadth-first searches).</summary>
    void CountLandmarkSteps()
    {
        Parallel.For(0, _landmarks.Length, CountStepsFrom);
    }

    /// <summary>Counts the steps from one landmark to every ID, if the landmark is on the map.</summary>
    /// <param name="index">The landmark's index.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void CountStepsFrom(int index)
    {
        var (landmark, steps) = (_landmarks[index], _landmarkSteps[index]);
        Array.Fill(steps, -1);
        if (AppearsAt[landmark] == 0)
        {
            return;
        }
        var queue = new int[_shownCount];
        var (head, tail) = (0, 0);
        queue[tail++] = landmark;
        steps[landmark] = 0;
        while (head < tail)
        {
            var id = queue[head++];
            foreach (var neighbour in _linked[id])
            {
                if (steps[neighbour] < 0)
                {
                    steps[neighbour] = steps[id] + 1;
                    queue[tail++] = neighbour;
                }
            }
        }
    }

    /// <summary>
    /// The pull on an ID towards sitting as many units from each landmark it can reach as it
    /// is steps from it, weighted by 1 / steps so near landmarks count most. These long-range
    /// distances are what unfold a piece that has folded over itself, which springs alone can't.
    /// </summary>
    /// <param name="id">The ID pulled.</param>
    /// <returns>The pull, as a move in map units.</returns>
[MethodImpl(MethodImplOptions.AggressiveOptimization)]
    (float X, float Y) Stress(int id)
    {
        var (x, y) = (_x[id], _y[id]);
        var (pullX, pullY, landmarks) = (0f, 0f, 0);
        for (var index = 0; index < _landmarks.Length; index++)
        {
            var steps = _landmarkSteps[index][id];
            if (steps <= 0)
            {
                continue;
            }
            var landmark = _landmarks[index];
            var (dx, dy) = (x - _x[landmark], y - _y[landmark]);
            var distance = MathF.Max(MathF.Sqrt(dx * dx + dy * dy), MinDistance);
            var pull = (steps * RestLength - distance) / (distance * steps);
            pullX += dx * pull;
            pullY += dy * pull;
            landmarks++;
        }
        return landmarks == 0 ? (0, 0) : (StressStrength * pullX / landmarks, StressStrength * pullY / landmarks);
    }

    /// <summary>Works out the push, the landmarks' pull and the pull to the centre on some of the IDs on the map.</summary>
    /// <param name="first">The first, by order of appearance.</param>
    /// <param name="end">Where to stop, by order of appearance.</param>
    [MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void AddForces(int first, int end)
    {
        for (var index = first; index < end; index++)
        {
            var id = _shown[index];
            var (pushX, pushY) = Push(id);
            var (pullX, pullY) = Stress(id);
            _moveX[id] = pushX + pullX - CentrePull * _x[id];
            _moveY[id] = pushY + pullY - CentrePull * _y[id];
        }
    }

    /// <summary>
    /// Sorts the IDs on the map into square buckets as wide as the push reaches, so each ID
    /// need only check its own bucket and the 8 around it for others close enough to push.
    /// </summary>
[MethodImpl(MethodImplOptions.AggressiveOptimization)]
    void SortIntoBuckets()
    {
        var (left, top, right, bottom) = (float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        for (var index = 0; index < _shownCount; index++)
        {
            var id = _shown[index];
            (left, right) = (MathF.Min(left, _x[id]), MathF.Max(right, _x[id]));
            (top, bottom) = (MathF.Min(top, _y[id]), MathF.Max(bottom, _y[id]));
        }
        (_bucketsLeft, _bucketsTop) = (left, top);
        _bucketColumns = Math.Min((int)((right - left) / PushReach) + 1, MaxBucketsAcross);
        _bucketRows = Math.Min((int)((bottom - top) / PushReach) + 1, MaxBucketsAcross);

        // A counting sort: count each bucket's IDs, turn the counts into where each bucket
        // starts, then put the IDs in place.
        var buckets = _bucketColumns * _bucketRows;
        Array.Clear(_bucketStart, 0, buckets + 1);
        for (var index = 0; index < _shownCount; index++)
        {
            var id = _shown[index];
            _bucketOf[id] = BucketRow(_y[id]) * _bucketColumns + BucketColumn(_x[id]);
            _bucketStart[_bucketOf[id] + 1]++;
        }
        for (var bucket = 0; bucket < buckets; bucket++)
        {
            _bucketStart[bucket + 1] += _bucketStart[bucket];
        }
        _bucketStart.AsSpan(0, buckets).CopyTo(_bucketFill);
        for (var index = 0; index < _shownCount; index++)
        {
            var id = _shown[index];
            _bucketIds[_bucketFill[_bucketOf[id]]++] = id;
        }
    }

    int BucketColumn(float x) => Math.Clamp((int)((x - _bucketsLeft) / PushReach), 0, _bucketColumns - 1);

    int BucketRow(float y) => Math.Clamp((int)((y - _bucketsTop) / PushReach), 0, _bucketRows - 1);

    /// <summary>
    /// The push on an ID from the others within reach: away from each, weakening with distance
    /// and fading to nothing at the reach, so IDs don't crowd and pieces don't overlap.
    /// </summary>
    /// <param name="id">The ID pushed.</param>
    /// <returns>The push, as a move in map units.</returns>
[MethodImpl(MethodImplOptions.AggressiveOptimization)]
    (float X, float Y) Push(int id)
    {
        var (x, y) = (_x[id], _y[id]);
        var (pushX, pushY) = (0f, 0f);
        var (column, row) = (BucketColumn(x), BucketRow(y));
        for (var nearRow = Math.Max(row - 1, 0); nearRow <= Math.Min(row + 1, _bucketRows - 1); nearRow++)
        {
            for (var nearColumn = Math.Max(column - 1, 0); nearColumn <= Math.Min(column + 1, _bucketColumns - 1); nearColumn++)
            {
                var bucket = nearRow * _bucketColumns + nearColumn;
                for (var index = _bucketStart[bucket]; index < _bucketStart[bucket + 1]; index++)
                {
                    var other = _bucketIds[index];
                    var (dx, dy) = (x - _x[other], y - _y[other]);
                    var distanceSquared = dx * dx + dy * dy;
                    if (other == id || distanceSquared >= PushReach * PushReach)
                    {
                        continue;
                    }
                    distanceSquared = MathF.Max(distanceSquared, MinDistance * MinDistance);
                    var strength = Repulsion * (1 / distanceSquared - 1 / (PushReach * PushReach)) / MathF.Sqrt(distanceSquared);
                    pushX += dx * strength;
                    pushY += dy * strength;
                }
            }
        }
        return (pushX, pushY);
    }

    /// <summary>The positions of the IDs on the map now, as a frame.</summary>
    /// <returns>x then y, by ID.</returns>
    float[] Snapshot()
    {
        var frame = new float[2 * _x.Length];
        for (var index = 0; index < _shownCount; index++)
        {
            var id = _shown[index];
            frame[2 * id] = _x[id];
            frame[2 * id + 1] = _y[id];
        }
        return frame;
    }

    /// <summary>
    /// Fits the exact grid to the last frame: the grid or its mirror image, turned and moved to
    /// sit as close as it can to where the frame has each ID (a Procrustes fit, in
    /// complex numbers: the best z for frame ≈ z × grid is Σ frame × conj(grid) / Σ |grid|²).
    /// Then every frame is turned the other way, so the map ends square to the window.
    /// </summary>
    /// <param name="grid">The exact grid.</param>
    /// <param name="spacing">The grid square's size: the last frame's typical link, so the map keeps its scale.</param>
    /// <returns>The grid's positions, as a frame.</returns>
    float[] FitGrid(int[,] grid, float spacing)
    {
        var (height, width) = (grid.GetLength(0), grid.GetLength(1));
        var last = Frames[^1];
        var count = _x.Length;
        var (centreX, centreY) = (0.0, 0.0);
        for (var id = 0; id < count; id++)
        {
            centreX += last[2 * id] / count;
            centreY += last[2 * id + 1] / count;
        }

        // The grid's positions about its centre, mirrored or not.
        (double X, double Y) GridPosition(int row, int column, bool mirrored) =>
            ((mirrored ? -1 : 1) * (column - (width - 1) / 2.0), row - (height - 1) / 2.0);

        var (bestFit, bestAngle, bestMirrored) = (double.MinValue, 0.0, false);
        foreach (var mirrored in new[] { false, true })
        {
            var (real, imaginary, gridSquares) = (0.0, 0.0, 0.0);
            for (var row = 0; row < height; row++)
            {
                for (var column = 0; column < width; column++)
                {
                    var id = grid[row, column];
                    var (gx, gy) = GridPosition(row, column, mirrored);
                    var (fx, fy) = (last[2 * id] - centreX, last[2 * id + 1] - centreY);
                    real += fx * gx + fy * gy;
                    imaginary += fy * gx - fx * gy;
                    gridSquares += gx * gx + gy * gy;
                }
            }
            // The fit's leftover error is Σ |frame|² less this, so the larger the better.
            var fit = (real * real + imaginary * imaginary) / gridSquares;
            if (fit > bestFit)
            {
                (bestFit, bestAngle, bestMirrored) = (fit, Math.Atan2(imaginary, real), mirrored);
            }
        }

        var (cos, sin) = ((float)Math.Cos(-bestAngle), (float)Math.Sin(-bestAngle));
        foreach (var frame in Frames)
        {
            for (var id = 0; id < count; id++)
            {
                var (x, y) = (frame[2 * id] - (float)centreX, frame[2 * id + 1] - (float)centreY);
                (frame[2 * id], frame[2 * id + 1]) = (x * cos - y * sin, x * sin + y * cos);
            }
        }

        var target = new float[2 * count];
        for (var row = 0; row < height; row++)
        {
            for (var column = 0; column < width; column++)
            {
                var id = grid[row, column];
                var (gx, gy) = GridPosition(row, column, bestMirrored);
                (target[2 * id], target[2 * id + 1]) = ((float)(spacing * gx), (float)(spacing * gy));
            }
        }
        return target;
    }

    /// <summary>The typical link's length in a frame: the median of a sample of the links read by then.</summary>
    /// <param name="frame">The frame.</param>
    /// <param name="links">The links read by then.</param>
    /// <returns>The length in map units; the rest length if there are no links yet.</returns>
    static float TypicalLinkLength(float[] frame, ReadOnlySpan<Link> links)
    {
        if (links.IsEmpty)
        {
            return RestLength;
        }
        var every = Math.Max(1, links.Length / SpacingSamples);
        var lengths = new float[(links.Length + every - 1) / every];
        for (var sample = 0; sample < lengths.Length; sample++)
        {
            var (from, to) = links[sample * every];
            var (dx, dy) = (frame[2 * to] - frame[2 * from], frame[2 * to + 1] - frame[2 * from + 1]);
            lengths[sample] = MathF.Sqrt(dx * dx + dy * dy);
        }
        Array.Sort(lengths);
        return lengths[lengths.Length / 2];
    }

    /// <summary>
    /// The area to show at each frame: the IDs' extent over the next few frames, so the view
    /// widens before IDs arrive, then eased forwards and backwards so it glides.
    /// </summary>
    /// <returns>The area for each frame.</returns>
    RectangleF[] SmoothedViews()
    {
        var count = _x.Length;
        var extents = new RectangleF[Frames.Length];
        for (var frame = 1; frame < Frames.Length; frame++)
        {
            extents[frame] = Extent(Frames[frame], frame);
        }
        extents[0] = extents[Math.Min(1, Frames.Length - 1)];

        var views = new RectangleF[Frames.Length];
        for (var frame = 0; frame < Frames.Length; frame++)
        {
            var view = extents[frame];
            for (var ahead = 1; ahead <= ViewLookAhead && frame + ahead < Frames.Length; ahead++)
            {
                view = RectangleF.Union(view, extents[frame + ahead]);
            }
            views[frame] = view;
        }
        for (var frame = 1; frame < views.Length; frame++)
        {
            views[frame] = Ease(views[frame - 1], views[frame]);
        }
        for (var frame = views.Length - 2; frame >= 0; frame--)
        {
            views[frame] = Ease(views[frame + 1], views[frame]);
        }
        return [.. views.Select(view => Expanded(view, 0))];
    }

    /// <summary>Moves a view part of the way to where it should be.</summary>
    static RectangleF Ease(RectangleF from, RectangleF to) => RectangleF.FromLTRB(
        from.Left + (to.Left - from.Left) * ViewSmoothing, from.Top + (to.Top - from.Top) * ViewSmoothing,
        from.Right + (to.Right - from.Right) * ViewSmoothing, from.Bottom + (to.Bottom - from.Bottom) * ViewSmoothing);

    /// <summary>The smallest rectangle round the IDs on the map by a frame.</summary>
    /// <param name="frame">Positions, as a frame.</param>
    /// <param name="shownBy">The frame whose IDs to include: those that have appeared by then.</param>
    /// <returns>The rectangle.</returns>
    RectangleF Extent(float[] frame, int shownBy)
    {
        var (left, top, right, bottom) = (float.MaxValue, float.MaxValue, float.MinValue, float.MinValue);
        for (var id = 0; id < AppearsAt.Length; id++)
        {
            if (AppearsAt[id] > shownBy)
            {
                continue;
            }
            (left, right) = (MathF.Min(left, frame[2 * id]), MathF.Max(right, frame[2 * id]));
            (top, bottom) = (MathF.Min(top, frame[2 * id + 1]), MathF.Max(bottom, frame[2 * id + 1]));
        }
        return left > right ? new RectangleF(0, 0, 0, 0) : RectangleF.FromLTRB(left, top, right, bottom);
    }

    /// <summary>A rectangle grown by a margin on every side, and to at least the smallest view's size.</summary>
    static RectangleF Expanded(RectangleF area, float margin)
    {
        var (width, height) = (Math.Max(area.Width + 2 * margin, MinViewSize), Math.Max(area.Height + 2 * margin, MinViewSize));
        var (centreX, centreY) = (area.X + area.Width / 2, area.Y + area.Height / 2);
        return new RectangleF(centreX - width / 2, centreY - height / 2, width, height);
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
