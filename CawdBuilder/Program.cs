namespace CSharpV.Cawd.Builder;

using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using McMaster.Extensions.CommandLineUtils;
using Microsoft.CodeAnalysis.CSharp;

/// <content>
/// Contains the execution of the application.
/// </content>
internal partial class Program
{
    /// <summary>
    /// Executes the application after the command line has been parsed.
    /// </summary>
    /// <param name="console">The console that receives the output of the application.</param>
    /// <param name="cancellationToken">The token canceled when the user presses Ctrl+C.</param>
    /// <returns>The exit code: zero if no error occurred; otherwise, the code of the error.</returns>
    internal async Task<int> OnExecuteAsync(IConsole console, CancellationToken cancellationToken)
    {
        MessageWriter Writer = new(console.Out);
        return (int)await ExecuteAsync(Writer, cancellationToken).ConfigureAwait(false);
    }

    // The specification requires the exceptions that the operations don't handle to be reported as a failure.
    private async Task<ExitCode> ExecuteAsync(MessageWriter writer, CancellationToken cancellationToken)
    {
        try
        {
            VerificationResult Result = await VerifyAsync(cancellationToken).ConfigureAwait(false);
            return DisplayResult(writer, Result);
        }
        catch (BuilderException args)
        {
            foreach (string Message in args.Messages)
                writer.WriteError(args.Code, Message);

            return args.Code;
        }
        catch (OperationCanceledException) when (cancellationToken.IsCancellationRequested)
        {
            return ExitCode.Canceled;
        }
        catch (Exception args) when (args is not OutOfMemoryException)
        {
            writer.WriteError(ExitCode.Failure, $"The CAWD builder failed: {args.Message}");
            return ExitCode.Failure;
        }
    }

    // The data is prepared before a pipe is opened, so that the builder doesn't hold a pipe while it reads the files of the code base.
    // The pipe is closed before the result is displayed, since the compiler waits for the client to disconnect before reusing it.
    private async Task<VerificationResult> VerifyAsync(CancellationToken cancellationToken)
    {
        string BaseDirectory = GetBaseDirectory(ProjectPath);
        CSharpCommandLineArguments Arguments = ArgumentsReader.Read(ArgumentsPath, BaseDirectory);

        StartCompiler();

        long CompilationId = CompilationIdProvider.GetCompilationId(ProjectPath, IntermediateOutputPath, ClientName);
        CodeBase CodeBase = CodeBaseFactory.Create(Arguments, ProjectPath, BaseDirectory);
        byte[] Request = PrepareRequest(CodeBase, CompilationId);

        using NamedPipeClientStream Pipe = await OpenPipeAsync(cancellationToken).ConfigureAwait(false);
        await SendAsync(Pipe, Request, cancellationToken).ConfigureAwait(false);
        await WaitForReceivedAsync(Pipe, cancellationToken).ConfigureAwait(false);
        await WaitForReadyAsync(Pipe, cancellationToken).ConfigureAwait(false);

        return await ReceiveResultAsync(Pipe, CompilationId, cancellationToken).ConfigureAwait(false);
    }

    private static string GetBaseDirectory(string projectPath)
        => Path.GetDirectoryName(Path.GetFullPath(projectPath)) ?? Environment.CurrentDirectory;
}
