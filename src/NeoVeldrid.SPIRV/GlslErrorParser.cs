using System;
using System.Collections.Generic;
using System.Globalization;
using System.Text.RegularExpressions;

namespace NeoVeldrid.SPIRV;

/// <summary>
/// Parses the text that the GLSL compiler reports when a compilation fails.
/// </summary>
internal static partial class GlslErrorParser
{
    // The file name is matched lazily because it can contain colons, like "C:\shaders\a.vert".
    [GeneratedRegex(@"^(?<file>.+?)(?::(?<line>[0-9]+))?: (?<severity>error|warning): (?<message>.*)$")]
    private static partial Regex DiagnosticRegex();

    /// <summary>
    /// Gets the errors in the given compiler output, without the warnings.
    /// </summary>
    /// <param name="output">The text reported by the compiler.</param>
    /// <param name="fileName">The file name that was given to the compiler.</param>
    /// <returns>The errors, in the order they were reported. Contains at least one error.</returns>
    public static IReadOnlyList<GlslCompilationError> Parse(string output, string fileName)
    {
        List<GlslCompilationError> errors = new();
        bool insideError = false;
        string? linePrefix = null;

        foreach (string rawLine in output.Split('\n'))
        {
            string line = rawLine.TrimEnd();
            if (line.Length == 0)
            {
                continue;
            }

            Match match = DiagnosticRegex().Match(line);
            if (match.Success)
            {
                insideError = match.Groups["severity"].Value == "error";
                if (insideError)
                {
                    string file = match.Groups["file"].Value;
                    linePrefix = file + ": ";
                    errors.Add(new GlslCompilationError(
                        ToReportedFileName(file),
                        ParseLineNumber(match.Groups["line"]),
                        match.Groups["message"].Value.Trim()));
                }
            }
            else if (insideError)
            {
                errors[^1] = AppendLine(errors[^1], line, linePrefix!);
            }
        }

        if (errors.Count == 0)
        {
            errors.Add(new GlslCompilationError(ToReportedFileName(fileName), null, output.Trim()));
        }

        return errors.AsReadOnly();
    }

    private static string? ToReportedFileName(string fileName)
    {
        return fileName == SpirvCompilation.UnnamedFile ? null : fileName;
    }

    private static int? ParseLineNumber(Group group)
    {
        return int.TryParse(group.ValueSpan, NumberStyles.None, CultureInfo.InvariantCulture, out int number)
            ? number
            : null;
    }

    private static GlslCompilationError AppendLine(GlslCompilationError error, string line, string prefix)
    {
        // The linker repeats the file name on each extra line, like "Vertex:     f(".
        string text = line.StartsWith(prefix, StringComparison.Ordinal) ? line[prefix.Length..] : line;
        return error with { Message = error.Message + "\n" + text };
    }
}
