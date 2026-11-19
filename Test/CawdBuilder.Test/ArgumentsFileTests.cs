namespace CSharpV.Cawd.Builder.Test;

using System;
using System.IO;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal sealed class ArgumentsFileTests
{
    [Test]
    public async Task TestMissingArgumentsFile()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new();
        File.Delete(Project.ArgumentsPath);

        int Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Console.OutText, Does.StartWith("CAWD : error CAWD8003: The arguments file cannot be read: "));
        Assert.That(Host.StartRequestList, Is.Empty);
    }

    [Test]
    public async Task TestParserErrors()
    {
        using TestProject Project = new(["/langversion:banana", "/target:banana"]);
        using TestConsole Console = new();
        TestCompilerHost Host = new();

        int Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);
        string[] Lines = Console.OutText.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Lines, Has.Length.EqualTo(2));
        Assert.That(Lines, Has.All.StartsWith("CAWD : error CAWD8003: "));
        Assert.That(Host.StartRequestList, Is.Empty);
    }

    // The parser reports CS2029 and CS1668 as warnings, which the builder ignores: it goes on, and fails on the missing compiler path.
    [Test]
    public async Task TestParserWarningsIgnored()
    {
        using TestProject Project = new(["/define:1BAD", @"/lib:Z:\nowhere"]);
        using TestConsole Console = new();
        TestCompilerHost Host = new();

        int Code = await Program.RunAsync(Console, Host, Project.GetBuilderArgumentsWithout("--compiler-path")).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.CannotFindCompiler));
        Assert.That(Console.OutText, Is.EqualTo(Sample.Lines("CAWD : error CAWD8002: The CAWD compiler package is not referenced by the project.")));
    }

    // A project path with no parent directory leaves the current directory as the base of relative paths.
    [Test]
    public async Task TestProjectAtRoot()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new();
        string RootPath = Path.GetPathRoot(Project.Folder.Root) ?? string.Empty;
        string ExpectedSourcePath = Path.Combine(Environment.CurrentDirectory, Sample.SourceFileName);

        int Code = await Program.RunAsync(Console, Host, [.. Project.GetBuilderArgumentsWithout("--project"), "--project", RootPath]).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Console.OutText, Does.StartWith("CAWD : error CAWD8003: The CAWD builder failed: ").And.Contain(ExpectedSourcePath));
    }
}
