namespace CSharpV.Cawd.Builder;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using Microsoft.CodeAnalysis.Text;

/// <summary>
/// Creates the code base to verify from the parsed command line of a compilation.
/// </summary>
internal static class CodeBaseFactory
{
    /// <summary>
    /// Creates the code base of a single project.
    /// </summary>
    /// <param name="arguments">The parsed command line of the compilation.</param>
    /// <param name="projectPath">The path of the project file.</param>
    /// <param name="baseDirectory">The directory against which relative paths of the command line are resolved.</param>
    /// <returns>The code base.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="arguments"/>, <paramref name="projectPath"/> or <paramref name="baseDirectory"/> is <see langword="null"/>.</exception>
    /// <exception cref="IOException">A source file cannot be read.</exception>
    /// <exception cref="UnauthorizedAccessException">A source file cannot be accessed.</exception>
    public static CodeBase Create(CSharpCommandLineArguments arguments, string projectPath, string baseDirectory)
    {
        ArgumentNullException.ThrowIfNull(arguments);
        ArgumentNullException.ThrowIfNull(projectPath);
        ArgumentNullException.ThrowIfNull(baseDirectory);

        ProjectData Project = new()
        {
            ProjectFilePath = projectPath,
            AssemblyName = arguments.CompilationName ?? string.Empty,
            SourceFiles = [.. GetSourceFiles(arguments), .. GetGeneratedFiles(arguments, baseDirectory)],
            MetadataReferences = [.. arguments.MetadataReferences.Select(p => ToMetadataReference(p, baseDirectory))],
            ProjectReferences = [],
            ParseOptions = ToParseOptions(arguments.ParseOptions),
            CompilationOptions = ToCompilationOptions(arguments.CompilationOptions),
        };

        return new CodeBase
        {
            TriggerFilePath = string.Empty,
            Projects = [Project],
            SymbolIds = [],
        };
    }

    private static IEnumerable<SourceFile> GetSourceFiles(CSharpCommandLineArguments arguments)
        => arguments.SourceFiles.Select(p => CreateSavedFile(p.Path));

    private static IEnumerable<SourceFile> GetGeneratedFiles(CSharpCommandLineArguments arguments, string baseDirectory)
    {
        if (arguments.GeneratedFilesOutputDirectory is not string OutputDirectory)
            return [];

        string FullDirectory = Path.GetFullPath(OutputDirectory, baseDirectory);

        if (!Directory.Exists(FullDirectory))
            return [];

        List<string> FileList = [.. Directory.EnumerateFiles(FullDirectory, "*.cs", SearchOption.AllDirectories)];
        FileList.Sort(StringComparer.Ordinal);

        return FileList.Select(CreateGeneratedFile);
    }

    // The CAWD compiler reads a saved file from disk, and checks that its content has not changed.
    private static SourceFile CreateSavedFile(string filePath)
        => new()
        {
            FilePath = filePath,
            Text = null,
            Checksum = SourceFile.ComputeChecksum(ReadText(filePath)),
        };

    // The interface requires the text of the code produced by a source generator.
    private static SourceFile CreateGeneratedFile(string filePath)
    {
        string Text = ReadText(filePath);

        return new()
        {
            FilePath = filePath,
            Text = Text,
            Checksum = SourceFile.ComputeChecksum(Text),
        };
    }

    // The file is decoded as the CAWD engine decodes it: from a stream, with no encoding given, so that both obtain the same text.
    private static string ReadText(string filePath)
    {
        using FileStream Stream = new(filePath, FileMode.Open, FileAccess.Read, FileShare.ReadWrite | FileShare.Delete);
        return SourceText.From(Stream).ToString();
    }

    private static MetadataReferenceData ToMetadataReference(CommandLineReference reference, string baseDirectory)
        => new()
        {
            FilePath = Path.GetFullPath(reference.Reference, baseDirectory),
            Aliases = reference.Properties.Aliases,
            EmbedInteropTypes = reference.Properties.EmbedInteropTypes,
        };

    private static ParseOptionsData ToParseOptions(CSharpParseOptions options)
        => new()
        {
            LanguageVersion = options.LanguageVersion,
            PreprocessorSymbols = [.. options.PreprocessorSymbolNames],
            DocumentationMode = options.DocumentationMode,
            Features = options.Features.ToImmutableDictionary(),
        };

    private static CompilationOptionsData ToCompilationOptions(CSharpCompilationOptions options)
        => new()
        {
            OutputKind = options.OutputKind,
            NullableContextOptions = options.NullableContextOptions,
            AllowUnsafe = options.AllowUnsafe,
            CheckOverflow = options.CheckOverflow,
            Platform = options.Platform,
            GeneralDiagnosticOption = options.GeneralDiagnosticOption,
            SpecificDiagnosticOptions = options.SpecificDiagnosticOptions,
        };
}
