#!/usr/bin/env dotnet
// Advent of Code 2026 - Day 9
//
// One file, two ways to see the result:
// - Console (WSL/Linux): `./solution.cs [filename] [--debug]` prints the visualisation as
//   text, then the answers.
// - Window (Windows): `./winbuild.sh N` from the repository root builds dayN/publish/dayN.exe,
//   which shows the answers and the visualisation in a window. That build defines WINDOWS, so
//   the code in `#if WINDOWS` blocks is compiled only there.
//
// The puzzle: a grid of pipes (| - F 7 L J), blocks (#) and unknown cells (.). Every cell that
// isn't a block joins exactly two of its four sides, joins are shared with the neighbour on
// the other side, and nothing joins across the grid's edge or into a block. Part 1: deduce
// every pipe those rules force, then score each pipe by its letter and position. Part 2: the
// finished board is one closed loop through every cell that isn't a block; complete it and
// score it the same way.

#if WINDOWS
using System.Drawing;
using System.Drawing.Drawing2D;
using System.Drawing.Text;
using System.Windows.Forms;
#endif

const string Title = "Day 9";
const char UnknownCell = '.';
const char BlockCell = '#';
const int ColumnWeight = 1000;  // Each column adds this much to a pipe's position factor; each row adds 1.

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
    var board = SolveBoard(ParseInput(filename));
    if (debug)
    {
        Console.WriteLine(
            $"Loaded a {board.Rows}×{board.Columns} board; part 1 made {board.Part1Moves:N0} deductions, " +
            $"part 2 {board.Moves.Length - board.Part1Moves:N0} moves, exploring {board.Guesses:N0} guesses in all");
    }
    // The score after each move, for the window's running totals.
    var scoreAfter = new long[board.Moves.Length + 1];
    scoreAfter[0] = ScoreBoard(board.Given);
    for (var i = 0; i < board.Moves.Length; i++)
    {
        var move = board.Moves[i];
        scoreAfter[i + 1] = scoreAfter[i] + (move.FindsPipe ? ScoreCell(move.Pipe, move.Row, move.Column) : 0);
    }
    return new Result(SolvePart1(board), SolvePart2(board), new VisualisationData(board, scoreAfter));
}

/// <summary>Reads the puzzle input.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The board's rows of characters, which must all be the same length.</returns>
static char[][] ParseInput(string filename)
{
    var rows = File.ReadAllText(filename).TrimEnd('\n').Split('\n').Select(line => line.TrimEnd('\r').ToCharArray()).ToArray();
    if (rows.Any(row => row.Length != rows[0].Length))
    {
        throw new FormatException("The board's rows aren't all the same length");
    }
    var unexpected = rows.SelectMany(row => row).FirstOrDefault(cell => !IsPipe(cell) && cell is not (UnknownCell or BlockCell));
    if (unexpected != default)
    {
        throw new FormatException($"Unexpected character '{unexpected}' in the board");
    }
    return rows;
}

/// <summary>
/// Solves the board for both parts. Part 1 applies the two cell rules until nothing changes.
/// Part 2 carries on from there with the loop rule, guessing when the rules run out, and keeps
/// searching after the first solution to see whether there's a second.
/// </summary>
/// <param name="given">The board as given.</param>
/// <returns>The board after each part, with every move in the order it was made.</returns>
/// <exception cref="InvalidOperationException">If part 1's rules contradict each other.</exception>
static Board SolveBoard(char[][] given)
{
    var state = SetUp(given);
    if (!Propagate(state))
    {
        throw new InvalidOperationException("The board contradicts itself");
    }
    var part1Moves = state.Moves.Count;
    var part1 = state.Cells.Select(row => row.ToArray()).ToArray();

    var search = new SearchLog();
    var part2 = state.Clone();
    var solutions = StartPieces(part2) ? Search(part2, 2, search) : 0;
    var completed = search.Solution;
    return new Board(
        given,
        part1,
        completed?.Cells,
        completed?.Boundaries ?? state.Boundaries,
        search.Moves ?? [.. state.Moves.Take(part1Moves)],
        part1Moves,
        solutions,
        search.Guesses,
        completed is null ? [] : FindLoop(completed.Cells));
}

/// <summary>
/// The board before any deduction: the grid's edges and the blocks close their sides, and each
/// given pipe joins two sides and closes the other two. Every unknown cell is queued to check.
/// </summary>
/// <param name="given">The board as given.</param>
/// <returns>The starting state.</returns>
/// <exception cref="InvalidOperationException">If the given pipes contradict each other.</exception>
static LoopState SetUp(char[][] given)
{
    var rows = given.Length;
    var columns = given[0].Length;
    var state = new LoopState(new Boundaries(rows, columns), given.Select(row => row.ToArray()).ToArray(), []);
    void Fix(int row, int column, Side side, Join join)
    {
        if (!Decide(state, row, column, side, join, Boundary.Given))
        {
            throw new InvalidOperationException($"The {side} side of row {row}, column {column} is both joined and closed");
        }
    }
    for (var row = 0; row < rows; row++)
    {
        Fix(row, 0, Side.Left, Join.Closed);
        Fix(row, columns - 1, Side.Right, Join.Closed);
    }
    for (var column = 0; column < columns; column++)
    {
        Fix(0, column, Side.Up, Join.Closed);
        Fix(rows - 1, column, Side.Down, Join.Closed);
    }
    for (var row = 0; row < rows; row++)
    {
        for (var column = 0; column < columns; column++)
        {
            var cell = given[row][column];
            if (cell == UnknownCell)
            {
                state.Pending.Enqueue(row * columns + column);
                continue;
            }
            var joins = SidesOf(cell);
            foreach (var side in Sides.All)
            {
                Fix(row, column, side, joins.Contains(side) ? Join.Joined : Join.Closed);
            }
        }
    }
    return state;
}

/// <summary>
/// Records what's known about one side of a cell, and queues the cells on both sides to check
/// again. Once part 2 tracks pieces, a join also merges the two cells' pieces.
/// </summary>
/// <param name="state">The board being solved.</param>
/// <param name="row">The cell's row.</param>
/// <param name="column">The cell's column.</param>
/// <param name="side">Which side.</param>
/// <param name="join">Joined or closed.</param>
/// <param name="decidedAt">The move that decides it, or <see cref="Boundary.Given"/>.</param>
/// <returns>
/// False if that contradicts the board: the boundary is already known the other way, a cell
/// would get a third join, or a loop would close before it takes in every cell.
/// </returns>
static bool Decide(LoopState state, int row, int column, Side side, Join join, int decidedAt)
{
    ref var boundary = ref state.Boundaries.At(row, column, side);
    if (boundary.Join == join)
    {
        return true;
    }
    if (boundary.Join != Join.Unknown)
    {
        return false;
    }
    var (rowStep, columnStep) = Offset(side);
    var (nextRow, nextColumn) = (row + rowStep, column + columnStep);
    var joining = join == Join.Joined && state.OtherEnd is not null;
    if (joining && (JoinsAt(state, row, column) == 2 || JoinsAt(state, nextRow, nextColumn) == 2))
    {
        return false;
    }
    boundary = new Boundary(join, decidedAt);
    if (joining && !Merge(state, state.IndexOf(row, column), state.IndexOf(nextRow, nextColumn)))
    {
        return false;
    }
    Enqueue(state, row, column);
    Enqueue(state, nextRow, nextColumn);
    return true;
}

/// <summary>Queues a cell to check, if it's on the board and its pipe isn't known yet.</summary>
static void Enqueue(LoopState state, int row, int column)
{
    if (row >= 0 && row < state.Cells.Length && column >= 0 && column < state.Columns && state.Cells[row][column] == UnknownCell)
    {
        state.Pending.Enqueue(state.IndexOf(row, column));
    }
}

/// <summary>How many of a cell's sides are known to be joined.</summary>
static int JoinsAt(LoopState state, int row, int column) =>
    Sides.All.Count(side => state.Boundaries.At(row, column, side).Join == Join.Joined);

/// <summary>
/// Applies the rules until nothing changes. A cell with two sides joined closes the rest, and
/// one with two sides closed joins the rest; either way its pipe is now known. Once part 2
/// tracks pieces, the loop rule closes the boundary between a piece's two ends when they're
/// neighbours, as joining them would close a loop early.
/// </summary>
/// <param name="state">The board being solved; moves made are added to its list.</param>
/// <returns>False if the board contradicts itself.</returns>
static bool Propagate(LoopState state)
{
    while (true)
    {
        if (state.LoopChecks.TryDequeue(out var ends))
        {
            if (!ApplyLoopRule(state, ends.First, ends.Second))
            {
                return false;
            }
            continue;
        }
        if (!state.Pending.TryDequeue(out var index))
        {
            return true;
        }
        var (row, column) = state.CellAt(index);
        if (state.Cells[row][column] != UnknownCell)
        {
            continue;
        }
        var joined = JoinsAt(state, row, column);
        var closed = Sides.All.Count(side => state.Boundaries.At(row, column, side).Join == Join.Closed);
        if (joined > 2 || closed > 2)
        {
            return false;
        }
        if (joined < 2 && closed < 2)
        {
            continue;
        }
        // Two joined closes the rest; two closed joins the rest.
        var fill = joined == 2 ? Join.Closed : Join.Joined;
        var decidedAt = state.Moves.Count;
        var decided = Sides.All.Where(side => state.Boundaries.At(row, column, side).Join == Join.Unknown).ToArray();
        foreach (var side in decided)
        {
            if (!Decide(state, row, column, side, fill, decidedAt))
            {
                return false;
            }
        }
        var pipeSides = Sides.All.Where(side => state.Boundaries.At(row, column, side).Join == Join.Joined).ToArray();
        state.Cells[row][column] = PipeJoining(pipeSides[0], pipeSides[1]);
        state.Moves.Add(new Move(fill == Join.Closed ? Reason.TwoJoined : Reason.TwoClosed, row, column, decided, state.Cells[row][column]));
    }
}

/// <summary>
/// Starts tracking pieces for part 2: every cell is a piece of one, then each joined boundary
/// merges two pieces.
/// </summary>
/// <param name="state">The board after part 1.</param>
/// <returns>False if the joins already close a loop early.</returns>
static bool StartPieces(LoopState state)
{
    var cellCount = state.Cells.Length * state.Columns;
    state.OtherEnd = [.. Enumerable.Range(0, cellCount)];
    state.PieceSize = [.. Enumerable.Repeat(1, cellCount)];
    state.LoopCells = state.Cells.Sum(row => row.Count(cell => cell != BlockCell));
    for (var row = 0; row < state.Cells.Length; row++)
    {
        for (var column = 0; column < state.Columns; column++)
        {
            foreach (var side in new[] { Side.Right, Side.Down })
            {
                var (rowStep, columnStep) = Offset(side);
                if (state.Boundaries.At(row, column, side).Join == Join.Joined &&
                    !Merge(state, state.IndexOf(row, column), state.IndexOf(row + rowStep, column + columnStep)))
                {
                    return false;
                }
            }
        }
    }
    return true;
}

/// <summary>
/// Joins two cells' pieces into one. Each piece is a run of joined cells with two loose ends
/// (a lone cell is both ends of its own piece); only the ends know the other end and the size.
/// The merged piece's ends are queued for the loop rule.
/// </summary>
/// <param name="state">The board being solved.</param>
/// <param name="first">One cell, an end of its piece.</param>
/// <param name="second">The other cell, an end of its piece.</param>
/// <returns>False if the join closes a loop that doesn't take in every cell.</returns>
static bool Merge(LoopState state, int first, int second)
{
    var otherEnd = state.OtherEnd!;
    var size = state.PieceSize!;
    if (otherEnd[first] == second)
    {
        // The two ends of one piece: this closes a loop, which must be the whole board.
        return size[first] == state.LoopCells;
    }
    var (firstEnd, secondEnd) = (otherEnd[first], otherEnd[second]);
    otherEnd[firstEnd] = secondEnd;
    otherEnd[secondEnd] = firstEnd;
    size[firstEnd] = size[secondEnd] = size[first] + size[second];
    state.LoopChecks.Enqueue((firstEnd, secondEnd));
    return true;
}

/// <summary>
/// The loop rule: if a piece's two ends are neighbours and the boundary between them isn't
/// known, joining them would close a loop that leaves the other cells out, so it's closed.
/// </summary>
/// <param name="state">The board being solved.</param>
/// <param name="first">One end of a piece, when it was queued.</param>
/// <param name="second">The other end.</param>
/// <returns>False if closing the boundary contradicts the board.</returns>
static bool ApplyLoopRule(LoopState state, int first, int second)
{
    var (row, column) = state.CellAt(first);
    var (otherRow, otherColumn) = state.CellAt(second);
    // The piece may have grown since: only its current ends count.
    if (state.OtherEnd![first] != second || state.OtherEnd[second] != first ||
        JoinsAt(state, row, column) == 2 || JoinsAt(state, otherRow, otherColumn) == 2)
    {
        return true;
    }
    var side = Sides.All.FirstOrDefault(side => Offset(side) == (otherRow - row, otherColumn - column), (Side)(-1));
    if (side < 0 || state.Boundaries.At(row, column, side).Join != Join.Unknown || state.PieceSize![first] == state.LoopCells)
    {
        return true;
    }
    var size = state.PieceSize[first];
    if (!Decide(state, row, column, side, Join.Closed, state.Moves.Count))
    {
        return false;
    }
    state.Moves.Add(new Move(Reason.LoopRule, row, column, [side], UnknownCell, size));
    return true;
}

/// <summary>
/// Searches for loops when the rules run out: picks an unknown boundary, tries it joined on a
/// copy, and if that leads nowhere closes it, then carries on.
/// </summary>
/// <param name="state">The board being solved, changed as the search goes.</param>
/// <param name="limit">How many solutions to stop at.</param>
/// <param name="log">Counts the guesses, and keeps the first solution with its moves.</param>
/// <returns>How many solutions were found, up to the limit.</returns>
static int Search(LoopState state, int limit, SearchLog log)
{
    var solutions = 0;
    while (true)
    {
        if (!Propagate(state))
        {
            return solutions;
        }
        if (ChooseGuess(state) is not { } guess)
        {
            // Every boundary is known, and no loop closed early, so it's one loop.
            if (log.Solution is null)
            {
                log.Solution = state;
                log.Moves = [.. state.Moves];
            }
            return solutions + 1;
        }
        log.Guesses++;
        var mark = state.Moves.Count;
        var trial = state.Clone();
        if (Guess(trial, guess, Join.Joined, Reason.Guess))
        {
            solutions += Search(trial, limit - solutions, log);
        }
        state.Moves.RemoveRange(mark, state.Moves.Count - mark);
        if (solutions >= limit || !Guess(state, guess, Join.Closed, Reason.Refuted))
        {
            return solutions;
        }
    }
}

/// <summary>
/// Picks a boundary to guess: an unknown side of the cell with the most sides known, ideally
/// one with a side joined and a side closed, which either answer decides.
/// </summary>
/// <param name="state">The board, after the rules have run out.</param>
/// <returns>The cell and side, or null if every cell is known.</returns>
static (int Row, int Column, Side Side)? ChooseGuess(LoopState state)
{
    (int Row, int Column, Side Side)? best = null;
    var bestKnown = -1;
    for (var row = 0; row < state.Cells.Length && bestKnown < 2; row++)
    {
        for (var column = 0; column < state.Columns && bestKnown < 2; column++)
        {
            if (state.Cells[row][column] != UnknownCell)
            {
                continue;
            }
            var known = Sides.All.Count(side => state.Boundaries.At(row, column, side).Join != Join.Unknown);
            if (known > bestKnown)
            {
                bestKnown = known;
                best = (row, column, Sides.All.First(side => state.Boundaries.At(row, column, side).Join == Join.Unknown));
            }
        }
    }
    return best;
}

/// <summary>Sets a guessed boundary, as a move.</summary>
/// <param name="state">The board being solved.</param>
/// <param name="guess">The cell and side.</param>
/// <param name="join">Joined or closed.</param>
/// <param name="reason">A guess, or the other way after a guess failed.</param>
/// <returns>False if that contradicts the board straight away.</returns>
static bool Guess(LoopState state, (int Row, int Column, Side Side) guess, Join join, Reason reason)
{
    if (!Decide(state, guess.Row, guess.Column, guess.Side, join, state.Moves.Count))
    {
        return false;
    }
    state.Moves.Add(new Move(reason, guess.Row, guess.Column, [guess.Side], UnknownCell));
    return true;
}

/// <summary>Follows the completed loop from its first cell, in reading order.</summary>
/// <param name="cells">The completed board.</param>
/// <returns>Every cell on the loop, in order round it.</returns>
static (int Row, int Column)[] FindLoop(char[][] cells)
{
    var start = Enumerable.Range(0, cells.Length)
        .SelectMany(row => Enumerable.Range(0, cells[row].Length).Select(column => (Row: row, Column: column)))
        .First(cell => IsPipe(cells[cell.Row][cell.Column]));
    var loop = new List<(int Row, int Column)>();
    var (current, cameFrom) = (start, (Side)(-1));
    do
    {
        loop.Add(current);
        var side = SidesOf(cells[current.Row][current.Column]).First(side => side != cameFrom);
        var (rowStep, columnStep) = Offset(side);
        current = (current.Row + rowStep, current.Column + columnStep);
        cameFrom = (Side)(((int)side + 2) % 4);
    }
    while (current != start);
    return [.. loop];
}

/// <summary>Scores part 1: every pipe once the cell rules have run out.</summary>
/// <param name="board">The solved board.</param>
/// <returns>The total score, with how many pipes were deduced and how many cells stay unknown.</returns>
static Answer SolvePart1(Board board)
{
    var unknown = board.Part1.Sum(row => row.Count(cell => cell == UnknownCell));
    return new(
        ScoreBoard(board.Part1).ToString(),
        $"{board.Part1Moves:N0} pipes deduced, {unknown:N0} cells still unknown");
}

/// <summary>Scores part 2: every pipe once the board is one closed loop.</summary>
/// <param name="board">The solved board.</param>
/// <returns>The total score, with how the loop was completed and whether it's the only one.</returns>
static Answer SolvePart2(Board board)
{
    if (board.Completed is null)
    {
        return new("—", "no single loop fits");
    }
    var part2 = board.Moves.Skip(board.Part1Moves).ToArray();
    return new(
        ScoreBoard(board.Completed).ToString(),
        $"{part2.Count(move => move.FindsPipe):N0} pipes found, {part2.Count(move => move.Reason == Reason.LoopRule):N0} " +
        $"by the loop rule, {part2.Count(move => move.Reason == Reason.Guess):N0} guesses kept and " +
        $"{part2.Count(move => move.Reason == Reason.Refuted):N0} refuted; " +
        (board.Solutions == 1 ? "the only loop" : "one of several loops"));
}


/// <summary>Adds up the score of every pipe on a board.</summary>
/// <param name="cells">The board's rows.</param>
/// <returns>The total of each pipe's base score times its position factor.</returns>
static long ScoreBoard(char[][] cells)
{
    long total = 0;
    for (var row = 0; row < cells.Length; row++)
    {
        for (var column = 0; column < cells[row].Length; column++)
        {
            total += ScoreCell(cells[row][column], row, column);
        }
    }
    return total;
}

/// <summary>One cell's score: its pipe's base score times 1 + row + 1000 × column.</summary>
/// <param name="cell">The cell's character; blocks and unknown cells score 0.</param>
/// <param name="row">The cell's row, from 0.</param>
/// <param name="column">The cell's column, from 0.</param>
/// <returns>The cell's score.</returns>
static long ScoreCell(char cell, int row, int column) =>
    BaseScore(cell) * (1L + row + (long)ColumnWeight * column);

/// <summary>A pipe's base score; 0 for anything that isn't a pipe.</summary>
static int BaseScore(char cell) => cell switch
{
    '|' => 2,
    '-' => 3,
    'F' => 5,
    '7' => 7,
    'L' => 11,
    'J' => 13,
    _ => 0,
};

/// <summary>Whether a character is one of the six pipes.</summary>
static bool IsPipe(char cell) => BaseScore(cell) > 0;

/// <summary>The two sides a pipe joins.</summary>
/// <param name="pipe">One of the six pipes.</param>
/// <returns>Its two sides; none for a block or an unknown cell.</returns>
static Side[] SidesOf(char pipe) => pipe switch
{
    '|' => [Side.Up, Side.Down],
    '-' => [Side.Left, Side.Right],
    'F' => [Side.Right, Side.Down],
    '7' => [Side.Left, Side.Down],
    'L' => [Side.Up, Side.Right],
    'J' => [Side.Up, Side.Left],
    _ => [],
};

/// <summary>The pipe that joins two sides.</summary>
/// <param name="first">One side.</param>
/// <param name="second">Another side.</param>
/// <returns>The pipe's character.</returns>
static char PipeJoining(Side first, Side second) =>
    "|-F7LJ".Single(pipe => SidesOf(pipe).Contains(first) && SidesOf(pipe).Contains(second));

/// <summary>The step from a cell to its neighbour on one side.</summary>
/// <param name="side">The side.</param>
/// <returns>The change in row and column.</returns>
static (int Row, int Column) Offset(Side side) => side switch
{
    Side.Up => (-1, 0),
    Side.Right => (0, 1),
    Side.Down => (1, 0),
    _ => (0, -1),
};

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
/// Prints the board at the end (completed if part 2 found a loop): given pipes in light lines,
/// part 1's in heavy lines and part 2's in double lines. Then the score by pipe.
/// </summary>
/// <param name="data">What to visualise.</param>
static void PrintVisualisation(VisualisationData data)
{
    var board = data.Board;
    var counts = CountCells(board);
    var final = board.Completed ?? board.Part1;
    Console.WriteLine(
        $"{board.Rows}×{board.Columns} board: {counts.Given:N0} pipes given, {counts.Blocks:N0} blocks, " +
        $"{counts.Part1 + counts.Part2 + counts.Unknown:N0} unknown cells");
    Console.WriteLine($"Part 1 deduced {counts.Part1:N0} pipes, part 2 found {counts.Part2:N0}; {counts.Unknown:N0} cells still unknown");
    if (board.Completed is not null)
    {
        Console.WriteLine(
            $"One loop through all {board.Loop.Length:N0} cells; part 2's search explored {board.Guesses:N0} guesses, " +
            (board.Solutions == 1 ? "and no other loop fits" : "and another loop fits too"));
    }
    Console.WriteLine("Light lines given, heavy lines deduced in part 1, double lines found in part 2, · unknown");
    Console.WriteLine();
    for (var row = 0; row < board.Rows; row++)
    {
        var line = new char[board.Columns];
        for (var column = 0; column < board.Columns; column++)
        {
            var cell = final[row][column];
            var style = board.Given[row][column] != UnknownCell ? "│─┌┐└┘"
                : board.Part1[row][column] != UnknownCell ? "┃━┏┓┗┛"
                : "║═╔╗╚╝";
            line[column] = cell switch
            {
                UnknownCell => '·',
                BlockCell => '█',
                _ => style["|-F7LJ".IndexOf(cell)],
            };
        }
        Console.WriteLine(line);
    }
    Console.WriteLine();
    Console.WriteLine("Pipe  Base   Given  Part 1  Part 2  Score");
    foreach (var pipe in "|-F7LJ")
    {
        var (given, part1, part2) = (0, 0, 0);
        long score = 0;
        for (var row = 0; row < board.Rows; row++)
        {
            for (var column = 0; column < board.Columns; column++)
            {
                if (final[row][column] != pipe)
                {
                    continue;
                }
                if (board.Given[row][column] == pipe)
                {
                    given++;
                }
                else if (board.Part1[row][column] == pipe)
                {
                    part1++;
                }
                else
                {
                    part2++;
                }
                score += ScoreCell(pipe, row, column);
            }
        }
        Console.WriteLine($"  {pipe}  {BaseScore(pipe),5}  {given,6:N0}  {part1,6:N0}  {part2,6:N0}  {score:N0}");
    }
    Console.WriteLine();
}
#endif

/// <summary>Counts the board's kinds of cell.</summary>
/// <param name="board">The solved board.</param>
/// <returns>Pipes given, blocks, pipes found by each part, and cells still unknown at the end.</returns>
static (int Given, int Blocks, int Part1, int Part2, int Unknown) CountCells(Board board)
{
    var cells = board.Given.SelectMany(row => row).ToArray();
    var part2 = board.Moves.Skip(board.Part1Moves).Count(move => move.FindsPipe);
    var unknown = board.Part1.Sum(row => row.Count(cell => cell == UnknownCell)) - part2;
    return (cells.Count(IsPipe), cells.Count(cell => cell == BlockCell), board.Part1Moves, part2, unknown);
}

#if WINDOWS
const int TargetSteps = 1500;     // Roughly how many steps each part's moves take; small boards take one per step.
const int PauseSteps = 40;        // Steps between the parts, while the cells part 1 left unknown dim.
const int PulseSteps = 500;       // Steps for the pulse to travel round the completed loop.
const int RecentSteps = 6;        // How many steps a move's glow lasts.
const int CanvasMargin = 16;
const int SidebarWidth = 240;
const float MaxCellSize = 40;
const int ZoomCells = 7;          // The zoomed view of the latest move is this many cells square.
const float ZoomCellSize = 30;
const int MinCanvasHeight = 660;

/// <summary>
/// The animation's phases: part 1's moves, a pause, part 2's moves, and the pulse round the
/// loop (if one fits).
/// </summary>
/// <param name="data">What to visualise.</param>
/// <returns>How many moves each part's steps show, and how many steps each part takes.</returns>
static (int Part1PerStep, int Part1Steps, int Part2PerStep, int Part2Steps, int Pulse) Timeline(VisualisationData data)
{
    var part1Moves = data.Board.Part1Moves;
    var part2Moves = data.Board.Moves.Length - part1Moves;
    var part1PerStep = Math.Max(1, (part1Moves + TargetSteps - 1) / TargetSteps);
    var part2PerStep = Math.Max(1, (part2Moves + TargetSteps - 1) / TargetSteps);
    return (part1PerStep, (part1Moves + part1PerStep - 1) / part1PerStep,
        part2PerStep, (part2Moves + part2PerStep - 1) / part2PerStep,
        data.Board.Completed is null ? 0 : PulseSteps);
}

/// <summary>Where the animation is at a step.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The animation's position.</param>
/// <returns>
/// The moves made, which part is showing, how far the unknown cells have dimmed (0 to 1), how
/// far the pulse has gone round the loop (0 to 1, or −1 before it starts).
/// </returns>
static (int Done, int Part, double Dim, double Pulse) StageAt(VisualisationData data, double step)
{
    var (part1PerStep, part1Steps, part2PerStep, part2Steps, _) = Timeline(data);
    var part1Moves = data.Board.Part1Moves;
    if (step < part1Steps)
    {
        return (Math.Min(part1Moves, (int)(step * part1PerStep)), 1, 0, -1);
    }
    step -= part1Steps;
    if (step < PauseSteps)
    {
        return (part1Moves, 1, step / PauseSteps, -1);
    }
    step -= PauseSteps;
    if (step < part2Steps || data.Board.Completed is null)
    {
        return (Math.Min(data.Board.Moves.Length, part1Moves + (int)(step * part2PerStep)), 2, 1, -1);
    }
    step -= part2Steps;
    return (data.Board.Moves.Length, 2, 1, Math.Min(1, step / PulseSteps));
}

/// <summary>The step at which a move is shown.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="move">The move's index.</param>
/// <returns>The step: fractional, as each step shows a few moves.</returns>
static double StepOfMove(VisualisationData data, int move)
{
    var (part1PerStep, part1Steps, part2PerStep, _, _) = Timeline(data);
    return move < data.Board.Part1Moves
        ? (move + 1) / (double)part1PerStep
        : part1Steps + PauseSteps + (move - data.Board.Part1Moves + 1) / (double)part2PerStep;
}

/// <summary>Part 1's moves, a pause, part 2's moves, and a pulse round the completed loop.</summary>
/// <param name="data">What to visualise.</param>
/// <returns>The number of steps.</returns>
static int AnimationSteps(VisualisationData data)
{
    var (_, part1Steps, _, part2Steps, pulse) = Timeline(data);
    return part1Steps + PauseSteps + part2Steps + pulse;
}

/// <summary>Both scores so far: the given pipes and those found by the step.</summary>
/// <param name="data">What to visualise.</param>
/// <param name="step">The whole steps completed.</param>
/// <returns>Part 1's score so far, and part 2's once its moves start.</returns>
static (Answer Part1, Answer Part2) AnswersAt(VisualisationData data, int step)
{
    var board = data.Board;
    var (done, part, _, _) = StageAt(data, step);
    var part1Done = Math.Min(done, board.Part1Moves);
    var part1 = new Answer(data.ScoreAfter[part1Done].ToString(), $"{part1Done:N0} of {board.Part1Moves:N0} pipes deduced");
    if (part == 1)
    {
        return (part1, new("—"));
    }
    var found = board.Moves.Take(done).Skip(board.Part1Moves).Count(move => move.FindsPipe);
    return (part1, new(data.ScoreAfter[done].ToString(), $"{found:N0} more pipes found"));
}

/// <summary>Fits the board to the window, unless the window is too short for the sidebar.</summary>
static int MeasureVisualisation(VisualisationData data, Size available, double step) =>
    Math.Max(available.Height, MinCanvasHeight);

/// <summary>
/// Draws the board as it's solved: blocks in black, given pipes in grey, part 1's pipes in its
/// colour and part 2's in its colour, each glowing as it's found, and the known joins of cells
/// not yet found as short stubs. Unknown cells are shaded, darker once part 1 is over. When
/// the loop is complete, a pulse travels all the way round it. Beside the board, a zoomed view
/// of the latest move with the rule behind it.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="bounds">The area to draw in.</param>
/// <param name="step">The animation's position.</param>
static void DrawVisualisation(Graphics graphics, VisualisationData data, Rectangle bounds, double step)
{
    var board = data.Board;
    var (done, part, dim, pulse) = StageAt(data, step);
    var partColour = part == 1 ? Theme.Part1 : Theme.Part2;

    // The board, as big as fits beside the sidebar.
    var boardWidth = bounds.Width - SidebarWidth - 3 * CanvasMargin;
    var boardHeight = bounds.Height - 2 * CanvasMargin;
    var cell = Math.Min(MaxCellSize, Math.Min((float)boardWidth / board.Columns, (float)boardHeight / board.Rows));
    var origin = new PointF(bounds.Left + CanvasMargin, bounds.Top + CanvasMargin);
    var boardArea = new RectangleF(origin.X, origin.Y, cell * board.Columns, cell * board.Rows);
    using (var surface = new SolidBrush(Theme.Surface))
    {
        graphics.FillRectangle(surface, RectangleF.Inflate(boardArea, 4, 4));
    }

    // The latest moves glow, fading over a few steps: the cell, and for a move that decides one
    // boundary, the cell across it too.
    for (var i = done - 1; i >= 0; i--)
    {
        var age = Math.Max(0, step - StepOfMove(data, i)) / RecentSteps;
        if (age >= 1)
        {
            break;
        }
        using var glow = new SolidBrush(Color.FromArgb((int)(120 * (1 - age)), i < board.Part1Moves ? Theme.Part1 : Theme.Part2));
        foreach (var (row, column) in CellsOf(board.Moves[i]))
        {
            var cellArea = new RectangleF(origin.X + column * cell, origin.Y + row * cell, cell, cell);
            graphics.FillRectangle(glow, RectangleF.Inflate(cellArea, cell * 0.9f, cell * 0.9f));
        }
    }
    DrawCells(graphics, data, done, part, dim, origin, cell, (0, board.Rows), (0, board.Columns), showClosed: false);
    if (pulse >= 0)
    {
        DrawPulse(graphics, board.Loop, pulse, origin, cell);
    }

    // The sidebar: counts, the latest move up close, and a key.
    var left = bounds.Right - SidebarWidth - CanvasMargin;
    var y = (float)bounds.Top + CanvasMargin;
    using var text = new SolidBrush(Theme.Text);
    using var muted = new SolidBrush(Theme.MutedText);
    var heading = pulse >= 0 ? $"One loop of {board.Loop.Length:N0} cells"
        : part == 1 ? "Part 1: deducing pipes"
        : "Part 2: completing the loop";
    graphics.DrawString(heading, Theme.Heading, text, left, y);
    y += 28;
    var counts = CountCells(board);
    var part2Moves = board.Moves.Take(done).Skip(board.Part1Moves).ToArray();
    var part2Pipes = part2Moves.Count(move => move.FindsPipe);
    var part1Pipes = Math.Min(done, board.Part1Moves);
    var rows = new List<(string Label, int Value)>
    {
        ("Pipes given", counts.Given),
        ("Part 1 pipes", part1Pipes),
        ("Part 2 pipes", part2Pipes),
        ("Cells unknown", counts.Part1 + counts.Part2 + counts.Unknown - part1Pipes - part2Pipes),
        ("Blocks", counts.Blocks),
        ("Closed by the loop rule", part2Moves.Count(move => move.Reason == Reason.LoopRule)),
        ("Guesses", part2Moves.Count(move => move.Reason is Reason.Guess or Reason.Refuted)),
    };
    foreach (var (label, value) in rows)
    {
        graphics.DrawString(label, Theme.Body, muted, left, y);
        var number = value.ToString("N0");
        var width = graphics.MeasureString(number, Theme.Body).Width;
        graphics.DrawString(number, Theme.Body, text, left + SidebarWidth - width, y);
        y += 20;
    }
    y += 14;

    if (done > 0)
    {
        var latest = board.Moves[done - 1];
        var latestColour = done > board.Part1Moves ? Theme.Part2 : Theme.Part1;
        graphics.DrawString("Latest move", Theme.Heading, text, left, y);
        y += 26;
        var zoomRows = ZoomRange(latest.Row, board.Rows);
        var zoomColumns = ZoomRange(latest.Column, board.Columns);
        var zoomOrigin = new PointF(left + (SidebarWidth - ZoomCells * ZoomCellSize) / 2, y);
        using (var surface = new SolidBrush(Theme.Surface))
        {
            graphics.FillRectangle(surface, zoomOrigin.X - 4, zoomOrigin.Y - 4,
                (zoomColumns.End - zoomColumns.Start) * ZoomCellSize + 8, (zoomRows.End - zoomRows.Start) * ZoomCellSize + 8);
        }
        DrawCells(graphics, data, done, part, dim, zoomOrigin, ZoomCellSize, zoomRows, zoomColumns, showClosed: true);
        using var outline = new Pen(latestColour, 2);
        foreach (var (row, column) in CellsOf(latest))
        {
            if (row >= zoomRows.Start && row < zoomRows.End && column >= zoomColumns.Start && column < zoomColumns.End)
            {
                graphics.DrawRectangle(outline,
                    zoomOrigin.X + (column - zoomColumns.Start) * ZoomCellSize,
                    zoomOrigin.Y + (row - zoomRows.Start) * ZoomCellSize, ZoomCellSize, ZoomCellSize);
            }
        }
        // Where the zoomed view is on the board.
        using var marker = new Pen(latestColour, 1);
        graphics.DrawRectangle(marker, origin.X + zoomColumns.Start * cell, origin.Y + zoomRows.Start * cell,
            (zoomColumns.End - zoomColumns.Start) * cell, (zoomRows.End - zoomRows.Start) * cell);
        y += ZoomCells * ZoomCellSize + 10;

        var where = $"Row {latest.Row}, column {latest.Column}";
        var side = latest.Decided.Length > 0 ? latest.Decided[0].ToString().ToLowerInvariant() : "";
        var (title, explanation) = latest.Reason switch
        {
            Reason.TwoJoined => ($"{where}: {latest.Pipe}", "Two sides joined, so the rest close"),
            Reason.TwoClosed => ($"{where}: {latest.Pipe}", "Two sides closed, so the rest join"),
            Reason.LoopRule => ($"{where}: {side} side closed",
                $"Joining these ends would close a loop of {latest.PieceSize:N0} cells early"),
            Reason.Guess => ($"{where}: {side} side joined", "Stuck, so guessed joined (it worked)"),
            _ => ($"{where}: {side} side closed", "Guessing joined led to a contradiction"),
        };
        graphics.DrawString(title, Theme.Body, text, left, y);
        y += 19;
        graphics.DrawString(explanation, Theme.Small, muted, new RectangleF(left, y, SidebarWidth, 34));
        y += 34;
        if (latest.FindsPipe)
        {
            var factor = 1L + latest.Row + (long)ColumnWeight * latest.Column;
            graphics.DrawString($"Scores {BaseScore(latest.Pipe)} × {factor:N0} = {BaseScore(latest.Pipe) * factor:N0}",
                Theme.Small, muted, left, y);
        }
        y += 24;
    }

    foreach (var (colour, label, isLine) in new[]
    {
        (Theme.MutedText, "Given pipe", true),
        (Theme.Part1, "Part 1 pipe", true),
        (Theme.Part2, "Part 2 pipe", true),
        (Blend(partColour, Theme.Surface, 0.55), "Known join, pipe not yet found", true),
        (Theme.Text, "Block", false),
        (Theme.Border, "Unknown cell", false),
    })
    {
        using var swatch = new SolidBrush(colour);
        if (isLine)
        {
            graphics.FillRectangle(swatch, left, y + 7, 18, 4);
        }
        else
        {
            graphics.FillRectangle(swatch, left + 3, y + 3, 12, 12);
        }
        graphics.DrawString(label, Theme.Small, muted, left + 26, y);
        y += 19;
    }
}

/// <summary>The cells a move is about: its cell, and for one boundary the cell across it.</summary>
static (int Row, int Column)[] CellsOf(Move move)
{
    if (move.FindsPipe)
    {
        return [(move.Row, move.Column)];
    }
    var (rowStep, columnStep) = Offset(move.Decided[0]);
    return [(move.Row, move.Column), (move.Row + rowStep, move.Column + columnStep)];
}

/// <summary>
/// Draws a pulse travelling round the loop: a dark trail through the cells' centres, fading
/// behind its head.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="loop">The loop's cells in order.</param>
/// <param name="pulse">How far round the head is, 0 to 1.</param>
/// <param name="origin">Where the board's first cell is.</param>
/// <param name="cell">The size of a cell.</param>
static void DrawPulse(Graphics graphics, (int Row, int Column)[] loop, double pulse, PointF origin, float cell)
{
    const int Pieces = 24;
    var head = (int)(pulse * loop.Length);
    var trail = Math.Max(Pieces, loop.Length / 8);
    var previous = graphics.SmoothingMode;
    graphics.SmoothingMode = SmoothingMode.AntiAlias;
    for (var piece = Pieces - 1; piece >= 0; piece--)
    {
        // Pieces nearer the head are drawn later, on top, and darker.
        var end = head - piece * trail / Pieces;
        var start = Math.Max(0, head - (piece + 1) * trail / Pieces);
        if (end <= 0 || end - start < 1)
        {
            continue;
        }
        var points = Enumerable.Range(start, end - start + 1)
            .Select(i => loop[Math.Min(i, loop.Length - 1) % loop.Length])
            .Select(c => new PointF(origin.X + (c.Column + 0.5f) * cell, origin.Y + (c.Row + 0.5f) * cell))
            .ToArray();
        using var pen = new Pen(Color.FromArgb((int)(230 * (1 - piece / (double)Pieces)), Theme.Text), Math.Max(1.5f, cell * 0.5f))
        {
            LineJoin = LineJoin.Round,
            StartCap = LineCap.Round,
            EndCap = LineCap.Round,
        };
        graphics.DrawLines(pen, points);
    }
    graphics.SmoothingMode = previous;
}

/// <summary>
/// Which rows (or columns) the zoomed view shows: <see cref="ZoomCells"/> centred on the
/// move where possible, kept inside the board.
/// </summary>
/// <param name="centre">The move's row (or column).</param>
/// <param name="size">The board's rows (or columns).</param>
/// <returns>The first row shown, and the row after the last.</returns>
static (int Start, int End) ZoomRange(int centre, int size)
{
    var start = Math.Clamp(centre - ZoomCells / 2, 0, Math.Max(0, size - ZoomCells));
    return (start, Math.Min(size, start + ZoomCells));
}

/// <summary>
/// Draws part of the board after some moves. Each joined side of a cell is a bar from the
/// cell's centre to that edge, so neighbouring pipes meet; batching the bars by colour keeps
/// the whole 140×140 board fast to draw.
/// </summary>
/// <param name="graphics">Where to draw.</param>
/// <param name="data">What to visualise.</param>
/// <param name="done">How many moves have been made.</param>
/// <param name="part">Which part is showing, for the colour of stubs.</param>
/// <param name="dim">How far unknown cells have darkened, 0 to 1.</param>
/// <param name="origin">Where the first row and column's cell goes.</param>
/// <param name="cell">The size of a cell.</param>
/// <param name="rows">The rows to draw: the first, and the one after the last.</param>
/// <param name="columns">The columns to draw.</param>
/// <param name="showClosed">Whether to mark closed boundaries (for the zoomed view).</param>
static void DrawCells(Graphics graphics, VisualisationData data, int done, int part, double dim, PointF origin, float cell,
    (int Start, int End) rows, (int Start, int End) columns, bool showClosed)
{
    var board = data.Board;
    var blocks = new List<RectangleF>();
    var unknown = new List<RectangleF>();
    var given = new List<RectangleF>();
    var part1 = new List<RectangleF>();
    var part2 = new List<RectangleF>();
    var stubs = new List<RectangleF>();
    var closed = new List<RectangleF>();
    var thickness = Math.Max(1, cell * 0.3f);
    var halfLength = cell / 2 + thickness / 2;
    var stubLength = cell * 0.3f;

    for (var row = rows.Start; row < rows.End; row++)
    {
        for (var column = columns.Start; column < columns.End; column++)
        {
            var x = origin.X + (column - columns.Start) * cell;
            var y = origin.Y + (row - rows.Start) * cell;
            var centreX = x + cell / 2;
            var centreY = y + cell / 2;
            if (board.Given[row][column] == BlockCell)
            {
                blocks.Add(new RectangleF(x, y, cell, cell));
                continue;
            }
            var isGiven = board.Given[row][column] != UnknownCell;
            var deducedAt = data.DeducedAt[row, column];
            var isFound = !isGiven && deducedAt < done;
            if (!isGiven && !isFound)
            {
                unknown.Add(RectangleF.Inflate(new RectangleF(x, y, cell, cell), -cell * 0.08f, -cell * 0.08f));
            }
            var pipes = isGiven ? given : deducedAt < board.Part1Moves ? part1 : part2;
            foreach (var side in Sides.All)
            {
                var boundary = board.Boundaries.At(row, column, side);
                if (boundary.DecidedAt >= done)
                {
                    continue;
                }
                if (boundary.Join == Join.Closed)
                {
                    if (showClosed)
                    {
                        var length = cell * 0.6f;
                        closed.Add(side switch
                        {
                            Side.Up => new RectangleF(centreX - length / 2, y, length, 2),
                            Side.Down => new RectangleF(centreX - length / 2, y + cell - 2, length, 2),
                            Side.Left => new RectangleF(x, centreY - length / 2, 2, length),
                            _ => new RectangleF(x + cell - 2, centreY - length / 2, 2, length),
                        });
                    }
                    continue;
                }
                if (isGiven || isFound)
                {
                    // A bar from the centre to the edge.
                    pipes.Add(side switch
                    {
                        Side.Up => new RectangleF(centreX - thickness / 2, y, thickness, halfLength),
                        Side.Down => new RectangleF(centreX - thickness / 2, centreY - thickness / 2, thickness, halfLength),
                        Side.Left => new RectangleF(x, centreY - thickness / 2, halfLength, thickness),
                        _ => new RectangleF(centreX - thickness / 2, centreY - thickness / 2, halfLength, thickness),
                    });
                }
                else
                {
                    // A stub in from the edge: this cell joins there, but its pipe isn't known.
                    stubs.Add(side switch
                    {
                        Side.Up => new RectangleF(centreX - thickness / 2, y, thickness, stubLength),
                        Side.Down => new RectangleF(centreX - thickness / 2, y + cell - stubLength, thickness, stubLength),
                        Side.Left => new RectangleF(x, centreY - thickness / 2, stubLength, thickness),
                        _ => new RectangleF(x + cell - stubLength, centreY - thickness / 2, stubLength, thickness),
                    });
                }
            }
        }
    }

    foreach (var (rectangles, colour) in new[]
    {
        (unknown, Blend(Theme.Border, Theme.Neutral, dim)),
        (blocks, Theme.Text),
        (closed, Theme.Neutral),
        (stubs, Blend(part == 1 ? Theme.Part1 : Theme.Part2, Theme.Surface, 0.55)),
        (given, Theme.MutedText),
        (part1, Theme.Part1),
        (part2, Theme.Part2),
    })
    {
        if (rectangles.Count > 0)
        {
            using var brush = new SolidBrush(colour);
            graphics.FillRectangles(brush, [.. rectangles]);
        }
    }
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

/// <summary>The four sides of a cell, clockwise from the top.</summary>
enum Side { Up, Right, Down, Left }

/// <summary>The four sides in order, to loop over.</summary>
static class Sides
{
    public static readonly Side[] All = [Side.Up, Side.Right, Side.Down, Side.Left];
}

/// <summary>What's known about the boundary between two neighbouring cells.</summary>
enum Join : byte { Unknown, Joined, Closed }

/// <summary>What's known about one boundary, and when it was decided.</summary>
/// <param name="Join">Whether the cells on either side join across it.</param>
/// <param name="DecidedAt">
/// The move that decided it: <see cref="Given"/> if the board as given did, or
/// <see cref="int.MaxValue"/> while it's unknown.
/// </param>
readonly record struct Boundary(Join Join, int DecidedAt)
{
    /// <summary>The <see cref="DecidedAt"/> of a boundary the board as given decides.</summary>
    public const int Given = -1;
}

/// <summary>Every boundary on a board: between cells, and along the grid's edges.</summary>
class Boundaries
{
    // Above each cell (one more row, for the bottom edge), and left of each cell (one more
    // column, for the right edge).
    readonly Boundary[,] _above;
    readonly Boundary[,] _left;

    /// <summary>Creates a board's boundaries, all unknown.</summary>
    /// <param name="rows">The board's rows.</param>
    /// <param name="columns">The board's columns.</param>
    public Boundaries(int rows, int columns)
    {
        _above = new Boundary[rows + 1, columns];
        _left = new Boundary[rows, columns + 1];
        foreach (var boundaries in new[] { _above, _left })
        {
            for (var i = 0; i < boundaries.GetLength(0); i++)
            {
                for (var j = 0; j < boundaries.GetLength(1); j++)
                {
                    boundaries[i, j] = new Boundary(Join.Unknown, int.MaxValue);
                }
            }
        }
    }

    Boundaries(Boundary[,] above, Boundary[,] left) => (_above, _left) = (above, left);

    /// <summary>A copy, to change without changing this one.</summary>
    public Boundaries Clone() => new((Boundary[,])_above.Clone(), (Boundary[,])_left.Clone());

    /// <summary>The boundary on one side of a cell, shared with the neighbour on that side.</summary>
    /// <param name="row">The cell's row.</param>
    /// <param name="column">The cell's column.</param>
    /// <param name="side">Which side.</param>
    /// <returns>The boundary, to read or set.</returns>
    public ref Boundary At(int row, int column, Side side)
    {
        switch (side)
        {
            case Side.Up: return ref _above[row, column];
            case Side.Down: return ref _above[row + 1, column];
            case Side.Left: return ref _left[row, column];
            default: return ref _left[row, column + 1];
        }
    }
}

/// <summary>
/// A board while it's being solved, copied for each guess in part 2.
/// </summary>
/// <param name="boundaries">What's known about each boundary.</param>
/// <param name="cells">Each cell's pipe, or unknown.</param>
/// <param name="moves">The moves so far: shared by copies, and cut back when a guess fails.</param>
class LoopState(Boundaries boundaries, char[][] cells, List<Move> moves)
{
    /// <summary>What's known about each boundary.</summary>
    public Boundaries Boundaries { get; } = boundaries;

    /// <summary>Each cell's pipe, or unknown.</summary>
    public char[][] Cells { get; } = cells;

    /// <summary>The moves so far.</summary>
    public List<Move> Moves { get; } = moves;

    /// <summary>Cells to check, by index (row × columns + column).</summary>
    public Queue<int> Pending { get; } = new();

    /// <summary>Pieces' ends to check with the loop rule.</summary>
    public Queue<(int First, int Second)> LoopChecks { get; } = new();

    /// <summary>
    /// For each cell that ends a piece of joined cells, the piece's other end; null until part 2
    /// starts tracking pieces.
    /// </summary>
    public int[]? OtherEnd { get; set; }

    /// <summary>For each cell that ends a piece, how many cells the piece has.</summary>
    public int[]? PieceSize { get; set; }

    /// <summary>How many cells the loop must take in: every cell that isn't a block.</summary>
    public int LoopCells { get; set; }

    /// <summary>The board's columns.</summary>
    public int Columns => Cells[0].Length;

    /// <summary>A cell's index.</summary>
    public int IndexOf(int row, int column) => row * Columns + column;

    /// <summary>The cell with an index.</summary>
    public (int Row, int Column) CellAt(int index) => (index / Columns, index % Columns);

    /// <summary>A copy to try a guess on, sharing the list of moves. Only copied with nothing queued.</summary>
    public LoopState Clone() => new(Boundaries.Clone(), [.. Cells.Select(row => row.ToArray())], Moves)
    {
        OtherEnd = OtherEnd?.ToArray(),
        PieceSize = PieceSize?.ToArray(),
        LoopCells = LoopCells,
    };
}

/// <summary>What part 2's search found.</summary>
class SearchLog
{
    /// <summary>How many guesses the search made, kept or not.</summary>
    public int Guesses { get; set; }

    /// <summary>The first solution found.</summary>
    public LoopState? Solution { get; set; }

    /// <summary>The moves that led to the first solution, from the start of part 1.</summary>
    public Move[]? Moves { get; set; }
}

/// <summary>Why a move was made.</summary>
enum Reason
{
    /// <summary>Two sides were joined, so the rest closed.</summary>
    TwoJoined,

    /// <summary>Two sides were closed, so the rest joined.</summary>
    TwoClosed,

    /// <summary>Joining would close a loop early, so the boundary closed.</summary>
    LoopRule,

    /// <summary>The rules ran out, so the boundary was guessed joined (and it worked).</summary>
    Guess,

    /// <summary>Guessing the boundary joined led to a contradiction, so it closed.</summary>
    Refuted,
}

/// <summary>One step of solving the board.</summary>
/// <param name="Reason">Why it was made.</param>
/// <param name="Row">The cell's row.</param>
/// <param name="Column">The cell's column.</param>
/// <param name="Decided">The sides of the cell it decided.</param>
/// <param name="Pipe">The cell's pipe, if the move found it.</param>
/// <param name="PieceSize">For the loop rule, how many cells the loop would have had.</param>
record Move(Reason Reason, int Row, int Column, Side[] Decided, char Pipe, int PieceSize = 0)
{
    /// <summary>Whether the move found a cell's pipe (the others decide one boundary).</summary>
    public bool FindsPipe => Reason is Reason.TwoJoined or Reason.TwoClosed;
}

/// <summary>A board as given and as solved.</summary>
/// <param name="Given">The board as given.</param>
/// <param name="Part1">The board once the cell rules run out.</param>
/// <param name="Completed">The board as one closed loop, or null if none fits.</param>
/// <param name="Boundaries">Every boundary at the end, with the move that decided it.</param>
/// <param name="Moves">Part 1's moves, then those on the way to the loop.</param>
/// <param name="Part1Moves">How many of the moves are part 1's.</param>
/// <param name="Solutions">How many loops fit: 0, 1, or 2 for two or more.</param>
/// <param name="Guesses">How many guesses part 2's search made, kept or not.</param>
/// <param name="Loop">The loop's cells in order round it (empty if none fits).</param>
record Board(
    char[][] Given,
    char[][] Part1,
    char[][]? Completed,
    Boundaries Boundaries,
    Move[] Moves,
    int Part1Moves,
    int Solutions,
    int Guesses,
    (int Row, int Column)[] Loop)
{
    /// <summary>The board's rows.</summary>
    public int Rows => Given.Length;

    /// <summary>The board's columns.</summary>
    public int Columns => Given[0].Length;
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
/// <param name="Board">The board, as given and as solved.</param>
/// <param name="ScoreAfter">The board's score after each number of moves, from none to all.</param>
record VisualisationData(Board Board, long[] ScoreAfter)
{
    /// <summary>
    /// For each cell, the move that found its pipe: <see cref="int.MaxValue"/> for a cell that's
    /// given, a block, or never found.
    /// </summary>
    public int[,] DeducedAt => field ??= FindDeducedAt();

    int[,] FindDeducedAt()
    {
        var deducedAt = new int[Board.Rows, Board.Columns];
        for (var row = 0; row < Board.Rows; row++)
        {
            for (var column = 0; column < Board.Columns; column++)
            {
                deducedAt[row, column] = int.MaxValue;
            }
        }
        for (var i = 0; i < Board.Moves.Length; i++)
        {
            if (Board.Moves[i].FindsPipe)
            {
                deducedAt[Board.Moves[i].Row, Board.Moves[i].Column] = i;
            }
        }
        return deducedAt;
    }
}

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
