namespace CSharpV.Cawd.Builder;

using System;

/// <summary>
/// Provides the operations of the builder on the CAWD compiler process, the names of its pipes and the timings of the exchange.
/// </summary>
internal interface ICompilerHost
{
    /// <summary>
    /// Gets the time after which the builder stops looking for a pipe while the compiler is not running.
    /// </summary>
    TimeSpan ConnectionTimeout { get; }

    /// <summary>
    /// Gets the delay between two attempts to open a pipe.
    /// </summary>
    TimeSpan RetryDelay { get; }

    /// <summary>
    /// Gets the time without a <c>Busy</c> notification after which the builder abandons the verification.
    /// </summary>
    TimeSpan BusyTimeout { get; }

    /// <summary>
    /// Gets the time without a part of the result after which the builder decides that the compiler was interrupted.
    /// </summary>
    TimeSpan TransferTimeout { get; }

    /// <summary>
    /// Checks whether the compiler is running.
    /// </summary>
    /// <returns><see langword="true"/> if the compiler is running; otherwise, <see langword="false"/>.</returns>
    bool IsCompilerRunning();

    /// <summary>
    /// Starts the compiler, without waiting for it to be ready.
    /// </summary>
    /// <param name="compilerPath">The full path of the compiler executable.</param>
    /// <param name="pipeCount">The number of pipes, or zero or a negative value for the default.</param>
    /// <param name="threadCount">The number of compilation threads, or zero or a negative value for the default.</param>
    /// <param name="timeout">The inactivity timeout in seconds, or zero or a negative value for the default.</param>
    void StartCompiler(string compilerPath, int pipeCount, int threadCount, int timeout);

    /// <summary>
    /// Gets the name of a pipe of the compiler.
    /// </summary>
    /// <param name="pipeIndex">The index of the pipe.</param>
    /// <returns>The name of the pipe.</returns>
    string GetPipeName(int pipeIndex);
}
