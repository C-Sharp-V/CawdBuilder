namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal sealed class CommandLineTests
{
    [TestCase("--project")]
    [TestCase("--intermediate-output-path")]
    [TestCase("--args")]
    public async Task TestMissingMandatoryArgument(string option)
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new();

        int Code = await Program.RunAsync(Console, Host, Project.GetBuilderArgumentsWithout(option)).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.InvalidCommandLine));
        Assert.That(Console.OutText, Does.StartWith("CAWD : error CAWD8001: "));
        Assert.That(Console.OutText.Split(Environment.NewLine, StringSplitOptions.RemoveEmptyEntries), Has.Length.EqualTo(1));
        Assert.That(Host.StartRequestList, Is.Empty);
    }

    [TestCase("--pipe-count")]
    [TestCase("--thread-count")]
    [TestCase("--timeout")]
    public async Task TestEmptyNumericArgument(string option)
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new();

        int Code = await Program.RunAsync(Console, Host, Project.GetBuilderArguments(option, string.Empty)).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.InvalidCommandLine));
        Assert.That(Console.OutText, Does.StartWith("CAWD : error CAWD8001: "));
    }

    [Test]
    public async Task TestUnknownArgument()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new();

        int Code = await Program.RunAsync(Console, Host, Project.GetBuilderArguments("--unknown")).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.InvalidCommandLine));
        Assert.That(Console.OutText, Does.StartWith("CAWD : error CAWD8001: "));
    }

    [Test]
    public async Task TestDefaultCompilerOptions()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { ConnectionTimeout = TimeSpan.Zero };

        _ = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        Assert.That(Host.StartRequestList, Is.EqualTo([new StartRequest(Sample.CompilerPath, 16, 0, 0)]));
    }

    [Test]
    public async Task TestGivenCompilerOptions()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { ConnectionTimeout = TimeSpan.Zero };

        _ = await Program.RunAsync(Console, Host, Project.GetBuilderArguments("--pipe-count", "20000", "--thread-count", "4", "--timeout", "180")).ConfigureAwait(false);

        Assert.That(Host.StartRequestList, Is.EqualTo([new StartRequest(Sample.CompilerPath, 20000, 4, 180)]));
    }
}
