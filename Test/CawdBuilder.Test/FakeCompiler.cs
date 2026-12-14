namespace CSharpV.Cawd.Builder.Test;

using System;
using System.IO;
using System.IO.Pipes;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;

// Serves one client on a real named pipe: reads its request, then runs a script that writes the answer.
internal sealed class FakeCompiler : IAsyncDisposable
{
    #region Init
    public FakeCompiler(string pipeName, Func<Stream, BufferBlock, Task> script, bool isClosedAfterScript = false)
        : this(pipeName, TimeSpan.Zero, script, isClosedAfterScript)
    {
    }

    public FakeCompiler(string pipeName, TimeSpan startDelay, Func<Stream, BufferBlock, Task> script, bool isClosedAfterScript = false)
    {
        PipeName = pipeName;
        Script = script;
        IsClosedAfterScript = isClosedAfterScript;
        RunTask = RunAsync(startDelay);
    }
    #endregion

    #region Properties
    public BufferBlock Request { get; private set; } = BufferBlock.Default;

    public bool IsRequestRead { get; private set; }
    #endregion

    public static async Task WriteNotificationAsync(Stream pipe, Notification notification)
        => await WriteAsync(pipe, DataExchange.GetNotificationBytes(notification)).ConfigureAwait(false);

    public static async Task WriteCodeAsync(Stream pipe, int code)
        => await WriteAsync(pipe, BitConverter.GetBytes(code)).ConfigureAwait(false);

    public static async Task WriteResultAsync(Stream pipe, VerificationResult result)
        => await WriteAsync(pipe, DataExchange.GetVerificationResultBytes(result, truncate: false)).ConfigureAwait(false);

    public static async Task WriteAsync(Stream pipe, byte[] bytes)
    {
        await pipe.WriteAsync(bytes).ConfigureAwait(false);
        await pipe.FlushAsync().ConfigureAwait(false);
    }

    // Writes Received and Ready, then the result of the script, with the compilation ID of the request.
    public static Func<Stream, BufferBlock, Task> Answer(VerificationResult result)
        => async (pipe, request) =>
        {
            await WriteNotificationAsync(pipe, Notification.Received).ConfigureAwait(false);
            await WriteNotificationAsync(pipe, Notification.Ready).ConfigureAwait(false);
            await WriteResultAsync(pipe, result with { CompilationId = request.CompilationId }).ConfigureAwait(false);
        };

    // Waits until the client closes its end of the pipe.
    public static async Task WaitForDisconnectAsync(Stream pipe)
    {
        byte[] Buffer = new byte[1];

        try
        {
            while (await pipe.ReadAsync(Buffer).ConfigureAwait(false) > 0)
            {
            }
        }
        catch (IOException)
        {
        }
    }

    public async ValueTask DisposeAsync()
    {
        try
        {
            await RunTask.WaitAsync(TimeSpan.FromSeconds(10)).ConfigureAwait(false);
        }
        catch (Exception args) when (args is IOException or TimeoutException or ObjectDisposedException or OperationCanceledException or InvalidDataException)
        {
        }
    }

    private async Task RunAsync(TimeSpan startDelay)
    {
        if (startDelay > TimeSpan.Zero)
            await Task.Delay(startDelay).ConfigureAwait(false);

        using NamedPipeServerStream Server = new(PipeName, PipeDirection.InOut, 1, PipeTransmissionMode.Byte, PipeOptions.Asynchronous | PipeOptions.CurrentUserOnly, Constants.PipeSize, Constants.PipeSize);

        using CancellationTokenSource TimeoutSource = new(TimeSpan.FromSeconds(10));
        await Server.WaitForConnectionAsync(TimeoutSource.Token).ConfigureAwait(false);

        Request = await ReadRequestAsync(Server).ConfigureAwait(false);
        IsRequestRead = true;

        await Script(Server, Request).ConfigureAwait(false);

        if (!IsClosedAfterScript)
            await WaitForDisconnectAsync(Server).ConfigureAwait(false);
    }

    private static async Task<BufferBlock> ReadRequestAsync(Stream pipe)
    {
        byte[] Header = new byte[Constants.FrameHeaderSize];
        await pipe.ReadExactlyAsync(Header).ConfigureAwait(false);

        if (!DataExchange.TryGetFrameLength(Header, isRequest: true, out int Length))
            throw new InvalidDataException("The request has an invalid length.");

        byte[] Frame = new byte[Constants.FrameHeaderSize + Length];
        Header.CopyTo(Frame, 0);
        await pipe.ReadExactlyAsync(Frame.AsMemory(Constants.FrameHeaderSize)).ConfigureAwait(false);

        return DataExchange.ToBufferBlock(Frame);
    }

    private readonly string PipeName;
    private readonly Func<Stream, BufferBlock, Task> Script;
    private readonly bool IsClosedAfterScript;
    private readonly Task RunTask;
}
