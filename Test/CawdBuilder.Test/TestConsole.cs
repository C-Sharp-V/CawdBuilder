namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Collections.Generic;
using System.Globalization;
using System.IO;
using System.Reflection;
using System.Threading;
using McMaster.Extensions.CommandLineUtils;

internal sealed class TestConsole : IConsole, IDisposable
{
    #region Properties
    public TextWriter Out => OutWriter;

    public TextWriter Error => ErrorWriter;

    public TextReader In => TextReader.Null;

    public bool IsInputRedirected => true;

    public bool IsOutputRedirected => true;

    public bool IsErrorRedirected => true;

    public ConsoleColor ForegroundColor { get; set; }

    public ConsoleColor BackgroundColor { get; set; }

    // Simulates a Ctrl+C raised on a handler that is being removed: the runtime calls a copy of the handler list.
    public bool IsRemoveIgnored { get; init; }

    public string OutText => OutWriter.ToString();

    public string ErrorText => ErrorWriter.ToString();

    public int HandlerCount
    {
        get
        {
            lock (HandlerLock)
                return HandlerList.Count;
        }
    }
    #endregion

    public event ConsoleCancelEventHandler? CancelKeyPress
    {
        add
        {
            if (value is null)
                return;

            lock (HandlerLock)
                HandlerList.Add(value);
        }
        remove
        {
            if (value is null || IsRemoveIgnored)
                return;

            lock (HandlerLock)
                _ = HandlerList.Remove(value);
        }
    }

    // Returns the value of ConsoleCancelEventArgs.Cancel after all handlers have been called.
    public bool PressCancelKey(ConsoleSpecialKey key)
    {
        ConsoleCancelEventArgs Args = CreateCancelEventArgs(key);
        ConsoleCancelEventHandler[] Handlers;

        lock (HandlerLock)
            Handlers = [.. HandlerList];

        foreach (ConsoleCancelEventHandler Handler in Handlers)
            Handler(this, Args);

        return Args.Cancel;
    }

    public void ResetColor()
    {
    }

    public void Dispose()
    {
        OutWriter.Dispose();
        ErrorWriter.Dispose();
    }

    // The constructor of ConsoleCancelEventArgs is internal: only the runtime creates instances.
    private static ConsoleCancelEventArgs CreateCancelEventArgs(ConsoleSpecialKey key)
    {
        object? Instance = Activator.CreateInstance(typeof(ConsoleCancelEventArgs), BindingFlags.Instance | BindingFlags.NonPublic, binder: null, args: [key], culture: null);
        return Instance as ConsoleCancelEventArgs ?? throw new InvalidOperationException("Unable to create an instance of ConsoleCancelEventArgs.");
    }

    private readonly StringWriter OutWriter = new(CultureInfo.InvariantCulture);
    private readonly StringWriter ErrorWriter = new(CultureInfo.InvariantCulture);
    private readonly List<ConsoleCancelEventHandler> HandlerList = [];
    private readonly Lock HandlerLock = new();
}
