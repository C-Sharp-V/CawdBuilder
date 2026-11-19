namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Collections.Generic;

// A project folder with a source file and an arguments file, and the command line of the builder for it.
internal sealed class TestProject : IDisposable
{
    #region Init
    public TestProject()
        : this([])
    {
    }

    public TestProject(IEnumerable<string> extraArguments)
    {
        _ = Folder.WriteText(Sample.SourceFileName, Sample.SourceText);
        ArgumentsPath = Folder.WriteText(Sample.ArgumentsFileName, Sample.Lines([.. DefaultArguments, .. extraArguments]));
    }
    #endregion

    #region Properties
    public TestFolder Folder { get; } = new();

    public string ProjectPath => Folder.GetPath(Sample.ProjectFileName);

    public string ArgumentsPath { get; }

    public string[] BuilderArguments => GetBuilderArguments();

    public static IReadOnlyList<string> DefaultArguments { get; } =
    [
        "/noconfig",
        $"/out:obj\\{Sample.AssemblyName}.dll",
        "/target:library",
        Sample.SourceFileName,
    ];
    #endregion

    public string[] GetBuilderArguments(params IEnumerable<string> extraOptions)
        =>
        [
            "--project", ProjectPath,
            "--intermediate-output-path", Sample.IntermediateOutputPath,
            "--args", ArgumentsPath,
            "--compiler-path", Sample.CompilerPath,
            .. extraOptions,
        ];

    public string[] GetBuilderArgumentsWithout(string option)
    {
        List<string> ArgumentList = [.. GetBuilderArguments()];
        int Index = ArgumentList.IndexOf(option);
        ArgumentList.RemoveRange(Index, 2);
        return [.. ArgumentList];
    }

    public void Dispose()
        => Folder.Dispose();
}
