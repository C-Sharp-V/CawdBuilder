namespace CSharpV.Cawd.Builder;

using System;
using CSharpV.Cawd.Interface;

/// <summary>
/// Provides the operations of the builder on the CAWD compiler, through the CAWD interface, with the timings of the specification.
/// </summary>
internal sealed class CompilerHost : ICompilerHost
{
    #region Init
    /// <summary>
    /// Gets the single instance of the <see cref="CompilerHost"/> class.
    /// </summary>
    public static CompilerHost Instance { get; } = new();

    private CompilerHost()
    {
    }
    #endregion

    #region Properties
    /// <inheritdoc/>
    public TimeSpan ConnectionTimeout => TimeSpan.FromSeconds(10);

    /// <inheritdoc/>
    public TimeSpan RetryDelay => TimeSpan.FromMilliseconds(100);

    /// <inheritdoc/>
    public TimeSpan BusyTimeout => TimeSpan.FromSeconds(Constants.BusyInterval * 10);

    /// <inheritdoc/>
    public TimeSpan TransferTimeout => TimeSpan.FromSeconds(Constants.TransferTimeout);
    #endregion

    /// <inheritdoc/>
    public bool IsCompilerRunning()
        => CompilerLifeCycle.IsCompilerRunning();

    /// <inheritdoc/>
    public void StartCompiler(string compilerPath, int pipeCount, int threadCount, int timeout)
        => CompilerLifeCycle.StartCompiler(compilerPath, pipeCount, threadCount, timeout);

    /// <inheritdoc/>
    public string GetPipeName(int pipeIndex)
        => PipeFormat.GetPipeName(pipeIndex);
}
