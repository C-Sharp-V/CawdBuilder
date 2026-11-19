namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Collections.Generic;
using System.Collections.Immutable;
using System.IO;
using System.Linq;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

[TestFixture]
internal sealed class CodeBaseFactoryTests
{
    [Test]
    public void TestProjectData()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteText(Sample.SourceFileName, Sample.SourceText);
        string ProjectPath = Folder.GetPath(Sample.ProjectFileName);

        CodeBase Result = Create(Folder, [.. TestProject.DefaultArguments]);
        ProjectData Project = Result.Projects.Single();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Result.TriggerFilePath, Is.Empty);
        Assert.That(Result.SymbolIds, Is.Empty);
        Assert.That(Project.ProjectFilePath, Is.EqualTo(ProjectPath));
        Assert.That(Project.AssemblyName, Is.EqualTo(Sample.AssemblyName));
        Assert.That(Project.ProjectReferences, Is.Empty);
        Assert.That(Project.SourceFiles.Select(p => p.FilePath), Is.EqualTo([Folder.GetPath(Sample.SourceFileName)]));
        Assert.That(Project.SourceFiles[0].Text, Is.Null);
        Assert.That(Project.SourceFiles[0].Checksum, Is.EqualTo(SourceFile.ComputeChecksum(Sample.SourceText)));
    }

    [Test]
    public void TestSourceFileOrder()
    {
        const string First = "Z.cs";
        const string Second = "A.cs";

        using TestFolder Folder = new();
        _ = Folder.WriteText(First, Sample.SourceText);
        _ = Folder.WriteText(Second, Sample.SourceText);

        CodeBase Result = Create(Folder, [First, Second]);

        Assert.That(Result.Projects.Single().SourceFiles.Select(p => p.FilePath), Is.EqualTo([Folder.GetPath(First), Folder.GetPath(Second)]));
    }

    [Test]
    public void TestChecksumWithByteOrderMark()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteBytes(Sample.SourceFileName, [0xEF, 0xBB, 0xBF, .. Sample.Utf8NoBom.GetBytes(Sample.SourceText)]);

        CodeBase Result = Create(Folder, [Sample.SourceFileName]);

        Assert.That(Result.Projects.Single().SourceFiles[0].Checksum, Is.EqualTo(SourceFile.ComputeChecksum(Sample.SourceText)));
    }

    // SourceText.From, with no encoding given as the CAWD engine calls it, replaces an invalid UTF-8 sequence with U+FFFD.
    [Test]
    public void TestChecksumOfInvalidUtf8()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteBytes(Sample.SourceFileName, [0x2F, 0x2F, 0xE9]);

        CodeBase Result = Create(Folder, [Sample.SourceFileName]);

        Assert.That(Result.Projects.Single().SourceFiles[0].Checksum, Is.EqualTo(SourceFile.ComputeChecksum("//�")));
    }

    [Test]
    public void TestGeneratedFiles()
    {
        const string GeneratedText = "namespace Generated; public class G { }";

        using TestFolder Folder = new();
        _ = Folder.WriteText(Sample.SourceFileName, Sample.SourceText);
        string SecondPath = Folder.WriteText(@"gen\Gen.B\G.cs", GeneratedText);
        string FirstPath = Folder.WriteText(@"gen\Gen.A\G.cs", GeneratedText);
        _ = Folder.WriteText(@"gen\Gen.A\G.txt", GeneratedText);

        CodeBase Result = Create(Folder, [Sample.SourceFileName, "/generatedfilesout:gen"]);
        ImmutableArray<SourceFile> SourceFiles = Result.Projects.Single().SourceFiles;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(SourceFiles.Select(p => p.FilePath), Is.EqualTo([Folder.GetPath(Sample.SourceFileName), FirstPath, SecondPath]));
        Assert.That(SourceFiles[1].Text, Is.EqualTo(GeneratedText));
        Assert.That(SourceFiles[1].Checksum, Is.EqualTo(SourceFile.ComputeChecksum(GeneratedText)));
    }

    // The file system lists names without regard to case, while ordinal order puts uppercase letters first.
    [Test]
    public void TestGeneratedFilesOrdinalOrder()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteText(Sample.SourceFileName, Sample.SourceText);
        string SecondPath = Folder.WriteText(@"gen\a.cs", Sample.SourceText);
        string FirstPath = Folder.WriteText(@"gen\B.cs", Sample.SourceText);

        CodeBase Result = Create(Folder, [Sample.SourceFileName, "/generatedfilesout:gen"]);

        Assert.That(Result.Projects.Single().SourceFiles.Select(p => p.FilePath), Is.EqualTo([Folder.GetPath(Sample.SourceFileName), FirstPath, SecondPath]));
    }

    // An editor or a generator may still have the file open for writing, or for deletion.
    [Test]
    public void TestFileOpenByAnotherWriter()
    {
        using TestFolder Folder = new();
        string FilePath = Folder.WriteText(Sample.SourceFileName, Sample.SourceText);
        using FileStream Writer = new(FilePath, FileMode.Open, FileAccess.ReadWrite, FileShare.ReadWrite | FileShare.Delete);

        CodeBase Result = Create(Folder, [Sample.SourceFileName]);

        Assert.That(Result.Projects.Single().SourceFiles[0].Checksum, Is.EqualTo(SourceFile.ComputeChecksum(Sample.SourceText)));
    }

    [Test]
    public void TestMissingGeneratedFilesDirectory()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteText(Sample.SourceFileName, Sample.SourceText);

        CodeBase Result = Create(Folder, [Sample.SourceFileName, "/generatedfilesout:gen"]);

        Assert.That(Result.Projects.Single().SourceFiles, Has.Length.EqualTo(1));
    }

    [Test]
    public void TestMetadataReferences()
    {
        using TestFolder Folder = new();
        string FirstPath = Folder.GetPath("First.dll");
        string SecondPath = Folder.GetPath("Second.dll");
        string ThirdPath = Folder.GetPath("Third.dll");

        CodeBase Result = Create(Folder, [$"/reference:{FirstPath}", $"/reference:Alias={SecondPath}", @"/link:Third.dll"]);
        ImmutableArray<MetadataReferenceData> References = Result.Projects.Single().MetadataReferences;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(References.Select(p => p.FilePath), Is.EqualTo([FirstPath, SecondPath, ThirdPath]));
        Assert.That(References.Select(p => p.Aliases.Length), Is.EqualTo([0, 1, 0]));
        Assert.That(References[1].Aliases, Is.EqualTo(["Alias"]));
        Assert.That(References.Select(p => p.EmbedInteropTypes), Is.EqualTo([false, false, true]));
    }

    [Test]
    public void TestParseOptions()
    {
        using TestFolder Folder = new();

        CodeBase Result = Create(Folder, ["/langversion:12", "/define:DEBUG;TRACE", "/doc:Test.xml", "/features:strict"]);
        ParseOptionsData Options = Result.Projects.Single().ParseOptions;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.LanguageVersion, Is.EqualTo(LanguageVersion.CSharp12));
        Assert.That(Options.PreprocessorSymbols, Is.EqualTo(["DEBUG", "TRACE"]));
        Assert.That(Options.DocumentationMode, Is.EqualTo(DocumentationMode.Diagnose));
        Assert.That(Options.Features.Keys, Is.EqualTo(["strict"]));
    }

    [Test]
    public void TestCompilationOptions()
    {
        using TestFolder Folder = new();

        CodeBase Result = Create(Folder, ["/target:exe", "/nullable:enable", "/unsafe+", "/checked+", "/platform:x64", "/warnaserror+", "/nowarn:CS0168"]);
        CompilationOptionsData Options = Result.Projects.Single().CompilationOptions;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Options.OutputKind, Is.EqualTo(OutputKind.ConsoleApplication));
        Assert.That(Options.NullableContextOptions, Is.EqualTo(NullableContextOptions.Enable));
        Assert.That(Options.AllowUnsafe, Is.True);
        Assert.That(Options.CheckOverflow, Is.True);
        Assert.That(Options.Platform, Is.EqualTo(Platform.X64));
        Assert.That(Options.GeneralDiagnosticOption, Is.EqualTo(ReportDiagnostic.Error));
        Assert.That(Options.SpecificDiagnosticOptions["CS0168"], Is.EqualTo(ReportDiagnostic.Suppress));
    }

    // Roslyn gives no compilation name to a module, unless /moduleassemblyname: is specified.
    [Test]
    public void TestModuleWithNoAssemblyName()
    {
        using TestFolder Folder = new();
        _ = Folder.WriteText(Sample.SourceFileName, Sample.SourceText);

        CodeBase Result = Create(Folder, ["/target:module", Sample.SourceFileName]);

        Assert.That(Result.Projects.Single().AssemblyName, Is.Empty);
    }

    [Test]
    public void TestNullArguments()
    {
        using TestFolder Folder = new();
        CSharpCommandLineArguments Arguments = Parse(Folder, []);
        CSharpCommandLineArguments NullArguments = Sample.CreateNull<CSharpCommandLineArguments>();
        string NullString = Sample.CreateNull<string>();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(() => CodeBaseFactory.Create(NullArguments, Folder.Root, Folder.Root), Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("arguments"));
        Assert.That(() => CodeBaseFactory.Create(Arguments, NullString, Folder.Root), Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("projectPath"));
        Assert.That(() => CodeBaseFactory.Create(Arguments, Folder.Root, NullString), Throws.ArgumentNullException.With.Property(nameof(ArgumentException.ParamName)).EqualTo("baseDirectory"));
    }

    private static CodeBase Create(TestFolder folder, IEnumerable<string> arguments)
        => CodeBaseFactory.Create(Parse(folder, arguments), folder.GetPath(Sample.ProjectFileName), folder.Root);

    // Roslyn requires /out: when there is no source file.
    private static CSharpCommandLineArguments Parse(TestFolder folder, IEnumerable<string> arguments)
    {
        CSharpCommandLineArguments Parsed = CSharpCommandLineParser.Default.Parse([$"/out:{Sample.AssemblyName}.dll", .. arguments], folder.Root, sdkDirectory: null);
        Assert.That(Parsed.Errors.Where(p => p.Severity == DiagnosticSeverity.Error), Is.Empty);
        return Parsed;
    }
}
