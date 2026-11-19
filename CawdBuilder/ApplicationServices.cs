namespace CSharpV.Cawd.Builder;

using System;

/// <summary>
/// Provides the services injected in the constructor of <see cref="Program"/>.
/// </summary>
/// <param name="host">The operations on the CAWD compiler.</param>
internal sealed class ApplicationServices(ICompilerHost host) : IServiceProvider
{
    /// <inheritdoc/>
    public object? GetService(Type serviceType)
        => serviceType == typeof(ICompilerHost) ? host : null;
}
