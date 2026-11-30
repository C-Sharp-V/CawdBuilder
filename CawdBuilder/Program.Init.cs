namespace CSharpV.Cawd.Builder;

using System;
using System.ComponentModel.DataAnnotations;
using System.Diagnostics;
using System.Threading.Tasks;
using CSharpV.Cawd.Interface;
using McMaster.Extensions.CommandLineUtils;

/// <summary>
/// The CAWD builder, which verifies the contracts of a project with the CAWD compiler as a step of an MSBuild compilation.
/// </summary>
/// <param name="host">The operations on the CAWD compiler.</param>
/// <remarks>
/// The application has no help option, so it doesn't use the default conventions of McMaster, which add one: McMaster writes a hint about it before each command line error, in a line that MSBuild doesn't recognize.
/// </remarks>
[Command(Name = "CawdBuilder", Description = "Verifies the contracts of a project with the CAWD compiler, as a step of an MSBuild compilation.")]
internal partial class Program(ICompilerHost host)
{
    /// <summary>
    /// The client name used to obtain the compilation ID, different each time the builder runs.
    /// </summary>
    internal static readonly string ClientName = $"builder-{Guid.NewGuid()}";

    #region Init
    /// <summary>
    /// Program entry point.
    /// </summary>
    /// <param name="arguments">Command-line arguments.</param>
    /// <returns>The exit code: zero if no error occurred; otherwise, the code of the error.</returns>
    public static Task<int> Main(string[] arguments) => RunAsync(PhysicalConsole.Singleton, CompilerHost.Instance, arguments);

    /// <summary>
    /// Runs the application with the specified console and operations on the CAWD compiler.
    /// </summary>
    /// <param name="console">The console that receives the output of the application, and Ctrl+C.</param>
    /// <param name="host">The operations on the CAWD compiler.</param>
    /// <param name="arguments">Command-line arguments.</param>
    /// <returns>The exit code: zero if no error occurred; otherwise, the code of the error.</returns>
    internal static async Task<int> RunAsync(IConsole console, ICompilerHost host, string[] arguments)
    {
        MessageWriter Writer = new(console.Out);
        using CommandLineApplication<Program> Application = new(console);
        using CancelKeyHandler CancelKey = new(console);
        _ = Application.Conventions
            .UseAttributes()
            .UseOnExecuteMethodFromModel()
            .UseConstructorInjection(new ApplicationServices(host));
        Application.ValidationErrorHandler = p =>
        {
            Debug.Assert(p.ErrorMessage is not null);
            return ReportInvalidCommandLine(Writer, p.ErrorMessage);
        };

        try
        {
            return await Application.ExecuteAsync(arguments, CancelKey.Token).ConfigureAwait(false);
        }
        catch (CommandParsingException args)
        {
            return ReportInvalidCommandLine(Writer, args.Message);
        }
    }

    // MSBuild recognizes errors only in its own format, so command line errors are not written the way McMaster writes them.
    private static int ReportInvalidCommandLine(MessageWriter writer, string message)
    {
        writer.WriteError(ExitCode.InvalidCommandLine, message);
        return (int)ExitCode.InvalidCommandLine;
    }
    #endregion

    #region Properties
    /// <summary>
    /// Gets the full path of the project file.
    /// </summary>
    [Option("--project <path>", CommandOptionType.SingleValue, Description = "The full path of the project file.")]
    [Required]
    public string ProjectPath { get; init; } = string.Empty;

    /// <summary>
    /// Gets the intermediate output path of the project, without its trailing directory separator.
    /// </summary>
    [Option("--intermediate-output-path <path>", CommandOptionType.SingleValue, Description = "The intermediate output path of the project, without its trailing directory separator.")]
    [Required]
    public string IntermediateOutputPath { get; init; } = string.Empty;

    /// <summary>
    /// Gets the path of the file that contains the Roslyn command line of the compilation, one argument per line.
    /// </summary>
    [Option("--args <path>", CommandOptionType.SingleValue, Description = "The path of the file that contains the Roslyn command line of the compilation, one argument per line.")]
    [Required]
    public string ArgumentsPath { get; init; } = string.Empty;

    /// <summary>
    /// Gets the full path of the CAWD compiler executable. The default is <see langword="null"/>, when the project doesn't reference the compiler package.
    /// </summary>
    [Option("--compiler-path <path>", CommandOptionType.SingleValue, Description = "The full path of the CAWD compiler executable.")]
    public string? CompilerPath { get; init; }

    /// <summary>
    /// Gets the number of pipes of the compiler. The default is <see cref="Constants.DefaultPipeCount"/>.
    /// </summary>
    [Option("--pipe-count <n>", CommandOptionType.SingleValue, Description = "The number of pipes of the compiler.")]
    public int PipeCount { get; init; } = Constants.DefaultPipeCount;

    /// <summary>
    /// Gets the number of compilation threads of the compiler. The default is 0, for the default of the compiler.
    /// </summary>
    [Option("--thread-count <n>", CommandOptionType.SingleValue, Description = "The number of compilation threads of the compiler, or 0 for its default.")]
    public int ThreadCount { get; init; }

    /// <summary>
    /// Gets the inactivity timeout of the compiler, in seconds. The default is 0, for the default of the compiler.
    /// </summary>
    [Option("--timeout <n>", CommandOptionType.SingleValue, Description = "The inactivity timeout of the compiler in seconds, or 0 for its default.")]
    public int InactivityTimeout { get; init; }
    #endregion
}
