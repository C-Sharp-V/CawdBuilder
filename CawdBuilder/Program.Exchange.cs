namespace CSharpV.Cawd.Builder;

using System;
using System.Buffers.Binary;
using System.Globalization;
using System.IO;
using System.Threading;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using CSharpV.StrykerTools;

/// <content>
/// Contains the exchange of the request, the notifications and the result with the compiler.
/// </content>
internal partial class Program
{
    private const int NotificationSize = 4;

    // A request larger than the buffer of the pipe is written as the compiler reads it, which only starts when a compilation thread grabs the request: there is no time limit.
    private static async Task SendAsync(Stream pipe, byte[] request, CancellationToken cancellationToken)
    {
        try
        {
            await pipe.WriteAsync(request, cancellationToken).ConfigureAwait(false);
            await pipe.FlushAsync(cancellationToken).ConfigureAwait(false);
        }
        catch (IOException args)
        {
            throw new BuilderException(ExitCode.CannotFindCompiler, $"The code base could not be sent to the CAWD compiler: {args.Message}");
        }
    }

    // There is no time limit: the builder waits until the compiler starts working on the request, or until the user cancels the build.
    private static async Task WaitForReceivedAsync(Stream pipe, CancellationToken cancellationToken)
    {
        byte[] Buffer = await ReadNotificationAsync(pipe, cancellationToken).ConfigureAwait(false);
        Notification Decoded = DecodeNotification(Buffer);

        if (Decoded == Notification.Received)
            return;

        throw Decoded == Notification.Rejected
            ? new BuilderException("The running CAWD compiler doesn't support this version of the builder. It was started by a project that uses another version of the CAWD packages, and stops after it has been inactive for some time. Build again once it has stopped.")
            : UnexpectedNotification(Buffer);
    }

    // Busy notifications only show that the compiler is still working, and the compiler can send Ready with no Busy before.
    private async Task WaitForReadyAsync(Stream pipe, CancellationToken cancellationToken)
    {
        Notification Decoded;

        do
        {
            byte[] Buffer = await ReadActivityNotificationAsync(pipe, cancellationToken).ConfigureAwait(false);
            Decoded = DecodeNotification(Buffer);

            if (Decoded is not Notification.Busy and not Notification.Ready)
                throw UnexpectedNotification(Buffer);
        }
        while (Decoded == Notification.Busy);
    }

    // The time limit counts from the previous notification, Received or Busy.
    private async Task<byte[]> ReadActivityNotificationAsync(Stream pipe, CancellationToken cancellationToken)
    {
        using CancellationTokenSource TimeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        TimeoutSource.CancelAfter(host.BusyTimeout);

        try
        {
            return await ReadNotificationAsync(pipe, TimeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BuilderException(ExitCode.Timeout, "The CAWD compiler stopped reporting activity.");
        }
    }

    private async Task<VerificationResult> ReceiveResultAsync(Stream pipe, long compilationId, CancellationToken cancellationToken)
    {
        byte[] Header = new byte[Constants.FrameHeaderSize];
        await ReadTransferAsync(pipe, Header, cancellationToken).ConfigureAwait(false);

        // With true, only the frames shorter than a request header would be rejected, and no valid result is that short.
        bool IsValidLength = DataExchange.TryGetFrameLength(Header, isRequest: Always.False, out int Length);

        if (IsValidLength)
        {
            byte[] Frame = await ReadFrameAsync(pipe, Header, Length, cancellationToken).ConfigureAwait(false);
            VerificationResult Result = ToVerificationResult(Frame);

            if (Result.CompilationId == compilationId)
                return Result;
        }

        throw InvalidResult();
    }

    // The buffer grows as the bytes arrive, rather than being allocated with the length of the frame, so that a corrupted length doesn't cause a large allocation.
    private async Task<byte[]> ReadFrameAsync(Stream pipe, byte[] header, int length, CancellationToken cancellationToken)
    {
        int FrameSize = Constants.FrameHeaderSize + length;
        byte[] Frame = new byte[Math.Min(FrameSize, Constants.PipeSize)];
        int Position = Constants.FrameHeaderSize;

        header.CopyTo(Frame, 0);

        while (Position < FrameSize)
        {
            if (Position == Frame.Length)
                Array.Resize(ref Frame, (int)Math.Min(2L * Frame.Length, FrameSize));

            Position += await ReadPartAsync(pipe, Frame.AsMemory(Position), cancellationToken).ConfigureAwait(false);
        }

        return Frame;
    }

    private async Task ReadTransferAsync(Stream pipe, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        int Position = 0;

        while (Position < buffer.Length)
            Position += await ReadPartAsync(pipe, buffer[Position..], cancellationToken).ConfigureAwait(false);
    }

    // The result can arrive in several parts. The time limit counts from the Ready notification, then from each part.
    private async Task<int> ReadPartAsync(Stream pipe, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        using CancellationTokenSource TimeoutSource = CancellationTokenSource.CreateLinkedTokenSource(cancellationToken);
        TimeoutSource.CancelAfter(host.TransferTimeout);

        try
        {
            return await ReadAtLeastOneAsync(pipe, buffer, TimeoutSource.Token).ConfigureAwait(false);
        }
        catch (OperationCanceledException) when (!cancellationToken.IsCancellationRequested)
        {
            throw new BuilderException(ExitCode.Timeout, "The CAWD compiler stopped sending the result.");
        }
    }

    // A pipe closed before a byte is read throws EndOfStreamException, which is an IOException.
    private static async Task<int> ReadAtLeastOneAsync(Stream pipe, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        try
        {
            return await pipe.ReadAtLeastAsync(buffer, minimumBytes: 1, throwOnEndOfStream: true, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw ClosedUnexpectedly();
        }
    }

    private static VerificationResult ToVerificationResult(byte[] frame)
    {
        try
        {
            return DataExchange.ToVerificationResult(frame);
        }
        catch (InvalidDataException)
        {
            throw InvalidResult();
        }
    }

    private static async Task<byte[]> ReadNotificationAsync(Stream pipe, CancellationToken cancellationToken)
    {
        byte[] Buffer = new byte[NotificationSize];
        await ReadExactlyAsync(pipe, Buffer, cancellationToken).ConfigureAwait(false);
        return Buffer;
    }

    // A pipe closed before all the bytes are read throws EndOfStreamException, which is an IOException.
    private static async Task ReadExactlyAsync(Stream pipe, Memory<byte> buffer, CancellationToken cancellationToken)
    {
        try
        {
            await pipe.ReadExactlyAsync(buffer, cancellationToken).ConfigureAwait(false);
        }
        catch (IOException)
        {
            throw ClosedUnexpectedly();
        }
    }

    private static Notification DecodeNotification(byte[] buffer)
        => DataExchange.TryGetNotification(buffer, out Notification Decoded) ? Decoded : Notification.None;

    // The code itself is displayed, since a code that TryGetNotification doesn't know is decoded as None.
    private static BuilderException UnexpectedNotification(byte[] buffer)
    {
        int Code = BinaryPrimitives.ReadInt32LittleEndian(buffer);
        return new BuilderException(string.Create(CultureInfo.InvariantCulture, $"The CAWD compiler sent an unexpected notification: {Code}."));
    }

    private static BuilderException InvalidResult()
        => new("The CAWD compiler sent an invalid result.");

    private static BuilderException ClosedUnexpectedly()
        => new("The CAWD compiler closed the connection unexpectedly.");
}
