namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using Microsoft.CodeAnalysis.CSharp;
using NUnit.Framework;

[TestFixture]
internal sealed class RequestTests
{
    [Test]
    public async Task TestRequestContent()
    {
        using TestProject Project = new();
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        FakeCompiler Compiler = new(Host.GetPipeName(0), FakeCompiler.Answer(new() { Status = VerificationStatus.Verified }));

        await using (Compiler.ConfigureAwait(false))
            _ = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        CodeBase Sent = Serializer.DeserializeCodeBase(Compiler.Request.Data);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Compiler.Request.IsSupported, Is.True);
        Assert.That(Compiler.Request.CompilationId, Is.EqualTo(CompilationIdProvider.GetCompilationId(Project.ProjectPath, Sample.IntermediateOutputPath, Program.ClientName)));
        Assert.That(Sent.Projects.Single().ProjectFilePath, Is.EqualTo(Project.ProjectPath));
        Assert.That(Sent.Projects.Single().SourceFiles.Single().FilePath, Is.EqualTo(Project.Folder.GetPath(Sample.SourceFileName)));
    }

    [Test]
    public void TestClientName()
    {
        const string Prefix = "builder-";
        string ClientName = Program.ClientName;

        Assert.That(ClientName, Does.StartWith(Prefix));

        bool IsValidGuid = Guid.TryParseExact(ClientName[Prefix.Length..], "D", out Guid Suffix);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(IsValidGuid, Is.True);
        Assert.That(Suffix, Is.Not.EqualTo(Guid.Empty));
    }

    // The request is several times larger than the buffer of the pipe, so that the compiler reads it in several parts.
    [Test]
    public async Task TestLargeCodeBase()
    {
        const string GeneratedFileName = @"gen\Generator\Large.cs";
        string Text = new('/', 3 * Constants.PipeSize);

        using TestProject Project = new(["/generatedfilesout:gen"]);
        string GeneratedFilePath = Project.Folder.WriteText(GeneratedFileName, Text);
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        FakeCompiler Compiler = new(Host.GetPipeName(0), FakeCompiler.Answer(new() { Status = VerificationStatus.Verified }));

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        SourceFile Generated = Serializer.DeserializeCodeBase(Compiler.Request.Data).Projects.Single().SourceFiles[^1];

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.Zero);
        Assert.That(Compiler.Request.Data, Has.Length.GreaterThan(Constants.PipeSize));
        Assert.That(Generated.FilePath, Is.EqualTo(GeneratedFilePath));
        Assert.That(Generated.Text, Is.EqualTo(Text));
    }

    [Test]
    public void TestRequestAtMaximumSize()
    {
        using TestProject Project = new();
        CodeBase CodeBase = CreateCodeBase(Project);
        int FrameSize = Constants.RequestHeaderSize + Serializer.SerializeCodeBase(CodeBase).Length;

        byte[] Request = Program.PrepareRequest(CodeBase, compilationId: 1, FrameSize);

        Assert.That(Request, Has.Length.EqualTo(FrameSize));
    }

    [Test]
    public void TestRequestTooLarge()
    {
        using TestProject Project = new();
        CodeBase CodeBase = CreateCodeBase(Project);
        int FrameSize = Constants.RequestHeaderSize + Serializer.SerializeCodeBase(CodeBase).Length;
        string Expected = string.Create(CultureInfo.InvariantCulture, $"The code base is too large to be verified ({FrameSize} bytes, the maximum is {FrameSize - 1} bytes).");

        Assert.That(
            () => Program.PrepareRequest(CodeBase, compilationId: 1, FrameSize - 1),
            Throws.TypeOf<BuilderException>()
                .With.Message.EqualTo(Expected)
                .And.With.Property(nameof(BuilderException.Code)).EqualTo(ExitCode.CodeBaseTooLarge));
    }

    [Test]
    public async Task TestUnreadableSourceFile()
    {
        using TestProject Project = new(["Missing.cs"]);
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };

        int Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.Failure));
        Assert.That(Console.OutText, Does.StartWith("CAWD : error CAWD8003: The CAWD builder failed: "));
    }

    private static CodeBase CreateCodeBase(TestProject project)
    {
        CSharpCommandLineArguments Arguments = CSharpCommandLineParser.Default.Parse(TestProject.DefaultArguments, project.Folder.Root, sdkDirectory: null);
        return CodeBaseFactory.Create(Arguments, project.ProjectPath, project.Folder.Root);
    }

}
