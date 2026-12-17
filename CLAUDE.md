# Advent of Code 2026 - Project Context

## Project Overview

This repository contains C# solutions for Advent of Code 2026 challenges, on .NET 11. Each
day's challenge is organized in its own directory with a standalone single-file C# app.

## File Organization Pattern

- **Each day**: Separate directory named `dayN/` where N is the day number
- **Solution file**: `solution.cs` - a .NET file-based app (no `.csproj`), executable, with
  shebang `#!/usr/bin/env dotnet`
- **Template**: `template/solution.cs` - start a new day with `cp -r template dayN`
- **Input files**: `input` and `input.test` files are gitignored (per `.gitignore`); Advent of
  Code asks that inputs aren't shared
- **Running**: from the day's directory, `dotnet run solution.cs [filename] [--debug]` (or
  `./solution.cs [filename] [--debug]`); the filename defaults to `input`
- **Viewing in Windows**: the user views every result in a Windows window. From the repository
  root, `./winbuild.sh N` builds `dayN/publish/dayN.exe` (self-contained, ~55 MB) with the
  day's input files copied beside it; `publish/` is gitignored. Rebuild after changing a
  solution. The window can't be run or seen from WSL: only compile it, and ask the user to
  check how it looks
- **Shared build settings**: `Directory.Build.props` applies to every solution: optimised
  builds (file-based apps otherwise build in Debug, which matters for the time limit),
  nullable reference types on, warnings as errors. `global.json` pins the .NET 11 SDK.

## Code Conventions

### Structure
Each solution is self-contained in a single `solution.cs` file with no shared code between
days. The same file builds two ways: as a console app (`dotnet run`, the default, and how
solutions are tested) and, via `winbuild.sh`, as a Windows Forms app. The Windows build
defines `WINDOWS`, so window-only code goes in `#if WINDOWS` blocks and console-only code in
`#if !WINDOWS` (a function used by only one mode must be in that mode's block, or the other
build fails with an unused-function error). Standard structure (as in `template/solution.cs`):
- Top-level statements orchestrate: parse arguments → in the console, `Solve` then print the
  visualisation and `Part 1: ...` / `Part 2: ...`; in Windows, `ResultWindow.Run`
- `const string Title` (e.g. `"Day 1"`), shown in the window's title bar and header
- Argument handling supports a custom input file and a `--debug` flag
- `Solve(filename, debug)` parses the input and solves both parts, returning a `Result`: two
  `Answer`s (the value as submitted, plus an optional short detail such as `617 × 107 × 551`)
  and the day's `VisualisationData`
- Input parsing function
- Core algorithm functions for Part 1 and Part 2, as `static` local functions
- The day's visualisation, in both modes: `PrintVisualisation` (console text, printed before
  the answers) and `AnimationSteps` / `MeasureVisualisation` / `DrawVisualisation` (the
  window's visualisation area, drawn with GDI+ in 96-DPI pixels using `Theme`'s colours and
  fonts; highlight what each part's answer comes from in `Theme.Part1` / `Theme.Part2`).
  `AnimationSteps` returning 0 makes a still picture (day 1); more makes the window animate
  `DrawVisualisation`'s `step` from 0 to it (fractional between steps), with a player bar for
  play/pause, restart, speed (1–500 steps/s, default 100) and seeking (days 1 and 2).
  While it plays, the answer cards show `AnswersAt(data, step)`: the answers from the input
  processed so far, greyed, marked "so far" and not copyable; the final answers appear only
  at the last step (the user asked for this). Day 1 computes them with its own solving
  functions on the numbers counted so far; day 2 uses each walk's running total
  `MeasureVisualisation` gets the visible size and the step: return more height to scroll,
  or the visible height to fit the window. It's re-measured every frame, so the layout can
  change with the step (day 1 fits its race to the window, then scrolls the full chart)
- Types for parsed data (`record`s, `record struct`s or `enum`s) and `Result`, `Answer` and
  `VisualisationData` declared after the top-level statements
- Don't name a day's types after Windows Forms types (`Button`, `Label`, `Panel`, `Timer`,
  `Control`, …): the window code uses them unqualified, so the Windows build breaks (day 5's
  calculator buttons are `CalculatorKey` for this reason)
- Last, the window code (`Theme`, `ResultWindow`, `AnswerCard`, `VisualisationCanvas`) in
  one `#if WINDOWS` block. It's identical every day: copy it from the template unchanged, and
  if it needs fixing, fix the template and copy it to the days

Additional requirements:
- Solutions should complete in under 4 seconds (excluding the first build)
- All solutions run both Part 1 and Part 2, displaying results together as `Part 1: ...` and
  `Part 2: ...`
- Refactor working solutions to improve maintainability (extract common logic, eliminate
  duplication, improve naming)

### Style
- Modern C# (the language version .NET 11 defaults to); explicit types on function
  signatures, `var` where the type is obvious
- `long` (or `BigInteger` / `Int128` when needed) for answers and anything that can grow
- XML doc comments (`/// <summary>`, `<param>`, `<returns>`) explaining parameters and returns
- Meaningful variable names and constants (e.g. `const int DialSize = 100;`)
- Comprehensive comments for non-obvious logic
- Prefer the standard library (LINQ, `PriorityQueue`, `HashSet`, `Dictionary`, spans) over
  NuGet packages; if a package is truly needed, add it with a `#:package` directive

### Day-Specific Notes

Add a section per day once it's solved: the problem, the approach for each part, its
complexity, and anything that didn't work.

#### Day 1
- **Problem**: one integer per line. Part 1: the product of the three most common numbers.
  Part 2: the product of the three least common. The puzzle guarantees no ties at either
  boundary, so there's no tie handling.
- **Approach**: `CountBy` the numbers, then sort by count descending and by value ascending
  (to fix the order of equal counts). Part 1 takes the first three entries, Part 2 the last
  three; both go through `MultiplyValues`, whose detail is the multiplication. The
  visualisation is a horizontal bar chart of all the frequencies, most common first (the
  user asked for this). In the console, text bars. In the window, an animated "bar chart
  race" of the counting, one input number per step: a leaderboard of the most common so far
  (top 3 in Part 1's colour) and a panel of the 5 least common (last 3 in Part 2's), with
  rows gliding between their rankings before and after each number (both ranked with
  `CountFrequencies`, so ties match the solution), the counted row flashing "+1", and a
  ticker of the input. When finished, it becomes the full 500-row chart with each part's
  three numbers highlighted.
- **Complexity**: O(n + k log k) time, O(k) space, for n numbers and k distinct values.

#### Day 2
- **Problem**: a track `roygbv` repeats forever; start on `r`. The input is one line, a
  program of those letters; each letter is the next stop, reached by hopping forward. Every
  stop moves: a stop on the current letter is a full lap of 6 hops, never 0. Part 1: total
  hops for the program as given. Part 2: the most hops any rearrangement of its letters takes.
- **Part 1**: `WalkProgram` records each stop's hops, `(to - from + 5) mod 6 + 1` (always
  1–6), and they're summed.
- **Part 2**: each stop costs 6 minus how far the next letter is *behind* the current one,
  so the total is 6 × stops minus the backward steps. Grouping each letter's copies (0
  backward) and visiting the groups backwards from `r` (r, v, b, g, y, o) makes the backward
  steps total only the distance back to the furthest letter present, which any arrangement
  must cover: the answer is 6n − that distance. `BestArrangement` builds that order and it
  is walked with `WalkProgram`. The hop histogram alone can't give Part 2 (`og` and `yg`
  share one but score 7 and 8): it depends on which letters are present. The rule was
  checked by brute force against every arrangement of all programs up to 5 letters.
- **Visualisation**: in the console, a hop-size histogram with two bars per size: the given
  order (Part 1) and the best arrangement (Part 2), which is almost all 6s. In the window, an
  animated race (the user asked for something fun and animated): two rainbow rings, one per
  walk, with a runner hopping one stop per step (eased, bouncing, with a fading trail; the
  landed segment lights up), a scoreboard of hops/laps/stops for each, and a strip of each
  program's stops sliding past. Distance along a ring is in hops, so a runner's angle is just
  its running total × 60°.
- **Complexity**: O(n) time and space for n letters.

#### Day 3
- **Problem**: a map of trees (`#`) and empty space (`.`), 141×141. Count squares with a tree
  at each of their four corners; nothing between the corners matters. A side is the steps
  between corners, so 1 is a 2×2 block. Part 1: straight squares only. Part 2: tilted ones
  too, at any angle with corners on trees. Examples: a full 5×5 map has 30 (Part 1) and 50
  (Part 2); a full 7×7 has 91 and 196, i.e. Σ (n − s)² × s for Part 2.
- **Approach**: one search for both parts. Every pair of trees p → q, in reading order, is
  tried as an edge; a quarter turn of the edge (down, across) → (across, −down) gives the
  other two corners. Of a square's four edges going round, exactly one has across > 0 and
  down ≥ 0, so only those pairs count and each square is found once, with p its top corner.
  Straight squares are the down = 0 ones: Part 1 counts those, Part 2 counts all. Part 1
  first tried each tree as a top-left corner with every side, which this replaced. Both
  answers were checked against a brute-force count of distinct corner sets.
- **Visualisation**: the console charts squares by tilt (straight, then 10° bands). The
  window scans the map a row per step, outlining each square as the scan passes its top
  corner (straight in Part 1's colour, tilted in Part 2's), bold then faded, so ~1,600 build
  up a pattern; faded ones are drawn without smoothing to keep it fast. The sidebar counts
  them, split by kind and tilt.
- **Complexity**: O(T²) time for T trees (~1.1 million pairs here), O(N²) space for the map.

#### Day 4
- **Problem**: each line is letters and `?` wildcards (4,010 lines of 2–8 characters). A
  line's shortest repeating unit is the smallest size p such that the line could be a prefix
  of that unit repeated: a wildcard matches anything, and the last repeat may stop partway.
  Part 1: add up every line's unit size (example: 3+2+5+4+1+1 = 16). Part 2: the unit size
  of the whole input joined into one line, line breaks stripped (20,000 characters here).
- **Approach**: `FoldLine` lays a line against a unit of size p (character i on spot
  i mod p); each letter pins its spot, and two different letters on one spot clash.
  `ShortestUnit` tries p = 1, 2, … until no clash, which always happens by p = length. The
  solver stops each try at its first clash (`stopAtClash`), so Part 2's ~1,900 tries over
  20,000 characters stay instant; the window needs every clash, so it folds in full.
- **Visualisation**: the console lists the first lines with their units, charts lines by
  unit size, and previews the whole input's unit. The window has two phases: Part 1, a line
  per step, folding it into rows of each size tried (clash columns red, the unit that works
  outlined); then Part 2, a size per step on the whole input, with a unit strip (red at
  clashes) over the fold drawn as a pixel-per-character picture, noise until the right size
  turns it into clean colour columns. Part 2's card shows "—" with the size being tried.
- **Complexity**: O(L × p) worst case for a line of length L with unit size p; in practice
  far less, as most sizes clash within a few characters. O(L) space.

#### Day 5
- **Problem**: a calculator register starts at 0, with one line of buttons: a digit appends
  itself (0 becomes the digit), `*n` multiplies, `/n` divides rounding down, `a->b` replaces
  every digit a with b, `oct` writes the number in octal and reads it back as decimal, `bksp`
  drops the last digit. Part 1: the sum of every distinct number reachable with up to 3
  presses, 0 included (example: 22 numbers, 4268). Part 2: unlimited presses, but a press
  that would take the register past 4 digits is ignored (example: 8,040 numbers, 35,332,647).
- **Approach**: each button is parsed into a `Func<long, long>`. `ExploreNumbers` is a
  breadth-first search over register values, keeping each number's first (shortest) press
  sequence; a number reached again isn't expanded again. Part 1 stops after 3 rounds;
  Part 2 skips results over 9999 and runs until a round finds nothing new.
- **Visualisation**: the console lists Part 1's numbers (with `--debug`, each with its
  shortest sequence, as the puzzle lists them) and charts Part 2's by presses needed. The
  window has two phases: a calculator replaying all 820 press sequences of up to 3 presses
  (keys lighting up, display following the register) beside a slot per reachable number
  that fills as each is first reached; then a 100×100 grid of 0–9999, each number lighting
  up as Part 2's search reaches it, coloured by presses needed.
- **Complexity**: Part 1 at most B + B² + B³ presses for B buttons; Part 2 O(V × B) for the
  V ≤ 10,000 register values. Both instant.

#### Day 6
- **Problem**: IDs laid out in a rectangular grid; each line is an ID, a dash and the IDs
  next to it (`5-7,6,2`). Each pair of neighbours is listed once, from either side, so some
  IDs never start a line. Part 1: the ID in the middle of the grid (example: 6). Part 2: the
  puzzle gives three lights coordinates (first, second); placed on them, where is ID 2026?
  (Example: 1 at 11,20, 2 at 10,22, 3 at 12,20 put ID 7 at 12,22.) The input is 41×41: 1,681
  IDs numbered 1–2026 with gaps, 3,280 links, 1,560 lines.
- **Part 1**: `BuildGrid` rebuilds the grid from the links. A corner has 2 neighbours; put
  corner A top left and its nearest other corner B top right (they share the shorter side, so
  A–B steps = width − 1). Breadth-first searches give each ID's steps from A (r + c) and from B
  (r + width − 1 − c), which solve for row and column. The result is validated (every square
  filled once, every link between side-by-side squares, the right number of links). The
  layout is only known up to rotation and reflection, but the middle isn't affected. Checked
  against a brute-force graph centre (the ID with the smallest maximum distance).
- **Part 2**: the anchors aren't in the input, so `Placements` holds the real input's and the
  example's, with the ID each asks for; `PlaceGrid` uses the first that fits. It tries the 8
  ways to turn or mirror the rebuilt grid (`Orientation`), each shifted to put the first
  anchor on its coordinates, and keeps the one that puts all three on theirs (three anchors
  not in a line allow only one). The real grid is flipped left to right: first = row + 20,
  second = 66 − column. Checked by placing the corners by their distances to the anchors and
  2026 by its distances to the corners. In the user's example drawing, the first coordinate
  counts down the rows and the second across, so the grid is displayed that way.
- **Visualisation**: the console draws the grid placed on the coordinates with box-drawing
  lines and the coordinates along the edges: the 9×9 around the middle, then around the
  sought ID, each boxed (the whole grid with `--debug`). The window rearranges a map as each
  line is read (the user asked for this): `SpringLayout` simulates links as springs, a
  short-range push between IDs, a weak pull to the centre, and the main ingredient, a pull
  for every ID to sit as many units from each of 32 landmark IDs as it is steps along the
  links read so far. Every frame is precomputed (~21 MB) so seeking works; then the exact
  grid, mirrored or not and turned to best fit the last frame (Procrustes), is eased into
  and the middle lights up. Then the grid flips and turns onto the coordinates (found by
  trying the 8 ways on three corners, `TurnOntoCoordinates`), the coordinates appear down the
  left and along the top, the anchors are ringed, and the sought ID lights up in Part 2's
  colour. Links are grey at rest, red when stretched, green when new.
- **What didn't work**: springs plus an all-pairs push (Barnes–Hut) left the sheet folded
  over itself, as merging pieces join in opposite orientations; the landmark distances
  unfold it. A short-range push with a weak landmark pull crumpled; fewer rounds per line, or
  16 landmarks, left folds; bigger moves per round made the grid jitter. The simulation takes
  ~1.5 s when the window loads; .NET's tiered compilation added a third to that, so its hot
  methods are marked `AggressiveOptimization`.
- **Complexity**: Part 1 O(V + E) for V IDs and E links. The window's simulation is
  O(lines × rounds × V × (landmarks + nearby IDs)).

#### Day 7
- **Problem**: each line defines a location: `X is at x,y`, `X is +dx,-dy from Y`, or `X is
  between P and Q` (halfway). Part 1: the coordinates of SHOVEL (example: 10185,13797). Part
  2: the coordinates of X (not in the example). The real input has 797 lines defining 608
  locations: 183 have two or three definitions, 285 more names are mentioned but never
  defined, there's one loop (QBRVWB → HTKTV → SJFJFM), and some locations are at halves.
- **Approach**: `Locator`, a depth-first search with memory (the user's idea), run once per
  part. Each line is an equation (subject − definition = 0) that can be solved for any
  location on it. To locate a location, try each line that mentions it, its own definitions
  first, then lines that use it (read backwards: Y = X − d, P = 2M − Q), locating the line's
  other locations first (tracing back), then solving it (working forwards). A location that
  can't be located yet (never defined, or looping back) is carried as an unknown: values are
  `Linear`, a constant plus exact `Fraction` multiples of unknowns, and a line relating only
  unknowns is solved for one of them and substituted everywhere (Gaussian elimination a line
  at a time), so unknowns cancel. A location is found when its value has no unknowns; the
  search stops when the sought one is.
- **Part 1**: SHOVEL's first definitions always work, so its search is plain: 151 locations
  traced and located, no unknowns.
- **Part 2**: X's only line is `X is +108,-361 from BFD`, and BFD is never defined. Reading
  lines backwards alone doesn't reach it (a both-ways fixed point locates 339 locations, not
  X); it needs cancellation, e.g. WMPV is between NPTW and HNWMTF and also between PGDNWP and
  HNWMTF, so PGDNWP = NPTW whatever the undefined HNWMTF is. The search traces 732 locations
  and carries 414 as unknowns before X is found. Checked against a Python exact elimination
  over every line at once (same X and SHOVEL, same 625 locations determined).
- **Consistency**: `LocateEverything` locates every location and then solves every line
  (`EquateEverything`); a line contradicting the others stops it. None do.
- **Visualisation**: the console prints each part's derivation tree back to fixed locations
  (with `--debug`, every unknown solved, with its line); X's tree stops at unknowns that
  cancel, so it doesn't show where X's value comes from. The window replays SHOVEL's search,
  then X's, a step per step (about 450 and 4,200 steps): on the left, the stack of locations
  being traced back with the line each is trying (unknowns purple, located green); on the
  right, a map where each location arrives as it's worked out (dots moving in from the
  located locations on its line, or a ring closing on a fixed or pinned one), over grey dots
  for every location that can be located. After each search, everything it located lights up
  in its part's colour, and its location is ringed.
- **Complexity**: each location is traced at most once and each line tried at most once per
  location on it; each solved unknown is substituted into every earlier one, so O(n²) for n
  locations in the worst case. Instant here.

#### Day 8
- **Problem**: a seed string grows a pass at a time: pass n (from 1) appends the n letters
  starting at index n − 1 (from 0), reversed, taken before the pass adds anything. Part 1:
  the password, `Password length` letters from `Password start` (counting from 1) once the
  string is long enough. Example: seed `abcde`, start 60, length 8 gives `dceacbed` (the
  string overshoots to 71 letters, which doesn't matter). Part 2: the same, with the start
  100,000,000,000,000 further on (`Part2StartOffset`). Real input: an 8-letter seed, start
  1345, length 16: 52 passes for Part 1, 14,142,136 passes (10¹⁴ letters) for Part 2.
- **Approach**: rather than grow the string, `FindPassword` traces each letter back, for
  both parts. Pass n's letters start at B(n) = seed length + n(n − 1)/2, so `PassOf` finds an
  index's pass with a square root (nudged to be exact) and its offset k; the letter is a copy
  of index 2n − 2 − k, which is always earlier (about √(8 × index)), so `TraceBack` reaches
  the seed in a few hops: 6 or 7 for Part 2, 6 for position 10¹⁸. A seed of 1 letter can't
  grow (pass 2 would need index 2), so it's rejected. A password whose string is at most a
  million letters is checked against `Grow`, which builds it directly (Part 1's is); the
  shortcut was also checked against growth for every position up to 20,000 with six seeds,
  and Part 2 against a Python version using exact integer square roots.
- **Visualisation**: the console prints Part 1's grown string as a triangle, the seed then a
  row per pass, with the password in capitals, then each part's letter traces (positions
  from 1). The window draws the triangle: first it grows a pass per 4 steps, each pass's
  letters flying in reversed from the slice they copy (outlined in green); then each Part 1
  letter hops back along its trace to the seed (the slice each hop's pass copies outlined)
  and drops into a password strip. Part 2's positions are far beyond the triangle, so a
  log-scale tower beside it runs from the triangle's end to 10¹⁴: each Part 2 letter falls
  down it hop by hop (labelled with its position), then continues inside the triangle to the
  seed, in Part 2's colour, and drops into a second strip.
- **Complexity**: O(length × log log start) time, O(1) space apart from the answer; growing
  directly is O(start) time and space.

#### Day 9
- **Problem**: a grid of pipes (`|` up–down, `-` left–right, `F` right–down, `7` left–down, `L`
  up–right, `J` up–left), blocks (`#`) and unknown cells (`.`); the real input is 140×140 with
  13,222 unknown. Every cell that isn't a block joins exactly two of its sides, joins are shared
  with the neighbour across them, and nothing joins across the edge or into a block. A pipe
  scores its base (`|` 2, `-` 3, `F` 5, `7` 7, `L` 11, `J` 13) × (1 + row + 1000 × column),
  rows and columns from 0. Part 1: score the board once those rules force nothing more (a `.`
  may stay unknown). Part 2: the finished board is one closed loop through every non-block
  cell; complete it and score it. Examples: the 6×6 in `input.test2` scores 290,521 and
  662,985; the 10×10 in `input.test` scores 1,853,455 (nothing in it can be deduced).
- **Part 1**: each boundary between cells is joined, closed or unknown (`Boundaries`); edges
  and blocks close theirs, given pipes set all four. `Propagate` works through a queue of
  cells: two sides joined closes the rest, two closed joins the rest, and either way the
  pipe is known; each boundary decided requeues the cells on both sides.
- **Part 2**: the loop rule (the user had no idea where to start, so it was taught first): no
  loop may close before it takes in every cell. Joined cells form pieces with two loose ends;
  `Merge` keeps, at each end, the other end and the piece's size, and when a piece's ends are
  neighbours the boundary between them is closed (`ApplyLoopRule`). If the rules run out,
  `Search` guesses a boundary joined on a copy of the state (`LoopState.Clone`, moves shared and
  cut back) and closes it if that fails; it carries on after the first loop to see if there's a
  second. The real input needs no guesses (504 boundaries closed by the loop rule), so every
  move is forced and the loop is the only one. The search was tested on boards that need
  guesses: empty boards (several loops), and boards with no loop (an odd cell count, or two
  blocks on the same colour of a chessboard colouring, which a loop must alternate).
- **Visualisation**: the console prints the final board with given pipes in light lines, part
  1's in heavy and part 2's in double, and a score table by pipe. The window draws the board
  (pipes as bars from each cell's centre, batched with `FillRectangles` to stay fast):
  part 1's deductions in its colour, then a pause while unknown cells dim, then part 2's moves
  in its colour, each glowing; stubs show known joins of cells not yet found. A sidebar has
  counts, a zoomed 7×7 view of the latest move with closed sides marked and the rule behind
  it, and a key. At the end a dark pulse travels round the whole 19,020-cell loop.
- **Complexity**: O(R × C) for the rules: each boundary is decided once and requeues two
  cells. The search is exponential in the worst case, but needs no guesses here.

#### Day 10
- **Problem**: several maps (separated by blank lines) of floor `.` and walls `#`, each with
  robots `@` and as many targets `S`; moves are up, down, left or right (no diagonals: the
  example's totals rule them out), and each target takes one robot. Part 1: a map's number
  is the fewest steps its robots take in total; the answer is the product over the maps
  (example: 28 × 36 × 48 = 48,384). Part 2: every robot on a map hears the same instructions,
  a robot facing a wall stays put, and robots keep moving after reaching their target; a
  map's number is the fewest instructions that leave every robot on its target at once, and
  the answer is again the product (the example's first map, in `input.test2`, takes 21). The
  real input has 5 maps of 2–12 robots, each robot walled in with exactly one target it can
  reach.
- **Part 1**: a breadth-first search from each target (BFS, not Dijkstra: every step costs
  the same) gives its distance to every cell; `AssignTargets` gives each robot its own target
  for the fewest steps in total, with a table over the sets of targets taken (2^robots
  entries), and each route is followed back down the distances.
- **Part 2**: `FindSharedInstructions` is an A* search over all a map's robots' positions
  together, packed into one mixed-radix number. Its guide is the farthest any robot is from
  its target (an instruction lowers it by at most one), so the first time every robot is
  home is the fewest. Robots that see the same walls from the same place would be searched
  once, but none do here. The 12-robot map has about 15^12 positions; A* searches 24,633.
  Checked against a plain breadth-first search (the guide set to 0): the same counts, but
  ~150 million positions and 4½ minutes for that map.
- **Visualisation**: the console prints each map with its routes in box-drawing lines and
  their steps, then each map's part 2 instructions. The window stacks the maps: a flood
  spreads from the targets, shading floor by distance, then every robot walks its route with
  a trail in part 1's colour while each label adds up the steps; then the robots start again
  and follow their map's instructions together, a step each, with trails in part 2's colour
  and a nudge against walls, beside a scrolling strip of the instructions.
- **Complexity**: Part 1 O(T × cells + 2^R × R²) per map for T targets and R robots. Part 2
  is exponential in the robots in the worst case; in practice it's the positions A* reaches.

#### Day 11
- **Problem**: a program for one register, acc, starting at 2026: each line is `acc = acc + n`
  (a slide) or `acc = n - acc` (a mirror about n/2), optionally `if acc < n` or `if acc > n`,
  checked before the line runs (strict comparisons). The real input has 176 lines with values
  around 10¹³. Part 1: acc at the end (example: 3,545). Part 2: how many starting values end
  at 2026 (example: 40).
- **Part 1**: `Run` steps through the lines, recording acc before and after each.
- **Part 2**: running a line backwards, acc before it was the line undone (if its condition
  holds there) or unchanged (if its condition fails on the value after): 0, 1 or 2 values. Each
  start has one forward run, so no start is counted twice. Copying single values (the user's
  idea) doubles at nearly every conditional line and never finished; `RunBackwards` carries
  ranges instead: a range undone where the condition holds, and unchanged where it fails, with
  touching ranges merged. Back to line 65 nearly 2 billion values are still one range; it
  ends with 126,788 ranges. Checked by brute force on the example (every start in ±1,000,000)
  and, on the real input, by running every range's ends forwards (they reach 2026) and the
  values just outside them (they don't).
- **Visualisation**: the console prints the trace (each line, applied or not, acc after it),
  then part 2's ranges and values every 16 lines backwards, and the first and last start
  ranges. The window draws a chart of acc against the lines on a symmetric log scale
  (sign × log10(1 + |v| / c), c a decade below a typical small value; the user asked for a log
  scale as the 10¹³ spikes flattened everything, and a third of the values are negative).
  Part 1 runs forwards: each line's condition as a shaded threshold, its mirror point dashed,
  and acc moving along. Part 2 runs backwards from 2026: per line, an amber strip covering
  every value still possible, precomputed as runs of 1,200 bins up the chart.
- **Complexity**: Part 1 O(lines). Part 2 O(lines × ranges alive), exponential in the worst
  case; about 770,000 ranges over all lines here.

#### Day 12
- **Problem** (the user asked for the puzzle page to be read this time): rooms with
  one-character, case-sensitive names, each with a recursive diagram (a grid of room names)
  and a mundane one (walls `#` and floor `.`, an opening only in the middle of each side).
  Start from room T's grid, replace every room by its grid 8 times, then deploy every room as
  its mundane diagram. Part 1: the fewest steps (no diagonals) from any floor in the map's
  left column to any in its right column. Example: 5×5 rooms; 40 with no expansions,
  19,472,200 with all 8. Real input: 36 rooms of 19×19, a map 6.1 × 10¹² cells across. There's
  no part 2: its card shows "—".
- **Part 1**: a level-L block is a room's grid of level L − 1 blocks (level 0 is a deployed
  room). Every block is treated as having 4 doors, in the middles of its sides, with a 4×4
  table of door-to-door steps (`DoorTable`). At level 0 that's a breadth-first search over the
  floor (`MundaneTable`). Each level up is a Dijkstra over the room's grid of blocks × 4 doors
  (`StepsInside`): a block is crossed in its table's steps, and a door to the facing door next
  door is 1 step. The answer is level 9's T, west to east.
- **Why 4 doors is enough**: a level-1 block's off-middle edge rooms all have dead outer
  doors, so it's exact there. Higher up, bigger blocks do have working off-middle doors, but
  using them never gives a shorter route. Checked by `--verify`, which builds the actual map
  cell by cell and searches from the whole left column: the example at levels 1–4 (up to
  3,125 cells across), the real input at levels 1–2 (6,859 across, ~0.8 s). Both match.
- **Visualisation**: `FollowHalfway` follows the route down the levels, always into the
  block holding its halfway step, down to one room. The console prints the steps per level
  (×30.5 per level), the route through T's grid, that chain, and the bottom room with its
  walk. The window zooms out along the chain, from that room to the whole map. The route
  grows out from the block below towards both doors, then the view zooms out ×19 about a
  fixed point, until the block is one square of its parent's grid. Rooms are drawn as
  pictures: a pixel per inner room in its colour (golden-angle hues), or walls and floor at
  level 0. A ring marks the halfway step at every level, a fixed size once its cell is too
  small to see (the user asked for it to stay). The "so far" answer is the steps traced
  through the block on view. It was outlined
  as a zoom in, but zooming out lets the count grow to the answer at the end.
- **Complexity**: O(levels × rooms × 4 × N² log N) for N×N rooms: instant. The `--verify`
  search is O(cells) for the map it builds.

## Development Guidelines

### Outline Before Implementation

**CRITICAL WORKFLOW REQUIREMENT**: Always outline solutions, algorithms, and refactorings BEFORE implementing them.

#### For New Solutions:
1. **Describe the algorithm**: Explain the approach in plain language
2. **Provide examples**: Walk through how it works on sample data
3. **Analyze complexity**: State time and space complexity (Big O notation)
4. **Identify edge cases**: Note boundary conditions and special cases
5. **Wait for approval**: Do not write code until the outline is reviewed

#### For Refactoring:
1. **Identify improvements**: Explain what will be better (DRY, readability, performance, maintainability)
2. **Show scope**: List which functions/sections will be modified
3. **Describe changes**: Explain the specific refactoring techniques (extract function, rename, etc.)
4. **Note risks**: Mention any potential side effects or behavior changes
5. **Wait for approval**: Do not modify working code until the outline is reviewed

#### For Bug Fixes:
1. **Explain root cause**: Describe what's wrong and why
2. **Outline the fix**: Describe the solution approach
3. **Note side effects**: Mention any other code that might be affected

**Rationale**: Outlining ensures alignment on approach, enables early feedback, catches design issues before implementation, and respects the collaborative nature of problem-solving.

### Adding New Day Solutions

When adding new day solutions:

1. Create the new directory from the template: `cp -r template dayN`
2. Fill in `solution.cs` following the structure conventions above, including a
   visualisation of the day's data for both the console and the window
3. Test with `input.test` for example cases before running on `input` for actual puzzle input
4. Ensure solution completes in under 4 seconds
5. Build the Windows app with `./winbuild.sh N`, so the user can view it
6. Refactor if needed to improve maintainability
7. Add the day's notes to "Day-Specific Notes" above

## Environment Notes

- The SDK is installed per user in `~/.dotnet` and run through a wrapper, `~/.local/bin/dotnet`
  (on `PATH`, so it also serves the `#!/usr/bin/env dotnet` shebang).
- The wrapper unsets `XDG_RUNTIME_DIR` for .NET only: on WSL it points at WSLg's world-writable
  `/mnt/wslg/runtime-dir`, and `dotnet` refuses that ("does not have the expected owner or
  permissions"). Without it, .NET uses `/tmp`.
- `winbuild.sh` cross-builds for Windows from WSL by overriding the file-based app's
  properties on the command line (`TargetFramework=net11.0-windows`, `UseWindowsForms`,
  `OutputType=WinExe`, `EnableWindowsTargeting`). `PublishAot=false` is needed because
  file-based apps default to Native AOT, which can't cross-compile from Linux to Windows.
  Windows Forms can't be trimmed, hence the exe's size.
- The window runs on its own STA thread (`ResultWindow.Run`): Windows Forms needs one for the
  clipboard and file dialogs, and top-level statements' `Main` can't be marked `[STAThread]`.
- The user opens the exe from Explorer at
  `\\wsl.localhost\Debian\home\dagoaty\workspace\adventofcode2026\dayN\publish\dayN.exe`.
