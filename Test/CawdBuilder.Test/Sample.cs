namespace CSharpV.Cawd.Builder.Test;

using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;

internal static class Sample
{
    public const string ProjectFileName = "Test.csproj";
    public const string SourceFileName = "Class1.cs";
    public const string SourceText = "namespace Test; public class Class1 { }";
    public const string ArgumentsFileName = @"obj\cawd.rsp";
    public const string IntermediateOutputPath = @"obj\x64\Debug\net10.0";
    public const string CompilerPath = @"C:\Compiler\CawdCompiler.exe";
    public const string AssemblyName = "Test";

    public static UTF8Encoding Utf8NoBom { get; } = new(encoderShouldEmitUTF8Identifier: false);

    public static T CreateNull<T>()
        where T : class
        => null!;

    public static string Lines(params IEnumerable<string> lines)
        => string.Concat(lines.Select(p => $"{p}{Environment.NewLine}"));
}
