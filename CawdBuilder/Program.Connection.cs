namespace CSharpV.Cawd.Builder;

using System;
using System.Diagnostics;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;

/// <content>
/// Contains the operations that open a pipe to the compiler.
/// </content>
internal partial class Program
{
    /// <summary>
    /// The options of the client end of a pipe: asynchronous, so that waiting can be canceled, and limited to a compiler run by the same user.
    /// </summary>
    internal const PipeOptions ClientPipeOptions = PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly;

    // While the compiler is running, the pipes exist but are all used by other clients: the builder waits with no time limit.
    private async Task<NamedPipeClientStream> OpenPipeAsync(CancellationToken cancellationToken)
    {
        int EffectivePipeCount = GetEffectivePipeCount(PipeCount);
        Stopwatch NotRunningWatch = Stopwatch.StartNew();

        while (true)
        {
            if (TryOpenAnyPipe(EffectivePipeCount) is NamedPipeClientStream Pipe)
                return Pipe;

            if (host.IsCompilerRunning())
                NotRunningWatch.Restart();

            // Stryker disable once Equality : > and >= differ only when the elapsed time equals the timeout to the tick, which no test can arrange.
            else if (NotRunningWatch.Elapsed >= host.ConnectionTimeout)
                throw new BuilderException(ExitCode.CannotFindCompiler, "No connection to the CAWD compiler could be opened.");

            await Task.Delay(host.RetryDelay, cancellationToken).ConfigureAwait(false);
        }
    }

    // The compiler ignores a pipe count out of range, and uses its default.
    private static int GetEffectivePipeCount(int pipeCount)
        => pipeCount is >= 1 and <= Constants.MaxPipeCount ? pipeCount : Constants.DefaultPipeCount;

    private NamedPipeClientStream? TryOpenAnyPipe(int pipeCount)
    {
        NamedPipeClientStream? Pipe = null;

        for (int i = 0; i < pipeCount && Pipe is null; i++)
            Pipe = TryOpenPipe(host.GetPipeName(i));

        return Pipe;
    }

    // A pipe that doesn't exist, or whose single instance is connected to another client, can't be opened without waiting.
    private static NamedPipeClientStream? TryOpenPipe(string pipeName)
    {
        NamedPipeClientStream Pipe = new(".", pipeName, PipeDirection.InOut, ClientPipeOptions);

        // Stryker disable once Block : removing the catch block only removes the call to Dispose, which has no observable effect.
        try
        {
            Pipe.Connect(timeout: 0);
            return Pipe;
        }
        catch (Exception args) when (args is TimeoutException or IOException or UnauthorizedAccessException)
        {
            // Stryker disable once Statement : after a failed Connect, the stream holds no handle, so disposing it has no observable effect.
            Pipe.Dispose();
            return null;
        }
    }
}
