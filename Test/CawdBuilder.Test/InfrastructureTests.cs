namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Globalization;
using System.IO;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using NUnit.Framework;

[TestFixture]
internal sealed class InfrastructureTests
{
    [Test]
    public void TestCompilerHostTimings()
    {
        CompilerHost Host = CompilerHost.Instance;

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Host.ConnectionTimeout, Is.EqualTo(TimeSpan.FromSeconds(10)));
        Assert.That(Host.RetryDelay, Is.EqualTo(TimeSpan.FromMilliseconds(100)));
        Assert.That(Host.BusyTimeout, Is.EqualTo(TimeSpan.FromSeconds(Constants.BusyInterval * 10)));
        Assert.That(Host.TransferTimeout, Is.EqualTo(TimeSpan.FromSeconds(Constants.TransferTimeout)));
    }

    [Test]
    public void TestCompilerHostForwarding()
    {
        CompilerHost Host = CompilerHost.Instance;
        bool IsRunning = Host.IsCompilerRunning();

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsRunning, Is.EqualTo(CompilerLifeCycle.IsCompilerRunning()));
        Assert.That(Host.GetPipeName(3), Is.EqualTo(PipeFormat.GetPipeName(3)));

        // An empty path is rejected by the interface before any process is started.
        Assert.That(() => Host.StartCompiler(string.Empty, 0, 0, 0), Throws.ArgumentException);
    }

    [Test]
    public void TestApplicationServices()
    {
        TestCompilerHost Host = new();
        ApplicationServices Services = new(Host);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Services.GetService(typeof(ICompilerHost)), Is.SameAs(Host));
        Assert.That(Services.GetService(typeof(string)), Is.Null);
    }

    [Test]
    public void TestBuilderExceptionConstructors()
    {
        const string Message = "Message.";

        IOException Inner = new();
        BuilderException Default = new();
        BuilderException WithMessage = new(Message);
        BuilderException WithInner = new(Message, Inner);
        BuilderException WithCode = new(ExitCode.Timeout, Message);
        BuilderException WithDefaultMessages = new(ExitCode.Timeout, messages: default);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Default.Code, Is.EqualTo(ExitCode.Failure));
        Assert.That(Default.Messages, Is.Empty);
        Assert.That(WithMessage.Messages, Is.EqualTo([Message]));
        Assert.That(WithInner.InnerException, Is.SameAs(Inner));
        Assert.That(WithInner.Messages, Is.EqualTo([Message]));
        Assert.That(WithCode.Code, Is.EqualTo(ExitCode.Timeout));
        Assert.That(WithCode.Message, Is.EqualTo(Message));
        Assert.That(WithDefaultMessages.Messages, Is.Empty);
    }

    // NonParallelizable is required because the test accesses the global console.
    [Test]
    [NonParallelizable]
    public async Task TestMain()
    {
        TextWriter OriginalOut = Console.Out;
        using StringWriter Out = new(CultureInfo.InvariantCulture);
        int Code;

        try
        {
            Console.SetOut(Out);
            Code = await Program.Main(["--unknown"]).ConfigureAwait(false);
        }
        finally
        {
            Console.SetOut(OriginalOut);
        }

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.InvalidCommandLine));
        Assert.That(Out.ToString(), Does.StartWith("CAWD : error CAWD8001: "));
    }
}
