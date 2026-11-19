namespace CSharpV.Cawd.Builder;

using System;
using System.Threading;
using McMaster.Extensions.CommandLineUtils;

/// <summary>
/// Turns the first Ctrl+C pressed on a console into a cancellation request, and lets the next ones terminate the process.
/// </summary>
internal sealed class CancelKeyHandler : IDisposable
{
    #region Init
    /// <summary>
    /// Initializes a new instance of the <see cref="CancelKeyHandler"/> class.
    /// </summary>
    /// <param name="console">The console that receives Ctrl+C.</param>
    public CancelKeyHandler(IConsole console)
    {
        Console = console;
        Token = Source.Token;
        Console.CancelKeyPress += OnCancelKeyPress;
    }
    #endregion

    #region Properties
    /// <summary>
    /// Gets the token canceled when the user presses Ctrl+C.
    /// </summary>
    public CancellationToken Token { get; }
    #endregion

    /// <inheritdoc/>
    public void Dispose()
    {
        Console.CancelKeyPress -= OnCancelKeyPress;

        lock (SourceLock)
        {
            IsDisposed = true;
            Source.Dispose();
        }
    }

    // The event is raised on a thread of its own, possibly while Dispose runs.
    private void OnCancelKeyPress(object? sender, ConsoleCancelEventArgs args)
    {
        if (args.SpecialKey != ConsoleSpecialKey.ControlC)
            return;

        lock (SourceLock)
        {
            if (IsDisposed || Source.IsCancellationRequested)
                return;

            args.Cancel = true;
            Source.Cancel();
        }
    }

    private readonly IConsole Console;
    private readonly CancellationTokenSource Source = new();
    private readonly Lock SourceLock = new();
    private bool IsDisposed;
}
