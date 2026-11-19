namespace CSharpV.Cawd.Builder;

using System;
using System.Collections.Immutable;
using System.Globalization;
using System.IO;
using System.Linq;
using System.Security;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

/// <summary>
/// Reads and parses the file that contains the Roslyn command line of the compilation.
/// </summary>
internal static class ArgumentsReader
{
    /// <summary>
    /// Reads and parses the arguments file, one argument per line.
    /// </summary>
    /// <param name="argumentsPath">The path of the arguments file.</param>
    /// <param name="baseDirectory">The directory against which relative paths of the command line are resolved.</param>
    /// <returns>The parsed arguments.</returns>
    /// <exception cref="BuilderException">The file cannot be read, or the parser reports errors.</exception>
    public static CSharpCommandLineArguments Read(string argumentsPath, string baseDirectory)
    {
        string[] Lines = ReadLines(argumentsPath);

        // Blank lines carry no argument: MSBuild writes one non-empty argument per line.
        string[] Arguments = [.. Lines.Where(p => !string.IsNullOrWhiteSpace(p))];

        CSharpCommandLineArguments Parsed = CSharpCommandLineParser.Default.Parse(Arguments, baseDirectory, sdkDirectory: null);
        ImmutableArray<string> ErrorMessages = [.. Parsed.Errors.Where(p => p.Severity == DiagnosticSeverity.Error).Select(p => p.GetMessage(CultureInfo.InvariantCulture))];

        return ErrorMessages.Length > 0
            ? throw new BuilderException(ExitCode.Failure, ErrorMessages)
            : Parsed;
    }

    private static string[] ReadLines(string argumentsPath)
    {
        try
        {
            return File.ReadAllLines(argumentsPath);
        }
        catch (Exception args) when (args is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException or SecurityException)
        {
            throw new BuilderException($"The arguments file cannot be read: {args.Message}", args);
        }
    }
}
