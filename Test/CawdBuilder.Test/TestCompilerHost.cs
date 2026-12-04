namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Collections.Generic;
using System.Globalization;

// Uses pipe names of its own, so that the tests never connect to a CAWD compiler running on the machine.
internal sealed class TestCompilerHost : ICompilerHost
{
    #region Properties
    public TimeSpan ConnectionTimeout { get; init; } = TimeSpan.FromMilliseconds(300);

    public TimeSpan RetryDelay { get; init; } = TimeSpan.FromMilliseconds(20);

    public TimeSpan BusyTimeout { get; init; } = TimeSpan.FromMilliseconds(500);

    public TimeSpan TransferTimeout { get; init; } = TimeSpan.FromMilliseconds(500);

    public bool IsRunning { get; set; }

    public IReadOnlyList<StartRequest> StartRequestList => StartList;

    public string PipeNamePrefix { get; init; } = $"CawdBuilder.Test-{Guid.NewGuid():N}-#";
    #endregion

    public bool IsCompilerRunning()
        => IsRunning;

    public void StartCompiler(string compilerPath, int pipeCount, int threadCount, int timeout)
        => StartList.Add(new(compilerPath, pipeCount, threadCount, timeout));

    public string GetPipeName(int pipeIndex)
        => $"{PipeNamePrefix}{pipeIndex.ToString(CultureInfo.InvariantCulture)}";

    private readonly List<StartRequest> StartList = [];
}
