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
- **Shared build settings**: `Directory.Build.props` applies to every solution: optimised
  builds (file-based apps otherwise build in Debug, which matters for the time limit),
  nullable reference types on, warnings as errors. `global.json` pins the .NET 11 SDK.

## Code Conventions

### Structure
Each solution is self-contained in a single `solution.cs` file with no shared code between
days. Standard structure (as in `template/solution.cs`):
- Top-level statements orchestrate: parse arguments → parse input → solve part 1 → solve
  part 2 → display results
- Argument handling supports a custom input file and a `--debug` flag
- Input parsing function
- Core algorithm functions for Part 1 and Part 2, as `static` local functions
- Types for parsed data (`record`s, `record struct`s or `enum`s) declared after the
  top-level statements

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
2. Fill in `solution.cs` following the structure conventions above
3. Test with `input.test` for example cases before running on `input` for actual puzzle input
4. Ensure solution completes in under 4 seconds
5. Refactor if needed to improve maintainability
6. Add the day's notes to "Day-Specific Notes" above

## Environment Notes

- The SDK is installed per user in `~/.dotnet` and run through a wrapper, `~/.local/bin/dotnet`
  (on `PATH`, so it also serves the `#!/usr/bin/env dotnet` shebang).
- The wrapper unsets `XDG_RUNTIME_DIR` for .NET only: on WSL it points at WSLg's world-writable
  `/mnt/wslg/runtime-dir`, and `dotnet` refuses that ("does not have the expected owner or
  permissions"). Without it, .NET uses `/tmp`.
