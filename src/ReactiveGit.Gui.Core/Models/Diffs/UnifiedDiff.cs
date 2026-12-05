// Copyright (c) Glenn Watson and Contributors. All rights reserved.
// Glenn Watson and Contributors licenses this file to you under the MIT license.
// See the LICENSE file in the project root for full license information.

using System.Globalization;
using System.Text;

namespace ReactiveGit.Gui.Core.Models.Diffs;

/// <summary>A parsed unified diff of one file, which can rebuild a patch for any one hunk.</summary>
[System.Diagnostics.DebuggerDisplay("{Lines.Count} lines, {HunkCount} hunks")]
public sealed class UnifiedDiff
{
    /// <summary>An empty diff.</summary>
    public static readonly UnifiedDiff Empty = new([], 0);

    /// <summary>The prefix of a hunk header.</summary>
    private const string HunkPrefix = "@@";

    /// <summary>Initializes a new instance of the <see cref="UnifiedDiff"/> class.</summary>
    /// <param name="lines">The parsed lines.</param>
    /// <param name="hunkCount">The number of hunks.</param>
    private UnifiedDiff(IReadOnlyList<DiffLine> lines, int hunkCount)
    {
        Lines = lines;
        HunkCount = hunkCount;
    }

    /// <summary>Gets every line in order.</summary>
    public IReadOnlyList<DiffLine> Lines { get; }

    /// <summary>Gets the number of hunks.</summary>
    public int HunkCount { get; }

    /// <summary>Gets the diff as one string, one line per diff line.</summary>
    public string Text
    {
        get
        {
            var builder = new StringBuilder();
            foreach (var line in Lines)
            {
                _ = builder.Append(line.Text).Append('\n');
            }

            return builder.ToString();
        }
    }

    /// <summary>Parses the lines of a unified diff of one file.</summary>
    /// <param name="lines">The diff lines.</param>
    /// <returns>The parsed diff.</returns>
    public static UnifiedDiff Parse(IEnumerable<string> lines)
    {
        ArgumentNullException.ThrowIfNull(lines);

        List<DiffLine> parsed = [];
        var hunk = -1;
        var oldLine = 0;
        var newLine = 0;
        foreach (var text in lines)
        {
            if (text.StartsWith(HunkPrefix, StringComparison.Ordinal))
            {
                hunk++;
                (oldLine, newLine) = ReadHunkStarts(text);
                parsed.Add(new(DiffLineKind.HunkHeader, text, null, null, hunk));
                continue;
            }

            parsed.Add(hunk < 0 ? new(DiffLineKind.FileHeader, text, null, null, hunk) : ReadBodyLine(text, hunk, ref oldLine, ref newLine));
        }

        return new(parsed, hunk + 1);
    }

    /// <summary>Builds a patch that holds the file header and one hunk, ready for <c>git apply</c>.</summary>
    /// <param name="hunkIndex">The hunk index.</param>
    /// <returns>The patch text.</returns>
    /// <exception cref="ArgumentOutOfRangeException"><paramref name="hunkIndex"/> is not a hunk of this diff.</exception>
    public string BuildHunkPatch(int hunkIndex)
    {
        ArgumentOutOfRangeException.ThrowIfNegative(hunkIndex);
        ArgumentOutOfRangeException.ThrowIfGreaterThanOrEqual(hunkIndex, HunkCount);

        var builder = new StringBuilder();
        foreach (var line in Lines)
        {
            if (line.Kind == DiffLineKind.FileHeader || line.HunkIndex == hunkIndex)
            {
                _ = builder.Append(line.Text).Append('\n');
            }
        }

        return builder.ToString();
    }

    /// <summary>Reads the old and new start lines from a hunk header such as <c>@@ -12,7 +12,8 @@</c>.</summary>
    /// <param name="header">The header.</param>
    /// <returns>The start lines, or zeros when the header cannot be read.</returns>
    private static (int Old, int New) ReadHunkStarts(string header)
    {
        var parts = header.Split(' ', StringSplitOptions.RemoveEmptyEntries);
        return parts.Length > 2 ? (ReadStart(parts[1]), ReadStart(parts[2])) : (0, 0);

        static int ReadStart(string range)
        {
            var comma = range.IndexOf(',', StringComparison.Ordinal);
            var digits = range.AsSpan(1, (comma < 0 ? range.Length : comma) - 1);
            return int.TryParse(digits, NumberStyles.None, CultureInfo.InvariantCulture, out var start) ? start : 0;
        }
    }

    /// <summary>Reads one line inside a hunk and moves the line counters on.</summary>
    /// <param name="text">The line.</param>
    /// <param name="hunk">The hunk index.</param>
    /// <param name="oldLine">The next old line number.</param>
    /// <param name="newLine">The next new line number.</param>
    /// <returns>The parsed line.</returns>
    private static DiffLine ReadBodyLine(string text, int hunk, ref int oldLine, ref int newLine)
    {
        var prefix = text.Length > 0 ? text[0] : ' ';
        var (oldNumber, newNumber) = (oldLine, newLine);
        switch (prefix)
        {
            case '+':
            {
                newLine++;
                return new(DiffLineKind.Added, text, null, newNumber, hunk);
            }

            case '-':
            {
                oldLine++;
                return new(DiffLineKind.Removed, text, oldNumber, null, hunk);
            }

            case '\\':
            {
                return new(DiffLineKind.Note, text, null, null, hunk);
            }

            default:
            {
                oldLine++;
                newLine++;
                return new(DiffLineKind.Context, text, oldNumber, newNumber, hunk);
            }
        }
    }
}
