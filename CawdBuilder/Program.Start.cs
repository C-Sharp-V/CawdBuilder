namespace CSharpV.Cawd.Builder;

using System;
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
        => PrepareRequest(codeBase, compilationId, Constants.MaxFrameSize);

    /// <summary>
    /// Creates the frame of the request that contains a code base, with a given maximum size.
    /// The size is checked before the frame is created, since a frame larger than <see cref="Constants.MaxFrameSize"/> cannot be held in a single array.
    /// </summary>
    /// <param name="codeBase">The code base.</param>
    /// <param name="compilationId">The compilation ID.</param>
    /// <param name="maxFrameSize">The maximum size of the frame, length included.</param>
    /// <returns>A new buffer that contains the frame, length included.</returns>
    /// <exception cref="ArgumentNullException"><paramref name="codeBase"/> is <see langword="null"/>.</exception>
    /// <exception cref="ArgumentException"><paramref name="codeBase"/> is not valid: it contains no project, a project reference doesn't designate another project of the code base, or the project references contain a cycle.</exception>
    /// <exception cref="BuilderException">The frame would be larger than <paramref name="maxFrameSize"/>.</exception>
    internal static byte[] PrepareRequest(CodeBase codeBase, long compilationId, int maxFrameSize)
    {
        byte[] Data = Serializer.SerializeCodeBase(codeBase);
        long FrameSize = (long)Constants.RequestHeaderSize + Data.Length;

        if (FrameSize > maxFrameSize)
            throw new BuilderException(ExitCode.CodeBaseTooLarge, string.Create(CultureInfo.InvariantCulture, $"The code base is too large to be verified ({FrameSize} bytes, the maximum is {maxFrameSize} bytes)."));

        BufferBlock Block = BufferBlock.Default with { CompilationId = compilationId, Data = Data };
        return DataExchange.GetBufferBlockBytes(Block);
    }
}
