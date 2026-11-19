namespace CSharpV.Cawd.Builder.Test;

using System;
using System.IO;

internal sealed class TestFolder : IDisposable
{
    #region Properties
    public string Root { get; } = CreateRoot();
    #endregion

    public string GetPath(string relativePath)
        => Path.Combine(Root, relativePath);

    public string WriteText(string relativePath, string content)
    {
        string FilePath = GetPath(relativePath);
        CreateParentDirectory(FilePath);
        File.WriteAllText(FilePath, content, Sample.Utf8NoBom);
        return FilePath;
    }

    public string WriteBytes(string relativePath, byte[] content)
    {
        string FilePath = GetPath(relativePath);
        CreateParentDirectory(FilePath);
        File.WriteAllBytes(FilePath, content);
        return FilePath;
    }

    public void Dispose()
        => Directory.Delete(Root, recursive: true);

    private static void CreateParentDirectory(string filePath)
    {
        if (Path.GetDirectoryName(filePath) is string Parent)
            _ = Directory.CreateDirectory(Parent);
    }

    private static string CreateRoot()
    {
        string RootPath = Path.Combine(Path.GetTempPath(), "CawdBuilder.Test", Guid.NewGuid().ToString("N"));
        _ = Directory.CreateDirectory(RootPath);
        return RootPath;
    }
}
