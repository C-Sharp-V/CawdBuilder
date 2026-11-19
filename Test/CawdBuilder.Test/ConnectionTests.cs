namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Diagnostics;
using System.Globalization;
using System.IO.Pipes;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using NUnit.Framework;

[TestFixture]
internal sealed class ConnectionTests
{
    [Test]
    public async Task TestNoCompiler()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new();
        Stopwatch Watch = Stopwatch.StartNew();

        int Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.CannotFindCompiler));
        Assert.That(Console.OutText, Is.EqualTo(Sample.Lines("CAWD : error CAWD8002: No connection to the CAWD compiler could be opened.")));
        Assert.That(Watch.Elapsed, Is.GreaterThanOrEqualTo(Host.ConnectionTimeout));
    }

    // While the compiler is running, the pipes are in use by other clients, and the builder waits beyond the connection timeout.
    [Test]
    public async Task TestWaitForFreePipe()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true, ConnectionTimeout = TimeSpan.FromMilliseconds(100) };
        FakeCompiler Compiler = new(Host.GetPipeName(0), TimeSpan.FromMilliseconds(400), FakeCompiler.Answer(new() { Status = VerificationStatus.Verified }));

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        Assert.That(Code, Is.Zero);
    }

    // The connection timeout counts from the last time the compiler was seen running. The margin covers the time between that check and the stop.
    [Test]
    public async Task TestTimeoutAfterCompilerStops()
    {
        TimeSpan StopDelay = TimeSpan.FromMilliseconds(500);
        TimeSpan Margin = TimeSpan.FromMilliseconds(100);

        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        Stopwatch Watch = Stopwatch.StartNew();
        Task StopTask = StopCompilerAsync(Host, StopDelay);

        int Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);
        TimeSpan Elapsed = Watch.Elapsed;
        await StopTask.ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.CannotFindCompiler));
        Assert.That(Elapsed, Is.GreaterThanOrEqualTo(StopDelay + Host.ConnectionTimeout - Margin));
    }

    [TestCase("2", 1)]
    [TestCase("16384", 16383)]
    [TestCase("0", 15)]
    [TestCase("16385", 15)]
    public async Task TestPipeCount(string pipeCount, int pipeIndex)
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        FakeCompiler Compiler = new(Host.GetPipeName(pipeIndex), FakeCompiler.Answer(new() { Status = VerificationStatus.Verified }));

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.GetBuilderArguments("--pipe-count", pipeCount)).ConfigureAwait(false);

        Assert.That(Code, Is.Zero);
    }

    [TestCase(1)]
    [TestCase(2)]
    public async Task TestPipeBeyondCount(int pipeCount)
    {
        string PipeCountText = pipeCount.ToString(CultureInfo.InvariantCulture);
        string OtherPipeCountText = (pipeCount + 1).ToString(CultureInfo.InvariantCulture);

        using TestProject Project = new();
        using TestConsole Console = new();
        using TestConsole OtherConsole = new();
        TestCompilerHost Host = new();
        FakeCompiler Compiler = new(Host.GetPipeName(pipeCount), FakeCompiler.Answer(new() { Status = VerificationStatus.Verified }));

        int Code;
        await using (Compiler.ConfigureAwait(false))
        {
            Code = await Program.RunAsync(Console, Host, Project.GetBuilderArguments("--pipe-count", PipeCountText)).ConfigureAwait(false);

            // Connects to the server, so that it doesn't wait for a client until its timeout.
            _ = await Program.RunAsync(OtherConsole, Host, Project.GetBuilderArguments("--pipe-count", OtherPipeCountText)).ConfigureAwait(false);
        }

        Assert.That(Code, Is.EqualTo((int)ExitCode.CannotFindCompiler));
    }

    // A server that only reads denies the access that the builder requests, and the builder tries the next pipe.
    [Test]
    public async Task TestPipeAccessDenied()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        using NamedPipeServerStream DeniedServer = new(Host.GetPipeName(0), PipeDirection.In, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly);
        FakeCompiler Compiler = new(Host.GetPipeName(1), FakeCompiler.Answer(new() { Status = VerificationStatus.Verified }));

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.GetBuilderArguments("--pipe-count", "2")).ConfigureAwait(false);

        Assert.That(Code, Is.Zero);
    }

    // A pipe name longer than the system limit can't be opened, and the builder retries until the connection timeout.
    [Test]
    public async Task TestInvalidPipeName()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { PipeNamePrefix = new string('a', 300) };

        int Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.CannotFindCompiler));
        Assert.That(Console.OutText, Is.EqualTo(Sample.Lines("CAWD : error CAWD8002: No connection to the CAWD compiler could be opened.")));
    }

    [Test]
    public void TestClientPipeOptions()
        => Assert.That(Program.ClientPipeOptions, Is.EqualTo(PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly));

    private static async Task StopCompilerAsync(TestCompilerHost host, TimeSpan delay)
    {
        await Task.Delay(delay).ConfigureAwait(false);
        host.IsRunning = false;
    }
}
