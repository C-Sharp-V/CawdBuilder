namespace CSharpV.Cawd.Builder.Test;

using System;
using System.IO;
using System.IO.Pipes;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using NUnit.Framework;

[TestFixture]
internal sealed class ExchangeTests
{
    [Test]
    public async Task TestRejected()
    {
        const string Expected = "CAWD : error CAWD8003: The running CAWD compiler doesn't support this version of the builder. It was started by a project that uses another version of the CAWD packages, and stops after it has been inactive for some time. Build again once it has stopped.";

        (int Code, string Output) = await RunAsync((pipe, _) => FakeCompiler.WriteNotificationAsync(pipe, Notification.Rejected)).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines(Expected)));
    }

    [TestCase(0)]
    [TestCase(3)]
    [TestCase(4)]
    [TestCase(99)]
    public async Task TestUnexpectedFirstNotification(int code)
    {
        (int Code, string Output) = await RunAsync((pipe, _) => FakeCompiler.WriteCodeAsync(pipe, code)).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines($"CAWD : error CAWD8003: The CAWD compiler sent an unexpected notification: {code}.")));
    }

    [TestCase(1)]
    [TestCase(2)]
    [TestCase(-1)]
    public async Task TestUnexpectedActivityNotification(int code)
    {
        (int Code, string Output) = await RunAsync(async (pipe, _) =>
        {
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Received).ConfigureAwait(false);
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Busy).ConfigureAwait(false);
            await FakeCompiler.WriteCodeAsync(pipe, code).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines($"CAWD : error CAWD8003: The CAWD compiler sent an unexpected notification: {code}.")));
    }

    [Test]
    public async Task TestClosedBeforeReceived()
    {
        (int Code, string Output) = await RunAsync((pipe, _) => CloseAsync(pipe)).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8003: The CAWD compiler closed the connection unexpectedly.")));
    }

    [Test]
    public async Task TestClosedBeforeReady()
    {
        (int Code, string Output) = await RunAsync(async (pipe, _) =>
        {
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Received).ConfigureAwait(false);
            await CloseAsync(pipe).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8003: The CAWD compiler closed the connection unexpectedly.")));
    }

    [Test]
    public async Task TestClosedDuringResult()
    {
        (int Code, string Output) = await RunAsync(async (pipe, _) =>
        {
            await WriteReadyAsync(pipe).ConfigureAwait(false);
            await FakeCompiler.WriteAsync(pipe, [100, 0, 0, 0, 1, 2, 3]).ConfigureAwait(false);
            await CloseAsync(pipe).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8003: The CAWD compiler closed the connection unexpectedly.")));
    }

    // With 3 half pipes, doubling the buffer once would exceed the size of the frame. With 5, the builder grows its buffer more than once.
    [TestCase(3)]
    [TestCase(5)]
    public async Task TestLargeResult(int halfPipeCount)
    {
        string Message = new('x', halfPipeCount * Constants.PipeSize / 2);

        (int Code, string Output) = await RunAsync(async (pipe, request) =>
        {
            await WriteReadyAsync(pipe).ConfigureAwait(false);
            await FakeCompiler.WriteResultAsync(pipe, new() { CompilationId = request.CompilationId, Status = VerificationStatus.Failed, Message = Message }).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines($"CAWD : error CAWD8003: {Message}")));
    }

    // Each part restarts the time limit, so the total transfer can exceed it. The first part ends within the length.
    [Test]
    public async Task TestResultInParts()
    {
        (int Code, string Output) = await RunAsync(async (pipe, request) =>
        {
            byte[] Frame = DataExchange.GetVerificationResultBytes(new() { CompilationId = request.CompilationId, Status = VerificationStatus.Verified }, truncate: false);
            Range[] PartList = [0..2, 2..6, 6..];

            await WriteReadyAsync(pipe).ConfigureAwait(false);

            foreach (Range Part in PartList)
            {
                await Task.Delay(300).ConfigureAwait(false);
                await FakeCompiler.WriteAsync(pipe, Frame[Part]).ConfigureAwait(false);
            }
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.Zero);
        Assert.That(Output, Is.EqualTo(Sample.Lines("Verification successful.")));
    }

    [TestCase(0)]
    [TestCase(2)]
    [TestCase(6)]
    public async Task TestTransferTimeout(int sentLength)
    {
        (int Code, string Output) = await RunAsync(async (pipe, request) =>
        {
            byte[] Frame = DataExchange.GetVerificationResultBytes(new() { CompilationId = request.CompilationId, Status = VerificationStatus.Verified }, truncate: false);
            await WriteReadyAsync(pipe).ConfigureAwait(false);
            await FakeCompiler.WriteAsync(pipe, Frame[..sentLength]).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Timeout));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8004: The CAWD compiler stopped sending the result.")));
    }

    [Test]
    public async Task TestBusyTimeout()
    {
        (int Code, string Output) = await RunAsync(async (pipe, _) =>
        {
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Received).ConfigureAwait(false);
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Busy).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Timeout));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8004: The CAWD compiler stopped reporting activity.")));
    }

    // Each Busy notification restarts the time limit, so the total wait can exceed it.
    [Test]
    public async Task TestBusyNotifications()
    {
        (int Code, string Output) = await RunAsync(async (pipe, request) =>
        {
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Received).ConfigureAwait(false);

            for (int i = 0; i < 4; i++)
            {
                await Task.Delay(200).ConfigureAwait(false);
                await FakeCompiler.WriteNotificationAsync(pipe, Notification.Busy).ConfigureAwait(false);
            }

            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Ready).ConfigureAwait(false);
            await FakeCompiler.WriteResultAsync(pipe, new() { CompilationId = request.CompilationId, Status = VerificationStatus.Verified }).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.Zero);
        Assert.That(Output, Is.EqualTo(Sample.Lines("Verification successful.")));
    }

    [Test]
    public async Task TestInvalidFrameLength()
    {
        (int Code, string Output) = await RunAsync(async (pipe, _) =>
        {
            await WriteReadyAsync(pipe).ConfigureAwait(false);
            await FakeCompiler.WriteCodeAsync(pipe, -1).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8003: The CAWD compiler sent an invalid result.")));
    }

    [Test]
    public async Task TestInvalidContent()
    {
        (int Code, string Output) = await RunAsync(async (pipe, _) =>
        {
            await WriteReadyAsync(pipe).ConfigureAwait(false);
            await FakeCompiler.WriteAsync(pipe, [3, 0, 0, 0, 0xFF, 0xFF, 0xFF]).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8003: The CAWD compiler sent an invalid result.")));
    }

    [Test]
    public async Task TestOtherCompilationId()
    {
        (int Code, string Output) = await RunAsync(async (pipe, request) =>
        {
            await WriteReadyAsync(pipe).ConfigureAwait(false);
            await FakeCompiler.WriteResultAsync(pipe, new() { CompilationId = request.CompilationId + 1, Status = VerificationStatus.Verified }).ConfigureAwait(false);
        }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8003: The CAWD compiler sent an invalid result.")));
    }

    // With a one-byte input buffer, writing the request waits until the server reads it, and fails when the server disconnects instead.
    [Test]
    public async Task TestSendFailure()
    {
        using TestProject Project = new(["/generatedfilesout:gen"]);
        _ = Project.Folder.WriteText(@"gen\Generator\Large.cs", new string('/', 10000));
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        Task ServerTask = RunDisconnectingServerAsync(Host.GetPipeName(0));

        int Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);
        await ServerTask.ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.CannotFindCompiler));
        Assert.That(Console.OutText, Does.StartWith("CAWD : error CAWD8002: The code base could not be sent to the CAWD compiler: "));
    }

    private static async Task<(int Code, string Output)> RunAsync(Func<Stream, BufferBlock, Task> script)
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        FakeCompiler Compiler = new(Host.GetPipeName(0), script);

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        return (Code, Console.OutText);
    }

    private static async Task WriteReadyAsync(Stream pipe)
    {
        await FakeCompiler.WriteNotificationAsync(pipe, Notification.Received).ConfigureAwait(false);
        await FakeCompiler.WriteNotificationAsync(pipe, Notification.Ready).ConfigureAwait(false);
    }

    // The server is created before the first await, so that it exists when the builder looks for a pipe.
    private static async Task RunDisconnectingServerAsync(string pipeName)
    {
        using NamedPipeServerStream Server = new(pipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, inBufferSize: 1, outBufferSize: 1);
        await Server.WaitForConnectionAsync().ConfigureAwait(false);
        await Task.Delay(100).ConfigureAwait(false);
        Server.Disconnect();
    }

    private static async Task CloseAsync(Stream pipe)
        => await pipe.DisposeAsync().ConfigureAwait(false);
}
