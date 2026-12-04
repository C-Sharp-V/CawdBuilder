namespace CSharpV.Cawd.Builder;

/// <summary>
/// Defines the exit codes of the application.
/// </summary>
internal enum ExitCode
{
    /// <summary>
    /// The code base was verified, and no error was found.
    /// </summary>
    Success = 0,

    /// <summary>
    /// The command line is invalid, as reported by the <c>McMaster.Extensions.CommandLineUtils</c> package.
    /// </summary>
    InvalidCommandLine = 1,

    /// <summary>
    /// The builder cannot find the compiler, or cannot connect to it.
    /// </summary>
    CannotFindCompiler = 2,

    /// <summary>
    /// The arguments file could not be read or parsed, or the compiler reported a failure, rejected the request, closed the pipe unexpectedly or sent an invalid result.
    /// </summary>
    Failure = 3,

    /// <summary>
    /// The compiler is no longer sending notifications of activity, or stopped sending the result before it was complete.
    /// </summary>
    Timeout = 4,

    /// <summary>
    /// The verification ended with errors in the code base.
    /// </summary>
    VerificationErrors = 5,

    /// <summary>
    /// The user pressed Ctrl+C.
    /// </summary>
    Canceled = 6,

    /// <summary>
    /// The request that contains the code base would be larger than the maximum size of a frame.
    /// </summary>
    CodeBaseTooLarge = 7,

    /// <summary>
    /// The code base uses features that the translation doesn't support.
    /// </summary>
    Unsupported = 8,

    /// <summary>
    /// The code base could not be verified as sent.
    /// </summary>
    InvalidCodeBase = 9,
}
