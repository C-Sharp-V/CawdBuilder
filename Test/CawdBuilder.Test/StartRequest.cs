namespace CSharpV.Cawd.Builder.Test;

using System.Diagnostics;

[DebuggerDisplay("{CompilerPath,nq}")]
internal sealed record StartRequest(string CompilerPath, int PipeCount, int ThreadCount, int Timeout);
