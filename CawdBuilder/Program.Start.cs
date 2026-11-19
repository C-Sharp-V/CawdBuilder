namespace CSharpV.Cawd.Builder;

using System.Globalization;
using CSharpV.Cawd.Interface;

/// <content>
/// Contains the operations that start the compiler and prepare the request.
/// </content>
internal partial class Program
{
    // The compiler path is checked even when the compiler is running, so that the outcome doesn't depend on the other projects of the user.
    private void StartCompiler()
    {
        if (string.IsNullOrEmpty(CompilerPath))
            throw new BuilderException(ExitCode.CannotFindCompiler, "The CAWD compiler package is not referenced by the project.");

        if (!host.IsCompilerRunning())
            host.StartCompiler(CompilerPath, PipeCount, ThreadCount, InactivityTimeout);
    }

    private static byte[] PrepareRequest(CodeBase codeBase, long compilationId)
    {
        byte[] Data = Serializer.SerializeCodeBase(codeBase);
        BufferBlock Block = BufferBlock.Default with { CompilationId = compilationId, Data = Data };
        byte[] Request = DataExchange.GetBufferBlockBytes(Block);

        return Request.Length > Constants.PipeSize
            ? throw new BuilderException(ExitCode.CodeBaseTooLarge, string.Create(CultureInfo.InvariantCulture, $"The code base is too large to be verified ({Request.Length} bytes, the maximum is {Constants.PipeSize} bytes)."))
            : Request;
    }
}
