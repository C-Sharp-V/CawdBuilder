namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using NUnit.Framework;

[TestFixture]
internal sealed class CancellationTests
{
    [Test]
    public async Task TestCancelWhileWaitingForReceived()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        FakeCompiler Compiler = new(Host.GetPipeName(0), (_, _) =>
        {
            _ = Console.PressCancelKey(ConsoleSpecialKey.ControlC);
            return Task.CompletedTask;
        });

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Canceled));
        Assert.That(Console.OutText, Is.Empty);
    }

    [Test]
    public async Task TestCancelWhileWaitingForReady()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true, BusyTimeout = TimeSpan.FromSeconds(10) };
        FakeCompiler Compiler = new(Host.GetPipeName(0), async (pipe, request) =>
        {
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Received).ConfigureAwait(false);
            await Task.Delay(100).ConfigureAwait(false);
            _ = Console.PressCancelKey(ConsoleSpecialKey.ControlC);
        });

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Canceled));
        Assert.That(Console.OutText, Is.Empty);
    }

    [Test]
    public async Task TestCancelWhileReceivingResult()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true, TransferTimeout = TimeSpan.FromSeconds(10) };
        FakeCompiler Compiler = new(Host.GetPipeName(0), async (pipe, request) =>
        {
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Received).ConfigureAwait(false);
            await FakeCompiler.WriteNotificationAsync(pipe, Notification.Ready).ConfigureAwait(false);
            await FakeCompiler.WriteAsync(pipe, [100, 0, 0, 0, 1, 2, 3]).ConfigureAwait(false);
            await Task.Delay(100).ConfigureAwait(false);
            _ = Console.PressCancelKey(ConsoleSpecialKey.ControlC);
        });

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Canceled));
        Assert.That(Console.OutText, Is.Empty);
    }

    [Test]
    public void TestCancelKeyHandler()
    {
        using TestConsole Console = new();
        bool IsBreakIntercepted;
        bool IsFirstIntercepted;
        bool IsSecondIntercepted;
        bool IsCancellationRequested;

        using (CancelKeyHandler Handler = new(Console))
        {
            IsBreakIntercepted = Console.PressCancelKey(ConsoleSpecialKey.ControlBreak);
            IsFirstIntercepted = Console.PressCancelKey(ConsoleSpecialKey.ControlC);
            IsSecondIntercepted = Console.PressCancelKey(ConsoleSpecialKey.ControlC);
            IsCancellationRequested = Handler.Token.IsCancellationRequested;
        }

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsBreakIntercepted, Is.False);
        Assert.That(IsFirstIntercepted, Is.True);
        Assert.That(IsSecondIntercepted, Is.False);
        Assert.That(IsCancellationRequested, Is.True);
        Assert.That(Console.HandlerCount, Is.Zero);
    }

    [Test]
    public void TestCancelKeyAfterDispose()
    {
        using TestConsole Console = new() { IsRemoveIgnored = true };

        using (new CancelKeyHandler(Console))
        {
        }

        bool IsIntercepted = Console.PressCancelKey(ConsoleSpecialKey.ControlC);

        Assert.That(IsIntercepted, Is.False);
    }

    [Test]
    public void TestCancelKeyHandlerDisposesSource()
    {
        using TestConsole Console = new();
        CancellationToken Token;

        using (CancelKeyHandler Handler = new(Console))
            Token = Handler.Token;

        Assert.That(() => Token.WaitHandle, Throws.TypeOf<ObjectDisposedException>());
    }
}
