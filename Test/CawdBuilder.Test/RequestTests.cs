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

    // The size of the generated file is adjusted so that the request fills the pipe exactly.
    [Test]
    public async Task TestCodeBaseAtMaximumSize()
    {
        const string GeneratedFileName = @"gen\Generator\Large.cs";
        const int InitialLength = 50000;

        using TestProject Project = new(["/generatedfilesout:gen"]);
        _ = Project.Folder.WriteText(GeneratedFileName, new string('/', InitialLength));
        int InitialRequestLength = GetRequestLength(Project);
        _ = Project.Folder.WriteText(GeneratedFileName, new string('/', InitialLength + Constants.PipeSize - InitialRequestLength));
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };
        FakeCompiler Compiler = new(Host.GetPipeName(0), FakeCompiler.Answer(new() { Status = VerificationStatus.Verified }));

        int Code;
        await using (Compiler.ConfigureAwait(false))
            Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(GetRequestLength(Project), Is.EqualTo(Constants.PipeSize));
        Assert.That(Code, Is.Zero);
    }

    [Test]
    public async Task TestCodeBaseTooLarge()
    {
        using TestProject Project = new(["/generatedfilesout:gen"]);
        _ = Project.Folder.WriteText(@"gen\Generator\Large.cs", new string('/', Constants.PipeSize));
        using TestConsole Console = new();
        TestCompilerHost Host = new() { IsRunning = true };

        int Code = await Program.RunAsync(Console, Host, Project.BuilderArguments).ConfigureAwait(false);
        string Prefix = string.Create(CultureInfo.InvariantCulture, $"CAWD : error CAWD8007: The code base is too large to be verified (");
        string Suffix = string.Create(CultureInfo.InvariantCulture, $" bytes, the maximum is {Constants.PipeSize} bytes).{Environment.NewLine}");

        using IDisposable Scope = Assert.EnterMultipleScope();
        Assert.That(Code, Is.EqualTo((int)ExitCode.CodeBaseTooLarge));
        Assert.That(Console.OutText, Does.StartWith(Prefix).And.EndWith(Suffix));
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

    // Builds the request as the builder does. The compilation ID has a fixed size, so its value doesn't matter.
    private static int GetRequestLength(TestProject project)
    {
        CSharpCommandLineArguments Arguments = CSharpCommandLineParser.Default.Parse([.. TestProject.DefaultArguments, "/generatedfilesout:gen"], project.Folder.Root, sdkDirectory: null);
        CodeBase CodeBase = CodeBaseFactory.Create(Arguments, project.ProjectPath, project.Folder.Root);
        BufferBlock Block = BufferBlock.Default with { Data = Serializer.SerializeCodeBase(CodeBase) };
        return DataExchange.GetBufferBlockBytes(Block).Length;
    }
}
