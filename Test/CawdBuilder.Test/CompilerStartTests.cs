namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Threading.Tasks;
using NUnit.Framework;

[TestFixture]
internal sealed class CompilerStartTests
{
    [TestCase(false)]
    [TestCase(true)]
    public async Task TestMissingCompilerPath(bool isRunning)
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = isRunning };

        int Code = await Program.RunAsync(Console, Host, Project.GetBuilderArgumentsWithout("--compiler-path")).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.CannotFindCompiler));
        Assert.That(Console.OutText, Is.EqualTo(Sample.Lines("CAWD : error CAWD8002: The CAWD compiler package is not referenced by the project.")));
        Assert.That(Host.StartRequestList, Is.Empty);
    }

    [Test]
    public async Task TestEmptyCompilerPath()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new();
        string[] Arguments = [.. Project.GetBuilderArgumentsWithout("--compiler-path"), "--compiler-path", string.Empty];

        int Code = await Program.RunAsync(Console, Host, Arguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.CannotFindCompiler));
        Assert.That(Console.OutText, Is.EqualTo(Sample.Lines("CAWD : error CAWD8002: The CAWD compiler package is not referenced by the project.")));
    }

    [Test]
    public async Task TestCompilerNotStartedWhenRunning()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        FakeCompiler Compiler = new(Host.GetPipeName(0), FakeCompiler.Answer(new() { Status = Interface.VerificationStatus.Verified }));

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.Zero);
        Assert.That(Host.StartRequestList, Is.Empty);
    }
}
