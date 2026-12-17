#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 12
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug] [--verify]` prints the
//   visualisation as text, then the answers. `--verify` also checks the answer against a
//   cell-by-cell search of the actual map, for every level small enough to build.
// - Window (Windows): `./winbuild.sh 12` from the repository root builds day12/publish/day12.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.
//
// The map is a room expanded again and again: every room is a grid of rooms, and in the end
// each becomes its walls and floor. It's far too big to search (6 × 10¹² cells across), but
// every block, at every level, is crossed door to door through the middles of its sides, so
// a 4×4 table of door-to-door steps per room per level is all it takes: each level's table is
// found from the level below's.

#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 12";
/// <summary>The room the map starts from.</summary>
const char StartRoom = 'T';
/// <summary>How many times every room is replaced by its grid of rooms, before they're deployed.</summary>
const int Expansions = 8;

var debug = args.Contains("--debug");
var filename = args.FirstOrDefault(arg => !arg.StartsWith("--")) ?? "input";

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
if (args.Contains("--verify"))
{
    VerifyBySearchingCells(result.Visualisation);
}
Console.WriteLine(FormatAnswer(1, result.Part1, debug));
Console.WriteLine(FormatAnswer(2, result.Part2, debug));
#endif

/// <summary>Solves both parts for one input file.</summary>
/// <param name="filename">Path to the input file.</param>
/// <param name="debug">Whether to print diagnostics (console only; the window has no console).</param>
/// <returns>Both answers, and the data to visualise.</returns>
static Result Solve(string filename, bool debug)
{
    var building = ParseInput(filename);
    if (debug)
    {
        Console.WriteLine($"Loaded {building.Rooms.Length} rooms, each {building.Size}×{building.Size}");
    }
    const int topLevel = Expansions + 1;
    var tables = BuildDoorTables(building, topLevel);
    var steps = tables[topLevel][StartRoom][Door.West, Door.East];
    if (steps >= Doors.Unreachable)
    {
        throw new InvalidOperationException("There's no way across the map");
    }
    var chain = FollowHalfway(building, tables, topLevel);
    var side = BlockSide(building.Size, topLevel);
    return new Result(
        new Answer(steps.ToString(), $"across a {side:N0}-cell map"),
        new Answer("—", "there's no part 2"),
        new VisualisationData(building, tables, chain));
}

/// <summary>Reads the rooms: a heading <c>Room "X":</c>, then the recursive and mundane diagrams.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The rooms, checked to be square grids of one odd size, with doors only in the middles.</returns>
static Building ParseInput(string filename)
{
    var lines = File.ReadAllLines(filename);
    var rooms = new List<Room>();
    var index = 0;
    while (index < lines.Length)
    {
        var heading = lines[index++].Trim();
        if (heading.Length == 0)
        {
            continue;
        }
        if (heading.Length != 9 || !heading.StartsWith("Room \"") || !heading.EndsWith("\":"))
        {
            throw new FormatException($"Expected a heading such as Room \"T\":, found \"{heading}\"");
        }
        var name = heading[6];
        var diagrams = new List<string[]>();
        while (diagrams.Count < 2)
        {
            while (index < lines.Length && lines[index].Trim().Length == 0)
            {
                index++;
            }
            var diagram = new List<string>();
            while (index < lines.Length && lines[index].Trim().Length > 0)
            {
                diagram.Add(lines[index++].Trim());
            }
            if (diagram.Count == 0)
            {
                throw new FormatException($"Room {name} needs a recursive diagram and a mundane one");
            }
            diagrams.Add([.. diagram]);
        }
        if (rooms.Any(room => room.Name == name))
        {
            throw new FormatException($"Room {name} is defined twice");
        }
        rooms.Add(new Room(name, rooms.Count, diagrams[0], diagrams[1]));
    }

    if (rooms.Count == 0 || rooms.All(room => room.Name != StartRoom))
    {
        throw new FormatException($"There's no room {StartRoom} to start from");
    }
    var size = rooms[0].Recursive.Length;
    if (size < 3 || size % 2 == 0)
    {
        throw new FormatException($"Rooms must be an odd size, so each side has a middle: {size} isn't");
    }
    var names = rooms.Select(room => room.Name).ToHashSet();
    foreach (var room in rooms)
    {
        if (room.Recursive.Length != size || room.Mundane.Length != size
            || room.Recursive.Concat(room.Mundane).Any(row => row.Length != size))
        {
            throw new FormatException($"Room {room.Name}'s diagrams aren't both {size}×{size}");
        }
        if (room.Recursive.SelectMany(row => row).FirstOrDefault(cell => !names.Contains(cell)) is var unknown and not '\0')
        {
            throw new FormatException($"Room {room.Name} contains room {unknown}, which isn't defined");
        }
        if (room.Mundane.SelectMany(row => row).Any(cell => cell is not ('#' or '.')))
        {
            throw new FormatException($"Room {room.Name}'s mundane diagram must be only # and .");
        }
        for (var i = 0; i < size; i++)
        {
            if (i != size / 2 && (room.Mundane[0][i] == '.' || room.Mundane[size - 1][i] == '.'
                || room.Mundane[i][0] == '.' || room.Mundane[i][size - 1] == '.'))
            {
                throw new FormatException($"Room {room.Name} has an opening that isn't in the middle of a wall");
            }
        }
    }
    return new Building(size, [.. rooms]);
}

/// <summary>
/// The door-to-door steps through every room, at every level: level 0 is the room as its walls
/// and floor, and a level-L block is its grid of level L − 1 blocks.
/// </summary>
/// <param name="building">The rooms.</param>
/// <param name="topLevel">The highest level to work out.</param>
/// <returns>For each level, each room's door table.</returns>
static Dictionary<char, DoorTable>[] BuildDoorTables(Building building, int topLevel)
{
    var tables = new Dictionary<char, DoorTable>[topLevel + 1];
    tables[0] = building.Rooms.ToDictionary(room => room.Name, room => MundaneTable(room));
    for (var level = 1; level <= topLevel; level++)
    {
        var inner = tables[level - 1];
        tables[level] = building.Rooms.ToDictionary(room => room.Name, room =>
        {
            var steps = new long[16];
            foreach (var from in Doors.All)
            {
                var reached = StepsInside(building, room, inner, from, null);
                foreach (var to in Doors.All)
                {
                    var (row, column) = Doors.Position(to, building.Size);
                    steps[(int)from * 4 + (int)to] = reached[Node(row, column, to, building.Size)];
                }
            }
            return new DoorTable(steps);
        });
    }
    return tables;
}

/// <summary>The door-to-door steps through a room's floor (a breadth-first search from each door).</summary>
/// <param name="room">The room.</param>
/// <returns>Its level-0 door table.</returns>
static DoorTable MundaneTable(Room room)
{
    var size = room.Mundane.Length;
    var steps = new long[16];
    foreach (var from in Doors.All)
    {
        var (row, column) = Doors.Position(from, size);
        var distance = CellDistances(room.Mundane, row, column);
        foreach (var to in Doors.All)
        {
            var (toRow, toColumn) = Doors.Position(to, size);
            var cells = distance[toRow, toColumn];
            steps[(int)from * 4 + (int)to] = cells < 0 ? Doors.Unreachable : cells;
        }
    }
    return new DoorTable(steps);
}

/// <summary>Steps from one cell of a room's floor to every other (breadth-first search).</summary>
/// <param name="plan">The room's mundane diagram.</param>
/// <param name="startRow">The cell to start from: its row.</param>
/// <param name="startColumn">Its column.</param>
/// <returns>Each cell's steps from the start; -1 for walls and floor that can't be reached.</returns>
static int[,] CellDistances(string[] plan, int startRow, int startColumn)
{
    var size = plan.Length;
    var distance = new int[size, size];
    for (var row = 0; row < size; row++)
    {
        for (var column = 0; column < size; column++)
        {
            distance[row, column] = -1;
        }
    }
    if (plan[startRow][startColumn] != '.')
    {
        return distance;
    }
    distance[startRow, startColumn] = 0;
    var queue = new Queue<(int Row, int Column)>([(startRow, startColumn)]);
    while (queue.TryDequeue(out var cell))
    {
        foreach (var door in Doors.All)
        {
            var (rowStep, columnStep) = Doors.Step(door);
            var (row, column) = (cell.Row + rowStep, cell.Column + columnStep);
            if (row >= 0 && row < size && column >= 0 && column < size
                && plan[row][column] == '.' && distance[row, column] < 0)
            {
                distance[row, column] = distance[cell.Row, cell.Column] + 1;
                queue.Enqueue((row, column));
            }
        }
    }
    return distance;
}

/// <summary>A shortest walk across a room's floor from one door to another.</summary>
/// <param name="plan">The room's mundane diagram.</param>
/// <param name="from">The door to start at.</param>
/// <param name="to">The door to end at.</param>
/// <returns>The cells walked, both doors included (one step apart each).</returns>
static Cell[] CellPath(string[] plan, Door from, Door to)
{
    var size = plan.Length;
    var (endRow, endColumn) = Doors.Position(to, size);
    var distance = CellDistances(plan, endRow, endColumn);
    var (row, column) = Doors.Position(from, size);
    if (distance[row, column] < 0)
    {
        throw new InvalidOperationException("There's no way between those doors");
    }
    // Walk downhill to the end: each step to a neighbour one step closer.
    var path = new List<Cell> { new(row, column) };
    while (distance[row, column] > 0)
    {
        foreach (var door in Doors.All)
        {
            var (rowStep, columnStep) = Doors.Step(door);
            var (nextRow, nextColumn) = (row + rowStep, column + columnStep);
            if (nextRow >= 0 && nextRow < size && nextColumn >= 0 && nextColumn < size
                && distance[nextRow, nextColumn] == distance[row, column] - 1)
            {
                (row, column) = (nextRow, nextColumn);
                break;
            }
        }
        path.Add(new(row, column));
    }
    return [.. path];
}

/// <summary>Numbers a door of a block inside a room's grid, for the searches across it.</summary>
/// <param name="row">The block's row in the grid.</param>
/// <param name="column">Its column.</param>
/// <param name="door">The door.</param>
/// <param name="size">The grid's size.</param>
/// <returns>A number from 0 to 4 × size² − 1.</returns>
static int Node(int row, int column, Door door, int size) => (row * size + column) * 4 + (int)door;

/// <summary>
/// Fewest steps from one of a room's doors to every door of every block in its grid
/// (Dijkstra). A block is crossed between two of its doors in its table's steps; a door to
/// the facing door of the next block is one step.
/// </summary>
/// <param name="building">The rooms.</param>
/// <param name="room">The room whose grid is crossed.</param>
/// <param name="inner">The door tables of the level below, for the blocks in the grid.</param>
/// <param name="from">The room's door to start at: the outer door of the block in the middle of that side.</param>
/// <param name="previous">If given, filled with the door each is reached from (-1 for none).</param>
/// <returns>The steps to each door (see <c>Node</c>), <c>Doors.Unreachable</c> where there's no way.</returns>
static long[] StepsInside(Building building, Room room, Dictionary<char, DoorTable> inner, Door from, int[]? previous)
{
    var size = building.Size;
    var steps = new long[size * size * 4];
    Array.Fill(steps, Doors.Unreachable);
    previous?.AsSpan().Fill(-1);
    var (startRow, startColumn) = Doors.Position(from, size);
    if (!inner[room.Recursive[startRow][startColumn]].IsOpen(from))
    {
        return steps;
    }

    var queue = new PriorityQueue<int, long>();
    void Reach(int node, long total, int fromNode)
    {
        if (total < steps[node])
        {
            steps[node] = total;
            previous?[node] = fromNode;
            queue.Enqueue(node, total);
        }
    }
    Reach(Node(startRow, startColumn, from, size), 0, -1);
    while (queue.TryDequeue(out var node, out var reached))
    {
        if (reached > steps[node])
        {
            continue;
        }
        var (row, column, door) = (node / 4 / size, node / 4 % size, (Door)(node % 4));
        var table = inner[room.Recursive[row][column]];
        foreach (var exit in Doors.All)
        {
            if (exit != door && table[door, exit] < Doors.Unreachable)
            {
                Reach(Node(row, column, exit, size), reached + table[door, exit], node);
            }
        }
        var (rowStep, columnStep) = Doors.Step(door);
        var (nextRow, nextColumn) = (row + rowStep, column + columnStep);
        var entry = Doors.Opposite(door);
        if (nextRow >= 0 && nextRow < size && nextColumn >= 0 && nextColumn < size
            && inner[room.Recursive[nextRow][nextColumn]].IsOpen(entry))
        {
            Reach(Node(nextRow, nextColumn, entry, size), reached + 1, node);
        }
    }
    return steps;
}

/// <summary>A shortest route across a room's grid, as the blocks it passes through.</summary>
/// <param name="building">The rooms.</param>
/// <param name="room">The room whose grid is crossed.</param>
/// <param name="inner">The door tables of the level below.</param>
/// <param name="from">The room's door to start at.</param>
/// <param name="to">The room's door to end at.</param>
/// <returns>Each block in turn, with the doors it's crossed between and when.</returns>
static List<Segment> RouteInside(Building building, Room room, Dictionary<char, DoorTable> inner, Door from, Door to)
{
    var size = building.Size;
    var previous = new int[size * size * 4];
    var steps = StepsInside(building, room, inner, from, previous);
    var (endRow, endColumn) = Doors.Position(to, size);
    var end = Node(endRow, endColumn, to, size);
    if (steps[end] >= Doors.Unreachable)
    {
        throw new InvalidOperationException($"There's no way across room {room.Name}");
    }
    var nodes = new List<int>();
    for (var node = end; node >= 0; node = previous[node])
    {
        nodes.Add(node);
    }
    nodes.Reverse();

    // Consecutive doors of one block are a crossing of it.
    var segments = new List<Segment>();
    for (var first = 0; first < nodes.Count;)
    {
        var last = first;
        while (last + 1 < nodes.Count && nodes[last + 1] / 4 == nodes[first] / 4)
        {
            last++;
        }
        var (row, column) = (nodes[first] / 4 / size, nodes[first] / 4 % size);
        segments.Add(new Segment(
            row, column, room.Recursive[row][column], (Door)(nodes[first] % 4), (Door)(nodes[last] % 4),
            steps[nodes[first]], steps[nodes[last]] - steps[nodes[first]], []));
        first = last + 1;
    }
    return segments;
}

/// <summary>
/// Follows the route across the map down the levels, always into the block holding its
/// halfway step, down to a single room: the chain the window zooms along.
/// </summary>
/// <param name="building">The rooms.</param>
/// <param name="tables">The door tables of every level.</param>
/// <param name="topLevel">The level of the whole map.</param>
/// <returns>The block followed at each level, from level 0 (a room) to the whole map.</returns>
static ChainLevel[] FollowHalfway(Building building, Dictionary<char, DoorTable>[] tables, int topLevel)
{
    var size = building.Size;
    var chain = new ChainLevel[topLevel + 1];
    var room = building[StartRoom];
    var (enter, exit) = (Door.West, Door.East);
    var halfway = tables[topLevel][StartRoom][enter, exit] / 2;
    var (row, column) = (-1, -1);
    for (var level = topLevel; level >= 1; level--)
    {
        var segments = RouteInside(building, room, tables[level - 1], enter, exit);
        if (level == 1)
        {
            segments = [.. segments.Select(segment =>
                segment with { Cells = CellPath(building[segment.Room].Mundane, segment.Enter, segment.Exit) })];
        }
        var seed = segments.FindIndex(segment => segment.Start <= halfway && halfway <= segment.Start + segment.Length);
        chain[level] = new ChainLevel(
            level, size, room.Name, enter, exit, tables[level][room.Name][enter, exit], row, column, segments, [], seed, halfway);
        var inside = segments[seed];
        (room, enter, exit, row, column) = (building[inside.Room], inside.Enter, inside.Exit, inside.Row, inside.Column);
        halfway -= inside.Start;
    }
    var cells = CellPath(room.Mundane, enter, exit);
    chain[0] = new ChainLevel(0, size, room.Name, enter, exit, cells.Length - 1, row, column, [], cells, -1, halfway);
    if (chain[0].Length != tables[0][room.Name][enter, exit])
    {
        throw new InvalidOperationException("The walk across the room doesn't match its door table");
    }
    return chain;
}

/// <summary>How many cells across a block of a level is.</summary>
/// <param name="size">The rooms' size.</param>
/// <param name="level">The level: 0 for a single room.</param>
/// <returns><c>size</c> to the power <c>level + 1</c>.</returns>
static long BlockSide(int size, int level)
{
    var side = 1L;
    for (var i = 0; i <= level; i++)
    {
        side = checked(side * size);
    }
    return side;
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
/// Prints the steps across the map at each level, the route across the whole map, the chain of
/// blocks holding its halfway step, and the room at the bottom of it with its walk.
/// </summary>
/// <param name="data">What to visualise.</param>
static void PrintVisualisation(VisualisationData data)
{
    var size = data.Building.Size;
    var top = data.TopLevel;
    Console.WriteLine($"Steps across room {StartRoom} from its west door to its east door, level by level");
    Console.WriteLine("(level 1 is its grid of rooms deployed; each level after expands every room once more):");
    Console.WriteLine($"  {"level",5}  {"expansions",10}  {"cells across",22}  {"steps",18}  {"× level before",14}");
    for (var level = 1; level <= top; level++)
    {
        var steps = data.Tables[level][StartRoom][Door.West, Door.East];
        var growth = level > 1 ? $"{steps / (double)data.Tables[level - 1][StartRoom][Door.West, Door.East]:F2}" : "";
        Console.WriteLine($"  {level,5}  {level - 1,10}  {BlockSide(size, level),22:N0}  {steps,18:N0}  {growth,14}");
    }

    var map = data.Chain[top];
    Console.WriteLine();
    Console.WriteLine($"The route across the whole map: room {StartRoom}'s grid, each block {BlockSide(size, top - 1):N0} cells across:");
    var crossed = new int[size, size];
    foreach (var segment in map.Segments)
    {
        crossed[segment.Row, segment.Column] |= Doors.Bit(segment.Enter) | Doors.Bit(segment.Exit);
    }
    PrintConnections(crossed, (_, _) => "· ", map.Enter, map.Exit);

    Console.WriteLine();
    Console.WriteLine($"Following its halfway step down the levels:");
    for (var level = top; level >= 0; level--)
    {
        var block = data.Chain[level];
        var where = level == top ? "the whole map" : $"row {block.Row}, column {block.Column} of the block above";
        Console.WriteLine(
            $"  level {level}: room {block.Room}, {where}; {Doors.Letter(block.Enter)}→{Doors.Letter(block.Exit)} " +
            $"in {block.Length:N0} steps, halfway step {block.Halfway:N0}");
    }

    var room = data.Chain[0];
    Console.WriteLine();
    Console.WriteLine($"Room {room.Room} at the bottom, its walk marked (◆ the halfway step):");
    var walked = new int[size, size];
    for (var i = 0; i < room.Cells.Length; i++)
    {
        var cell = room.Cells[i];
        var back = i == 0 ? room.Enter : Doors.Towards(cell, room.Cells[i - 1]);
        var on = i == room.Cells.Length - 1 ? room.Exit : Doors.Towards(cell, room.Cells[i + 1]);
        walked[cell.Row, cell.Column] = Doors.Bit(back) | Doors.Bit(on);
    }
    var plan = data.Building[room.Room].Mundane;
    var halfway = room.Cells[room.Halfway];
    PrintConnections(
        walked, (row, column) => plan[row][column] == '#' ? "██" : "  ", room.Enter, room.Exit,
        (halfway.Row, halfway.Column));
    Console.WriteLine();
}

/// <summary>Prints a grid with lines through it, two characters per cell so it looks square.</summary>
/// <param name="joins">Each cell's sides the line leaves through, as <c>Doors.Bit</c>s.</param>
/// <param name="background">The two characters for a cell with no line.</param>
/// <param name="enter">The side the line comes in from, marked with an arrow.</param>
/// <param name="exit">The side it leaves by, marked with an arrow.</param>
/// <param name="mark">A cell to mark with ◆, if any.</param>
static void PrintConnections(
    int[,] joins, Func<int, int, string> background, Door enter, Door exit, (int Row, int Column)? mark = null)
{
    // Indexed by the sides joined: north 1, east 2, south 4, west 8.
    const string lines = " ╵╶└╷│┌├╴┘─┴┐┤┬┼";
    var size = joins.GetLength(0);
    var middle = size / 2;
    void PrintArrow(Door side, string inwards, string outwards)
    {
        if (enter == side || exit == side)
        {
            Console.WriteLine($"  {new string(' ', middle * 2)}{(enter == side ? inwards : outwards)}");
        }
    }
    PrintArrow(Door.North, "↓", "↑");
    for (var row = 0; row < size; row++)
    {
        var text = new System.Text.StringBuilder(
            row != middle ? "  " : enter == Door.West ? "→ " : exit == Door.West ? "← " : "  ");
        for (var column = 0; column < size; column++)
        {
            var join = joins[row, column];
            if (mark == (row, column))
            {
                text.Append('◆').Append((join & Doors.Bit(Door.East)) != 0 ? '─' : ' ');
            }
            else if (join == 0)
            {
                text.Append(background(row, column));
            }
            else
            {
                text.Append(lines[join]).Append((join & Doors.Bit(Door.East)) != 0 ? '─' : ' ');
            }
        }
        if (row == middle)
        {
            text.Append(exit == Door.East ? "→" : enter == Door.East ? "←" : "");
        }
        Console.WriteLine(text.ToString().TrimEnd());
    }
    PrintArrow(Door.South, "↑", "↓");
}

/// <summary>
/// Checks the door tables against a breadth-first search of the actual cells, from any floor
/// in the map's left column to any in its right, at every level small enough to build.
/// </summary>
/// <param name="data">The rooms and their door tables.</param>
static void VerifyBySearchingCells(VisualisationData data)
{
    const long largestSide = 7000;
    Console.WriteLine("Checking against a search of every cell, at the levels small enough:");
    for (var level = 1; level <= data.TopLevel && BlockSide(data.Building.Size, level) <= largestSide; level++)
    {
        var timer = System.Diagnostics.Stopwatch.StartNew();
        var searched = SearchCells(data.Building, level);
        var tabled = data.Tables[level][StartRoom][Door.West, Door.East];
        var side = BlockSide(data.Building.Size, level);
        Console.WriteLine(
            $"  level {level}, {side:N0}×{side:N0} cells: search {searched:N0}, tables {tabled:N0} " +
            $"{(searched == tabled ? "✓" : "✗ DIFFERENT")} ({timer.ElapsedMilliseconds:N0} ms)");
    }
    Console.WriteLine();
}

/// <summary>
/// Builds the map at a level cell by cell and finds the fewest steps across it, from any floor
/// in the left column to any in the right (a breadth-first search, a layer of steps at a time).
/// </summary>
/// <param name="building">The rooms.</param>
/// <param name="level">The level: the start room expanded this many times, then deployed.</param>
/// <returns>The fewest steps across, or -1 if there's no way.</returns>
static long SearchCells(Building building, int level)
{
    var size = building.Size;
    char[,] names = { { StartRoom } };
    for (var expansion = 0; expansion < level; expansion++)
    {
        var across = names.GetLength(0);
        var expanded = new char[across * size, across * size];
        for (var row = 0; row < across * size; row++)
        {
            for (var column = 0; column < across * size; column++)
            {
                expanded[row, column] = building[names[row / size, column / size]].Recursive[row % size][column % size];
            }
        }
        names = expanded;
    }

    var side = names.GetLength(0) * size;
    var floor = new ulong[((long)side * side + 63) / 64];
    for (var row = 0; row < side; row++)
    {
        for (var column = 0; column < side; column++)
        {
            if (building[names[row / size, column / size]].Mundane[row % size][column % size] == '.')
            {
                var cell = (long)row * side + column;
                floor[cell >> 6] |= 1UL << (int)(cell & 63);
            }
        }
    }
    bool IsSet(ulong[] bits, long cell) => (bits[cell >> 6] & (1UL << (int)(cell & 63))) != 0;
    void Set(ulong[] bits, long cell) => bits[cell >> 6] |= 1UL << (int)(cell & 63);

    var seen = new ulong[floor.Length];
    var layer = new List<int>();
    for (var row = 0; row < side; row++)
    {
        if (IsSet(floor, (long)row * side))
        {
            layer.Add(row * side);
            Set(seen, (long)row * side);
        }
    }
    for (var steps = 0L; layer.Count > 0; steps++)
    {
        var next = new List<int>();
        foreach (var cell in layer)
        {
            var (row, column) = (cell / side, cell % side);
            if (column == side - 1)
            {
                return steps;
            }
            foreach (var door in Doors.All)
            {
                var (rowStep, columnStep) = Doors.Step(door);
                var (nextRow, nextColumn) = (row + rowStep, column + columnStep);
                var neighbour = nextRow * side + nextColumn;
                if (nextRow >= 0 && nextRow < side && nextColumn >= 0 && nextColumn < side
                    && IsSet(floor, neighbour) && !IsSet(seen, neighbour))
                {
                    Set(seen, neighbour);
                    next.Add(neighbour);
                }
            }
        }
        layer = next;
    }
    return -1;
}
#endif

#if WINDOWS
/// <summary>
/// The animation, level by level from a single room up to the whole map: the route through the
/// level's block is traced out from the block below (or, in the room, from the halfway step),
/// then the view zooms out until the block is one of its parent's grid.
/// </summary>
/// <param name="data">What to visualise.</param>
/// <returns>The number of steps.</returns>
static int AnimationSteps(VisualisationData data) => data.TopLevel * Phases.PerLevel + Phases.TraceSteps;

/// <summary>
/// Part 1 so far: the steps of the route traced so far, through the block on view.
/// </summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The whole steps completed.</param>
/// <returns>Both provisional answers.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var phase = Phases.At(step, data.TopLevel);
    var block = data.Chain[phase.Level];
    return (new(block.TracedSteps(phase.Trace).ToString(), $"level {phase.Level}, through room {block.Room}"), new("—"));
}

/// <summary>Fits the window: the zoom is drawn in a square as big as the height allows.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="available">The visible area, in 96-DPI pixels.</param>
/// <param name="step">The animation's position.</param>
/// <returns>The visible height, at least enough to read.</returns>
static int MeasureVisualisation(VisualisationData data, Size available, double step) => Math.Max(available.Height, 520);

/// <summary>
/// Draws the zoom: the block of the current level (and its parent around it, its child inside
/// it) as grids of room pictures, with the route through them; a header saying what's on view;
/// and a sidebar with the steps through each level's block.
/// </summary>
/// <param name="graphics">Where to draw, in 96-DPI pixels.</param>
/// <param name="data">What to visualise.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">The animation's position.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    const float margin = 20, headerHeight = 50, sidebarWidth = 300;
    var size = data.Building.Size;
    var phase = Phases.At(step, data.TopLevel);
    var level = phase.Level;
    var block = data.Chain[level];

    var side = Math.Max(200, Math.Min(bounds.Height - headerHeight - 2 * margin, bounds.Width - sidebarWidth - 3 * margin));
    var view = new RectangleF(bounds.X + margin, bounds.Y + margin + headerHeight, side, side);

    // Zooming out by a factor of `size` keeps one point still: where the block sits in its
    // parent, as a fraction of the way across. The block shrinks around it to its place there.
    var (fixedX, fixedY) = level < data.TopLevel ? (block.Column / (size - 1.0), block.Row / (size - 1.0)) : (0.5, 0.5);
    var blockSide = side * Math.Pow(size, -phase.Zoom);
    var current = new Square(
        view.X + (side - blockSide) * fixedX, view.Y + (side - blockSide) * fixedY, blockSide);

    var state = graphics.Save();
    graphics.SetClip(view);
    using (var surface = new SolidBrush(Theme.Surface))
    {
        graphics.FillRectangle(surface, view);
    }

    // The pictures: the parent's grid around, the block's own grid, and its child's inside.
    graphics.InterpolationMode = InterpolationMode.NearestNeighbor;
    graphics.PixelOffsetMode = PixelOffsetMode.Half;
    if (level < data.TopLevel)
    {
        var parent = new Square(
            current.X - block.Column * blockSide, current.Y - block.Row * blockSide, blockSide * size);
        DrawBlockPictures(graphics, data, level + 1, parent, view);
    }
    DrawBlockPictures(graphics, data, level, current, view);
    var child = level > 0 ? current.Child(data.Chain[level - 1].Row, data.Chain[level - 1].Column, size) : current;
    if (level > 0 && child.Side >= size)
    {
        DrawBlockPictures(graphics, data, level - 1, child, view);
    }
    graphics.PixelOffsetMode = PixelOffsetMode.Default;

    // Lines between the blocks of the grid, while they're big enough to see.
    var cellSide = blockSide / size;
    if (cellSide >= 10)
    {
        using var gridPen = new Pen(Color.FromArgb((int)Math.Min(110, (cellSide - 10) * 8), Color.White), 1);
        for (var i = 1; i < size; i++)
        {
            var x = (float)(current.X + i * cellSide);
            var y = (float)(current.Y + i * cellSide);
            graphics.DrawLine(gridPen, x, (float)current.Y, x, (float)(current.Y + blockSide));
            graphics.DrawLine(gridPen, (float)current.X, y, (float)(current.X + blockSide), y);
        }
    }

    // The route: traced so far through this block, and in full through the blocks inside it.
    var (from, to) = block.TracedInterval(phase.Trace);
    var lines = new List<PointF[]>();
    CollectRoute(data, level, current, from, to, 2, lines);
    using (var halo = new Pen(Color.FromArgb(230, Color.White), 6) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
    using (var pen = new Pen(Theme.Part1, 3) { LineJoin = LineJoin.Round, StartCap = LineCap.Round, EndCap = LineCap.Round })
    {
        foreach (var line in lines)
        {
            graphics.DrawLines(halo, line);
        }
        foreach (var line in lines)
        {
            graphics.DrawLines(pen, line);
        }
    }

    // The block followed down a level, outlined while the route grows out of it.
    if (level > 0 && phase.Zoom == 0)
    {
        using var childPen = new Pen(Color.FromArgb((int)(200 * (1 - phase.Trace) + 55), Theme.Text), 1.5f);
        graphics.DrawRectangle(childPen, child.ToRectangle());
    }
    // While zooming out, the block that was on view.
    if (phase.Zoom > 0)
    {
        using var blockPen = new Pen(Color.FromArgb((int)(220 * Math.Min(1, phase.Zoom * 3)), Theme.Text), 1.5f);
        graphics.DrawRectangle(blockPen, current.ToRectangle());
    }

    // The halfway step, which the route grows out from: a ring on its cell, at every level. Once
    // the cell is too small to see, the ring stays a fixed size (squares stay in doubles, so
    // its place is still exact with the room 19⁹ times smaller than the view).
    var room = current;
    for (var below = level; below > 0; below--)
    {
        room = room.Child(data.Chain[below - 1].Row, data.Chain[below - 1].Column, size);
    }
    var halfway = data.Chain[0].Cells[data.Chain[0].Halfway];
    var cell = room.Child(halfway.Row, halfway.Column, size);
    var radius = (float)Math.Max(6, cell.Side * 0.6);
    var (ringX, ringY) = ((float)(cell.X + cell.Side / 2), (float)(cell.Y + cell.Side / 2));
    using (var ringPen = new Pen(Theme.Text, 2))
    {
        graphics.DrawEllipse(ringPen, ringX - radius, ringY - radius, 2 * radius, 2 * radius);
    }
    graphics.Restore(state);

    using (var borderPen = new Pen(Theme.Border))
    {
        graphics.DrawRectangle(borderPen, view.X, view.Y, view.Width, view.Height);
    }
    DrawHeader(graphics, data, phase, new RectangleF(view.X, bounds.Y + margin, view.Width, headerHeight));
    DrawSidebar(graphics, data, phase, new RectangleF(
        view.Right + margin, view.Y, bounds.Right - margin - view.Right - margin, view.Height));
}

/// <summary>
/// Draws a block of the chain as its grid of pictures: each block inside it as a mosaic of its
/// own grid's rooms, or, for rooms, as their walls and floor.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="level">The level of the chain's block to draw.</param>
/// <param name="square">Where it is on screen.</param>
/// <param name="view">The visible area: pictures outside it are skipped.</param>
static void DrawBlockPictures(Graphics graphics, VisualisationData data, int level, Square square, RectangleF view)
{
    var room = data.Building[data.Chain[level].Room];
    if (!square.Overlaps(view))
    {
        return;
    }
    if (level == 0)
    {
        graphics.DrawImage(data.Plans[room.Name], square.ToRectangle());
        return;
    }
    var size = data.Building.Size;
    var pictures = level == 1 ? data.Plans : data.Mosaics;
    for (var row = 0; row < size; row++)
    {
        for (var column = 0; column < size; column++)
        {
            var inner = square.Child(row, column, size);
            if (inner.Overlaps(view))
            {
                graphics.DrawImage(pictures[room.Recursive[row][column]], inner.ToRectangle());
            }
        }
    }
}

/// <summary>
/// Collects the route through a block of the chain as lines on screen: the part between two
/// steps, with the block followed down a level drawn in full from its own route, while it's big
/// enough to show more than its own line.
/// </summary>
/// <param name="data">What to visualise.</param>
/// <param name="level">The level of the chain's block.</param>
/// <param name="square">Where it is on screen.</param>
/// <param name="from">The first step of its route to draw.</param>
/// <param name="to">The last.</param>
/// <param name="depth">How many levels further down to draw.</param>
/// <param name="lines">Where to add the lines.</param>
static void CollectRoute(VisualisationData data, int level, Square square, double from, double to, int depth, List<PointF[]> lines)
{
    var block = data.Chain[level];
    if (level > 0 && depth > 0)
    {
        var below = data.Chain[level - 1];
        var child = square.Child(below.Row, below.Column, data.Building.Size);
        if (child.Side >= 8)
        {
            AddSlice(block.Points, square, from, Math.Min(to, block.SeedStart), lines);
            AddSlice(block.Points, square, Math.Max(from, block.SeedEnd), to, lines);
            CollectRoute(data, level - 1, child, 0, below.Length, depth - 1, lines);
            return;
        }
    }
    AddSlice(block.Points, square, from, to, lines);
}

/// <summary>Adds the part of a route between two steps as a line on screen.</summary>
/// <param name="points">The route's points, in order.</param>
/// <param name="square">Where its block is on screen.</param>
/// <param name="from">The first step to draw.</param>
/// <param name="to">The last.</param>
/// <param name="lines">Where to add the line, if it's more than a point.</param>
static void AddSlice(RoutePoint[] points, Square square, double from, double to, List<PointF[]> lines)
{
    if (to <= from)
    {
        return;
    }
    var line = new List<PointF>();
    for (var i = 0; i + 1 < points.Length; i++)
    {
        var (a, b) = (points[i], points[i + 1]);
        var (low, high) = (Math.Max(a.Step, from), Math.Min(b.Step, to));
        if (low > high)
        {
            continue;
        }
        PointF At(double step)
        {
            var t = b.Step > a.Step ? (step - a.Step) / (b.Step - a.Step) : 0;
            return square.At(a.X + (b.X - a.X) * t, a.Y + (b.Y - a.Y) * t);
        }
        if (line.Count == 0)
        {
            line.Add(At(low));
        }
        line.Add(At(high));
    }
    if (line.Count >= 2)
    {
        lines.Add([.. line]);
    }
}

/// <summary>Draws what's on view: the level, the room, its size, and the steps through it.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="phase">Where the animation is.</param>
/// <param name="area">The area above the view.</param>
static void DrawHeader(Graphics graphics, VisualisationData data, Phase phase, RectangleF area)
{
    var block = data.Chain[phase.Level];
    var across = BlockSide(data.Building.Size, phase.Level);
    var whole = phase.Level == data.TopLevel ? ", the whole map" : "";
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    graphics.DrawString(
        $"Level {phase.Level}: room {block.Room}, {across:N0} cells across{whole}", Theme.Heading, textBrush, area.X, area.Y);
    var detail = phase.Zoom > 0
        ? $"Zooming out: it's one block of room {data.Chain[phase.Level + 1].Room}'s grid at level {phase.Level + 1}"
        : $"Route {Doors.Letter(block.Enter)}→{Doors.Letter(block.Exit)}: " +
          $"{block.TracedSteps(phase.Trace):N0} of {block.Length:N0} steps";
    graphics.DrawString(detail, Theme.Body, mutedBrush, area.X, area.Y + 24);
}

/// <summary>Draws the sidebar: how it works, and the steps through each level's block so far.</summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="phase">Where the animation is.</param>
/// <param name="area">The area beside the view.</param>
static void DrawSidebar(Graphics graphics, VisualisationData data, Phase phase, RectangleF area)
{
    var size = data.Building.Size;
    using var textBrush = new SolidBrush(Theme.Text);
    using var mutedBrush = new SolidBrush(Theme.MutedText);
    using var partBrush = new SolidBrush(Theme.Part1);
    var y = area.Y;
    graphics.DrawString("The middle of the route, level by level", Theme.Heading, textBrush, area.X, y);
    y += 28;
    var explanation =
        $"Each block is a {size}×{size} grid of blocks from the level below, crossed through the middles of " +
        "their sides. Knowing the steps between those doors for every room at one level gives the next " +
        $"level's, so nine levels reach the whole map: room {StartRoom} expanded {Expansions} times.";
    var textArea = new RectangleF(area.X, y, area.Width, 120);
    graphics.DrawString(explanation, Theme.Small, mutedBrush, textArea);
    y += graphics.MeasureString(explanation, Theme.Small, (int)area.Width).Height + 14;

    float[] columns = [0, 50, 100, 150];
    string[] titles = ["Level", "Room", "Doors", "Steps"];
    for (var i = 0; i < titles.Length; i++)
    {
        graphics.DrawString(titles[i], Theme.Small, mutedBrush, area.X + columns[i], y);
    }
    y += 20;
    for (var level = 0; level <= data.TopLevel; level++)
    {
        var block = data.Chain[level];
        var reached = level <= phase.Level;
        var brush = level == phase.Level ? partBrush : reached ? textBrush : mutedBrush;
        var steps = level < phase.Level ? $"{block.Length:N0}"
            : level == phase.Level ? $"{block.TracedSteps(phase.Trace):N0}" : "…";
        string[] cells = [$"{level}", reached ? $"{block.Room}" : "", reached ? $"{Doors.Letter(block.Enter)}→{Doors.Letter(block.Exit)}" : "", steps];
        for (var i = 0; i < cells.Length; i++)
        {
            graphics.DrawString(cells[i], Theme.Body, brush, area.X + columns[i], y);
        }
        y += 21;
    }

    y += 14;
    using (var pen = new Pen(Theme.Part1, 3))
    {
        graphics.DrawLine(pen, area.X, y + 9, area.X + 28, y + 9);
    }
    graphics.DrawString("Part 1's route", Theme.Small, mutedBrush, area.X + 36, y + 1);
    y += 22;
    using (var ringPen = new Pen(Theme.Text, 2))
    {
        graphics.DrawEllipse(ringPen, area.X + 8, y + 2, 13, 13);
    }
    graphics.DrawString("Its halfway step", Theme.Small, mutedBrush, area.X + 36, y + 1);
}
#endif

/// <summary>A side of a room or block, where its door is: in the middle of the side.</summary>
enum Door { North, East, South, West }

/// <summary>Helpers for doors and the steps between cells.</summary>
static class Doors
{
    /// <summary>Steps for a door that can't be reached: big enough, but safe to add to.</summary>
    public const long Unreachable = long.MaxValue / 4;

    /// <summary>All four doors, in order.</summary>
    public static readonly Door[] All = [Door.North, Door.East, Door.South, Door.West];

    /// <summary>The door across a boundary: a block's east door faces its neighbour's west door.</summary>
    public static Door Opposite(Door door) => (Door)(((int)door + 2) % 4);

    /// <summary>The step through a side, in rows and columns.</summary>
    public static (int Row, int Column) Step(Door door) => door switch
    {
        Door.North => (-1, 0),
        Door.East => (0, 1),
        Door.South => (1, 0),
        _ => (0, -1),
    };

    /// <summary>The cell in a grid where a door is: the middle of its side.</summary>
    /// <param name="door">The door.</param>
    /// <param name="size">The grid's size (odd).</param>
    /// <returns>The door's row and column.</returns>
    public static (int Row, int Column) Position(Door door, int size) => door switch
    {
        Door.North => (0, size / 2),
        Door.East => (size / 2, size - 1),
        Door.South => (size - 1, size / 2),
        _ => (size / 2, 0),
    };

    /// <summary>The side of a cell that faces a neighbouring cell.</summary>
    public static Door Towards(Cell from, Cell to) =>
        to.Row < from.Row ? Door.North : to.Column > from.Column ? Door.East : to.Row > from.Row ? Door.South : Door.West;

    /// <summary>A door as one bit: north 1, east 2, south 4, west 8.</summary>
    public static int Bit(Door door) => 1 << (int)door;

    /// <summary>A door's initial: N, E, S or W.</summary>
    public static char Letter(Door door) => "NESW"[(int)door];
}

/// <summary>A cell of a room, by row and column from its top left.</summary>
readonly record struct Cell(int Row, int Column);

/// <summary>A room type.</summary>
/// <param name="Name">Its name: one character, case sensitive.</param>
/// <param name="Index">Its place in the input, from 0 (it picks the room's colour).</param>
/// <param name="Recursive">Its grid of rooms, which replaces it at each expansion.</param>
/// <param name="Mundane">Its walls (<c>#</c>) and floor (<c>.</c>), when it's deployed.</param>
record Room(char Name, int Index, string[] Recursive, string[] Mundane);

/// <summary>All the rooms.</summary>
/// <param name="Size">The size of every room's grids (odd, so each side has a middle).</param>
/// <param name="Rooms">The rooms, in input order.</param>
record Building(int Size, Room[] Rooms)
{
    Dictionary<char, Room> ByName => field ??= Rooms.ToDictionary(room => room.Name);

    /// <summary>A room by its name.</summary>
    public Room this[char name] => ByName[name];
}

/// <summary>
/// The fewest steps through a block (a room, at some level) from each of its doors to each
/// other, <c>Doors.Unreachable</c> where there's no way. A walled-up door is unreachable
/// even from itself; an open one is 0 steps from itself.
/// </summary>
/// <param name="Steps">The steps, 4 per door, in <c>Door</c> order.</param>
readonly record struct DoorTable(long[] Steps)
{
    /// <summary>The steps from one door to another.</summary>
    public long this[Door from, Door to] => Steps[(int)from * 4 + (int)to];

    /// <summary>Whether a door opens onto floor.</summary>
    public bool IsOpen(Door door) => this[door, door] == 0;
}

/// <summary>A block of a room's grid crossed by a route through the room.</summary>
/// <param name="Row">The block's row in the grid.</param>
/// <param name="Column">Its column.</param>
/// <param name="Room">The block's room.</param>
/// <param name="Enter">The door the route comes in by.</param>
/// <param name="Exit">The door it leaves by.</param>
/// <param name="Start">The route's steps on reaching the block.</param>
/// <param name="Length">The steps through it.</param>
/// <param name="Cells">For a deployed room, the cells walked through it; otherwise empty.</param>
record Segment(int Row, int Column, char Room, Door Enter, Door Exit, long Start, long Length, Cell[] Cells);

/// <summary>
/// One level of the chain of blocks that holds the route's halfway step, from a single room
/// (level 0) to the whole map.
/// </summary>
/// <param name="Level">The level.</param>
/// <param name="Size">The rooms' grid size.</param>
/// <param name="Room">The block's room.</param>
/// <param name="Enter">The door the route comes in by.</param>
/// <param name="Exit">The door it leaves by.</param>
/// <param name="Length">The steps through the block.</param>
/// <param name="Row">The block's row in the grid of the level above (-1 for the whole map).</param>
/// <param name="Column">Its column.</param>
/// <param name="Segments">The route through the block's grid, above level 0.</param>
/// <param name="Cells">The cells walked, at level 0.</param>
/// <param name="Seed">Which segment is the next level down's block (-1 at level 0).</param>
/// <param name="Halfway">The halfway step's place along the route through this block.</param>
record ChainLevel(
    int Level, int Size, char Room, Door Enter, Door Exit, long Length, int Row, int Column,
    List<Segment> Segments, Cell[] Cells, int Seed, long Halfway)
{
    /// <summary>Where the part of the route already known from the level below starts.</summary>
    public long SeedStart => Seed >= 0 ? Segments[Seed].Start : Halfway;

    /// <summary>Where it ends (at level 0, just the halfway step).</summary>
    public long SeedEnd => Seed >= 0 ? Segments[Seed].Start + Segments[Seed].Length : Halfway;

#if WINDOWS
    /// <summary>
    /// The steps of the route traced so far, as it grows out from the part already known towards
    /// both of the block's doors.
    /// </summary>
    /// <param name="trace">How far it's grown: 0 to 1.</param>
    /// <returns>The first and last steps traced.</returns>
    public (double From, double To) TracedInterval(double trace) =>
        (SeedStart * (1 - trace), SeedEnd + (Length - SeedEnd) * trace);

    /// <summary>How many steps of the route are traced so far.</summary>
    /// <param name="trace">How far it's grown: 0 to 1.</param>
    /// <returns>The steps, rounded.</returns>
    public long TracedSteps(double trace)
    {
        var (from, to) = TracedInterval(trace);
        return (long)Math.Round(to - from);
    }

    /// <summary>
    /// The route as points across the block (0 to 1 each way), each with its step: at level 0
    /// and 1 through the centres of the cells walked; above that, through each block crossed,
    /// door to centre to door.
    /// </summary>
    public RoutePoint[] Points => field ??= Level switch
    {
        0 => [.. Cells.Select((cell, i) => new RoutePoint((cell.Column + 0.5) / Size, (cell.Row + 0.5) / Size, i))],
        1 => [.. Segments.SelectMany(segment => segment.Cells.Select((cell, i) => new RoutePoint(
            (segment.Column * Size + cell.Column + 0.5) / (Size * Size),
            (segment.Row * Size + cell.Row + 0.5) / (Size * Size),
            segment.Start + i)))],
        _ => [.. Segments.SelectMany(segment => new[]
        {
            DoorPoint(segment.Row, segment.Column, segment.Enter, segment.Start),
            new RoutePoint((segment.Column + 0.5) / Size, (segment.Row + 0.5) / Size, segment.Start + segment.Length / 2.0),
            DoorPoint(segment.Row, segment.Column, segment.Exit, segment.Start + segment.Length),
        })],
    };

    /// <summary>The middle of a block's side in the grid, as a route point.</summary>
    RoutePoint DoorPoint(int row, int column, Door door, double step) => door switch
    {
        Door.North => new((column + 0.5) / Size, (double)row / Size, step),
        Door.East => new((column + 1.0) / Size, (row + 0.5) / Size, step),
        Door.South => new((column + 0.5) / Size, (row + 1.0) / Size, step),
        _ => new((double)column / Size, (row + 0.5) / Size, step),
    };
#endif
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
/// <param name="Building">The rooms.</param>
/// <param name="Tables">Every room's door table, at every level.</param>
/// <param name="Chain">The blocks holding the route's halfway step, from level 0 to the whole map.</param>
record VisualisationData(Building Building, Dictionary<char, DoorTable>[] Tables, ChainLevel[] Chain)
{
    /// <summary>The level of the whole map.</summary>
    public int TopLevel => Chain.Length - 1;

#if WINDOWS
    /// <summary>Each room's picture as a grid of rooms: a pixel per room, in that room's colour.</summary>
    public Dictionary<char, Bitmap> Mosaics => field ??= Building.Rooms.ToDictionary(room => room.Name, room =>
        RoomPalette.Picture(Building.Size, (row, column) => RoomPalette.Colour(Building[room.Recursive[row][column]])));

    /// <summary>Each room's picture deployed: its walls and floor, in shades of its colour.</summary>
    public Dictionary<char, Bitmap> Plans => field ??= Building.Rooms.ToDictionary(room => room.Name, room =>
        RoomPalette.Picture(Building.Size, (row, column) =>
            RoomPalette.Colour(room, room.Mundane[row][column] == '#' ? 0.55 : 0.94)));
#endif
}

#if WINDOWS
/// <summary>A point along a route, across its block (0 to 1 each way), with its step.</summary>
readonly record struct RoutePoint(double X, double Y, double Step);

/// <summary>A square on screen, in doubles: deep zooms need more precision than floats.</summary>
readonly record struct Square(double X, double Y, double Side)
{
    /// <summary>The square of a block in this square's grid.</summary>
    public Square Child(int row, int column, int size) =>
        new(X + column * Side / size, Y + row * Side / size, Side / size);

    /// <summary>A point across the square (0 to 1 each way), on screen.</summary>
    public PointF At(double across, double down) => new((float)(X + across * Side), (float)(Y + down * Side));

    /// <summary>Whether the square shows in an area.</summary>
    public bool Overlaps(RectangleF area) =>
        X < area.Right && X + Side > area.Left && Y < area.Bottom && Y + Side > area.Top;

    /// <summary>The square as a rectangle, for drawing.</summary>
    public RectangleF ToRectangle() => new((float)X, (float)Y, (float)Side, (float)Side);
}

/// <summary>Where the animation is: a level, how far its route is traced, and how far it's zoomed out.</summary>
readonly record struct Phase(int Level, double Trace, double Zoom);

/// <summary>The animation's timing.</summary>
static class Phases
{
    /// <summary>Steps to trace the route through a level's block.</summary>
    public const int TraceSteps = 200;
    /// <summary>Steps to zoom out to the level above.</summary>
    public const int ZoomSteps = 150;
    /// <summary>Steps per level, but the top, which only traces.</summary>
    public const int PerLevel = TraceSteps + ZoomSteps;

    /// <summary>Where the animation is at a step.</summary>
    /// <param name="step">The step, fractional between steps.</param>
    /// <param name="topLevel">The level of the whole map.</param>
    /// <returns>The level, and the trace and zoom, each eased from 0 to 1.</returns>
    public static Phase At(double step, int topLevel)
    {
        var level = Math.Clamp((int)(step / PerLevel), 0, topLevel);
        var within = step - level * PerLevel;
        var trace = Math.Clamp(within / TraceSteps, 0, 1);
        var zoom = level == topLevel ? 0 : Math.Clamp((within - TraceSteps) / ZoomSteps, 0, 1);
        return new Phase(level, Ease(trace), Ease(zoom));
    }

    /// <summary>Eases in and out: slow at both ends.</summary>
    static double Ease(double t) => t * t * (3 - 2 * t);
}

/// <summary>The rooms' colours and pictures.</summary>
static class RoomPalette
{
    /// <summary>A room's colour: its own hue, at a lightness.</summary>
    /// <param name="room">The room.</param>
    /// <param name="lightness">From 0 (black) to 1 (white).</param>
    /// <returns>The colour.</returns>
    public static Color Colour(Room room, double lightness = 0.8)
    {
        // Spread the hues with the golden angle, so neighbours in the input aren't alike.
        var hue = room.Index * 137.508 % 360;
        const double saturation = 0.5;
        var chroma = (1 - Math.Abs(2 * lightness - 1)) * saturation;
        var sector = hue / 60;
        var second = chroma * (1 - Math.Abs(sector % 2 - 1));
        var (red, green, blue) = (int)sector switch
        {
            0 => (chroma, second, 0.0),
            1 => (second, chroma, 0.0),
            2 => (0.0, chroma, second),
            3 => (0.0, second, chroma),
            4 => (second, 0.0, chroma),
            _ => (chroma, 0.0, second),
        };
        var lift = lightness - chroma / 2;
        int Channel(double value) => (int)Math.Round(Math.Clamp(value + lift, 0, 1) * 255);
        return Color.FromArgb(Channel(red), Channel(green), Channel(blue));
    }

    /// <summary>A square picture, a pixel per cell.</summary>
    /// <param name="size">Its size.</param>
    /// <param name="colour">Each pixel's colour, by row and column.</param>
    /// <returns>The picture.</returns>
    public static Bitmap Picture(int size, Func<int, int, Color> colour)
    {
        var picture = new Bitmap(size, size);
        for (var row = 0; row < size; row++)
        {
            for (var column = 0; column < size; column++)
            {
                picture.SetPixel(column, row, colour(row, column));
            }
        }
        return picture;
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
