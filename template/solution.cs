#!/usr/bin/env dotnet
// Advent of Code 2026 - Day N: <title>

var debug = args.Contains("--debug");
var filename = args.FirstOrDefault(arg => arg != "--debug") ?? "input";

var lines = ParseInput(filename);
if (debug)
{
    Console.WriteLine($"Loaded {lines.Length} lines");
}

Console.WriteLine($"Part 1: {SolvePart1(lines, debug)}");
Console.WriteLine($"Part 2: {SolvePart2(lines, debug)}");

/// <summary>Reads the puzzle input.</summary>
/// <param name="filename">Path to the input file.</param>
/// <returns>The input's lines, trailing blank lines removed.</returns>
static string[] ParseInput(string filename) =>
    File.ReadAllText(filename).TrimEnd('\n').Split('\n');

/// <summary>Solves part 1.</summary>
static long SolvePart1(string[] lines, bool debug) => lines.Length;

/// <summary>Solves part 2.</summary>
static long SolvePart2(string[] lines, bool debug) => 0;
