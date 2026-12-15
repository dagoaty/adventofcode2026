# adventofcode2026

My solutions for [Advent of Code 2026](https://adventofcode.com/2026), in C# on .NET 11.

Each day is a single-file C# app, `dayN/solution.cs`. With the .NET 11 SDK installed, run one
from its directory with your puzzle input saved there as `input`:

```bash
cd day1
dotnet run solution.cs                # reads ./input
dotnet run solution.cs input.test     # another input file
dotnet run solution.cs input --debug  # extra output
./solution.cs input                   # or run it directly (shebang)
```

Start a new day with `cp -r template dayN`.
