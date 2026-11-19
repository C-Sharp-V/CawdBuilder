namespace CSharpV.Cawd.Builder;

using System;
using System.Collections.Immutable;

/// <summary>
/// Represents an error that the builder displays before it exits with the corresponding exit code.
/// </summary>
internal sealed class BuilderException : Exception
{
    #region Init
    /// <summary>
    /// Initializes a new instance of the <see cref="BuilderException"/> class.
    /// </summary>
    public BuilderException()
        : this(ExitCode.Failure, [])
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuilderException"/> class.
    /// </summary>
    /// <param name="message">The message to display.</param>
    public BuilderException(string message)
        : this(ExitCode.Failure, message)
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuilderException"/> class.
    /// </summary>
    /// <param name="message">The message to display.</param>
    /// <param name="innerException">The exception that caused the error.</param>
    public BuilderException(string message, Exception innerException)
        : base(message, innerException)
    {
        Code = ExitCode.Failure;
        Messages = [message];
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuilderException"/> class.
    /// </summary>
    /// <param name="code">The exit code of the error.</param>
    /// <param name="message">The message to display.</param>
    public BuilderException(ExitCode code, string message)
        : this(code, [message])
    {
    }

    /// <summary>
    /// Initializes a new instance of the <see cref="BuilderException"/> class.
    /// </summary>
    /// <param name="code">The exit code of the error.</param>
    /// <param name="messages">The messages to display, one error each.</param>
    public BuilderException(ExitCode code, ImmutableArray<string> messages)
        : base(messages.IsDefaultOrEmpty ? null : messages[0])
    {
        Code = code;
        Messages = messages.IsDefault ? [] : messages;
    }
    #endregion

    #region Properties
    /// <summary>
    /// Gets the exit code of the error.
    /// </summary>
    public ExitCode Code { get; }

    /// <summary>
    /// Gets the messages to display, one error each.
    /// </summary>
    public ImmutableArray<string> Messages { get; }
    #endregion
}
