namespace CSharpV.Cawd.Builder;

using System;
using System.Globalization;
using System.IO;
using System.Text;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.Text;

/// <summary>
/// Writes the diagnostics of a verification result and the errors of the builder in the format that MSBuild recognizes.
/// </summary>
/// <param name="writer">The writer that receives the lines, the standard output of the builder.</param>
internal sealed class MessageWriter(TextWriter writer)
{
    /// <summary>
    /// The origin of the messages that have no location in the C# source.
    /// </summary>
    public const string Origin = "CAWD";

    /// <summary>
    /// Writes a plain line, which MSBuild doesn't report as an error or a warning.
    /// </summary>
    /// <param name="line">The line.</param>
    public void WriteLine(string line)
        => writer.WriteLine(line);

    /// <summary>
    /// Writes an error of the builder, with a code that is derived from its exit code.
    /// </summary>
    /// <param name="code">The exit code of the error.</param>
    /// <param name="message">The message of the error.</param>
    public void WriteError(ExitCode code, string message)
        => writer.WriteLine($"{Origin} : error {GetErrorId(code)}: {ToSingleLine(message)}");

    /// <summary>
    /// Writes a diagnostic of a verification result, unless its severity has no MSBuild category.
    /// </summary>
    /// <param name="diagnostic">The diagnostic.</param>
    /// <returns><see langword="true"/> if the diagnostic was written as an error; otherwise, <see langword="false"/>.</returns>
    public bool WriteDiagnostic(VerificationDiagnostic diagnostic)
    {
        string? Category = diagnostic.Severity switch
        {
            DiagnosticSeverity.Error => "error",
            DiagnosticSeverity.Warning => "warning",
            DiagnosticSeverity.Info or DiagnosticSeverity.Hidden => null,
            _ => null,
        };

        if (Category is null)
            return false;

        StringBuilder Builder = new();
        _ = Builder.Append(FormatOrigin(diagnostic.Location));
        _ = Builder.Append(CultureInfo.InvariantCulture, $": {Category} {diagnostic.Id}: {ToSingleLine(diagnostic.Message)}");

        foreach (RelatedLocation Related in diagnostic.RelatedLocations)
            _ = Builder.Append(FormatRelated(Related));

        writer.WriteLine(Builder.ToString());
        return diagnostic.Severity == DiagnosticSeverity.Error;
    }

    /// <summary>
    /// Gets the identifier of an error of the builder.
    /// </summary>
    /// <param name="code">The exit code of the error.</param>
    /// <returns>The identifier, <c>CAWD80</c> followed by the exit code on two digits.</returns>
    public static string GetErrorId(ExitCode code)
        => $"CAWD80{((int)code).ToString("D2", CultureInfo.InvariantCulture)}";

    private static string FormatRelated(RelatedLocation related)
    {
        string Message = ToSingleLine(related.Message);

        return related.Location.FilePath.Length > 0
            ? $" Related: {FormatLocation(related.Location)}: {Message}"
            : $" Related: {Message}";
    }

    private static string FormatOrigin(SourceSpan location)
        => location.FilePath.Length > 0
            ? FormatLocation(location)
            : $"{Origin} ";

    // LinePositionSpan counts lines and characters from zero, and MSBuild from one.
    private static string FormatLocation(SourceSpan location)
    {
        LinePosition Start = location.LineSpan.Start;
        LinePosition End = location.LineSpan.End;

        return string.Create(CultureInfo.InvariantCulture, $"{location.FilePath}({Start.Line + 1},{Start.Character + 1},{End.Line + 1},{End.Character + 1})");
    }

    private static string ToSingleLine(string text)
        => text.Replace("\r\n", " ", StringComparison.Ordinal)
               .Replace('\r', ' ')
               .Replace('\n', ' ');
}
