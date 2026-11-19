namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis;
using NUnit.Framework;

[TestFixture]
internal sealed class DisplayTests
{
    private const string FilePath = @"C:\src\Foo.cs";

    [Test]
    public async Task TestVerified()
    {
        (int Code, string Output) = await RunAsync(new() { Status = VerificationStatus.Verified }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.Zero);
        Assert.That(Output, Is.EqualTo(Sample.Lines("Verification successful.")));
    }

    [Test]
    public async Task TestDiagnosticFormats()
    {
        VerificationResult Result = new()
        {
            Status = VerificationStatus.Verified,
            Diagnostics =
            [
                CreateDiagnostic("CAWD9001", DiagnosticSeverity.Warning, "A postcondition\r\nmight\nnot\rhold.", Located(11, 8, 11, 29)) with
                {
                    RelatedLocations =
                    [
                        new() { Message = "This is the postcondition.", Location = Located(7, 16, 7, 39) },
                        new() { Message = "This has no location.", Location = SourceSpan.Empty },
                    ],
                },
                CreateDiagnostic("CAWD9002", DiagnosticSeverity.Info, "Not displayed.", Located(0, 0, 0, 1)),
                CreateDiagnostic("CAWD9003", DiagnosticSeverity.Hidden, "Not displayed.", Located(0, 0, 0, 1)),
                CreateDiagnostic("CAWD9005", (DiagnosticSeverity)42, "Not displayed.", Located(0, 0, 0, 1)),
                CreateDiagnostic("CAWD9004", DiagnosticSeverity.Warning, "No location.", SourceSpan.Empty),
            ],
        };

        (int Code, string Output) = await RunAsync(Result).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.Zero);
        Assert.That(Output, Is.EqualTo(Sample.Lines(
            @"C:\src\Foo.cs(12,9,12,30): warning CAWD9001: A postcondition might not hold. Related: C:\src\Foo.cs(8,17,8,40): This is the postcondition. Related: This has no location.",
            "CAWD : warning CAWD9004: No location.",
            "Verification successful.")));
    }

    [Test]
    public async Task TestVerificationErrors()
    {
        VerificationResult Result = new()
        {
            Status = VerificationStatus.VerificationErrors,
            Diagnostics =
            [
                CreateDiagnostic("CAWD9001", DiagnosticSeverity.Error, "A postcondition might not hold.", Located(0, 0, 0, 1)),
                CreateDiagnostic("CAWD9002", DiagnosticSeverity.Error, "A precondition might not hold.", Located(1, 0, 1, 1)),
            ],
        };

        (int Code, string Output) = await RunAsync(Result).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.VerificationErrors));
        Assert.That(Output, Is.EqualTo(Sample.Lines(
            @"C:\src\Foo.cs(1,1,1,2): error CAWD9001: A postcondition might not hold.",
            @"C:\src\Foo.cs(2,1,2,2): error CAWD9002: A precondition might not hold.")));
    }

    // A diagnostic that is not displayed doesn't count as the error the user must see.
    [Test]
    public async Task TestUnlistedErrorsWithInfo()
    {
        VerificationResult Result = new()
        {
            Status = VerificationStatus.VerificationErrors,
            Diagnostics = [CreateDiagnostic("CAWD9001", DiagnosticSeverity.Info, "Not displayed.", Located(0, 0, 0, 1))],
        };

        (int Code, string Output) = await RunAsync(Result).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.VerificationErrors));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8005: The verification found errors, but the result doesn't list them.")));
    }

    [TestCase(VerificationStatus.VerificationErrors, ExitCode.VerificationErrors, "CAWD : error CAWD8005: The verification found errors, but the result doesn't list them.")]
    [TestCase(VerificationStatus.Unsupported, ExitCode.Unsupported, "CAWD : error CAWD8008: The code base uses unsupported features, but the result doesn't list them.")]
    public async Task TestUnlistedErrors(VerificationStatus status, ExitCode expectedCode, string expectedError)
    {
        VerificationResult Result = new()
        {
            Status = status,
            Diagnostics = [CreateDiagnostic("CAWD9001", DiagnosticSeverity.Warning, "Only a warning.", SourceSpan.Empty)],
        };

        (int Code, string Output) = await RunAsync(Result).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)expectedCode));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : warning CAWD9001: Only a warning.", expectedError)));
    }

    [Test]
    public async Task TestUnsupported()
    {
        VerificationResult Result = new()
        {
            Status = VerificationStatus.Unsupported,
            Diagnostics = [CreateDiagnostic("CAWD4002", DiagnosticSeverity.Error, "This feature is not supported.", SourceSpan.Empty)],
        };

        (int Code, string Output) = await RunAsync(Result).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Unsupported));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD4002: This feature is not supported.")));
    }

    [TestCase(VerificationStatus.InvalidCodeBase, ExitCode.InvalidCodeBase, "CAWD8009")]
    [TestCase(VerificationStatus.Failed, ExitCode.Failure, "CAWD8003")]
    public async Task TestStatusMessage(VerificationStatus status, ExitCode expectedCode, string expectedId)
    {
        const string Message = "The file has\nchanged.";

        (int Code, string Output) = await RunAsync(new() { Status = status, Message = Message }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)expectedCode));
        Assert.That(Output, Is.EqualTo(Sample.Lines($"CAWD : error {expectedId}: The file has changed.")));
    }

    [Test]
    public async Task TestUnknownStatus()
    {
        (int Code, string Output) = await RunAsync(new() { Status = (VerificationStatus)42 }).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Output, Is.EqualTo(Sample.Lines("CAWD : error CAWD8003: The verification result has an unknown status: 42.")));
    }

    [TestCase(ExitCode.InvalidCommandLine, "CAWD8001")]
    [TestCase(ExitCode.InvalidCodeBase, "CAWD8009")]
    public void TestErrorId(ExitCode code, string expected)
        => Assert.That(MessageWriter.GetErrorId(code), Is.EqualTo(expected));

    private static async Task<(int Code, string Output)> RunAsync(VerificationResult result)
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        FakeCompiler Compiler = new(Host.GetPipeName(0), FakeCompiler.Answer(result));

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        return (Code, Console.OutText);
    }

    private static VerificationDiagnostic CreateDiagnostic(string id, DiagnosticSeverity severity, string message, SourceSpan location)
        => new() { Id = id, Severity = severity, Message = message, Location = location };

    private static SourceSpan Located(int line, int character, int endLine, int endCharacter)
        => new() { FilePath = FilePath, LineSpan = new(new(line, character), new(endLine, endCharacter)) };
}
