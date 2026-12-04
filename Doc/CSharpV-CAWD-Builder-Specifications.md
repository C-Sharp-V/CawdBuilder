# Contract Analysis With Dafny - Builder - Specifications

This is the specification document for the builder application that is part of the Contract Analysis With Dafny (CAWD) toolchain.

## Summary

This section is informative only. It provides some context.

The CAWD builder is a program that can be run as a step in an MSBuild compilation. This step should take place after the C# code is compiled, and performs a contract verification of that code.

The CAWD builder connects to the CAWD compiler using pipes, and sends the C# code base through these pipes. It then waits for the compiler to return a result, and if there were any errors it prints them on the console.

There is only one instance of the CAWD compiler, and the builder launches it if necessary.

## Architecture

The CAWD builder uses the `McMaster.Extensions.CommandLineUtils` package to parse the command line arguments.

It uses the CAWD interface library for operations with the CAWD compiler: starting it, obtaining the compilation ID, getting the names of the pipes, serializing the code base, and creating and reading the frames and notifications exchanged through a pipe. The builder opens the pipe itself, with `NamedPipeClientStream` (see the [Opening a Pipe](#opening-a-pipe) section).

It uses the `Microsoft.CodeAnalysis.CSharp` package, version 5.3, to parse the command line of the Roslyn compilation (see the [Code Base](#code-base) section). This version determines the C# language versions the builder supports. The file given with `--args` is written by the C# compiler of the .NET SDK that builds the project: if this compiler is more recent, the file can contain options or language versions that version 5.3 doesn't know, the parser reports them as errors, and the builder exits with the `Failure` error (see the [Reading the Arguments](#reading-the-arguments) section). Likewise, the `latest` language version is resolved by version 5.3, not by the compiler of the SDK. This is a known limitation of this version.

## Versioning

This is version 1.1 of the specification.

Version 1.1 uses version 1.1 of the CAWD interface, which removes the limit on the size of frames (see the [CAWD interface Frames section][cawd-interface-frames-spec]). The code base is no longer limited to `PipeSize`, but to `MaxFrameSize` (see the [Preparing Data](#preparing-data) section), the result is read in several parts, with a time limit for each part (see the [Receiving Data](#receiving-data) section), and the result is never truncated (see the [Displaying Errors](#displaying-errors) section).

Future versions of the specification must update the version number as follows:
+ If features are added, only the minor version number is incremented.
+ If existing features are modified or removed, the major version number is incremented, and the minor version number is reset to zero.

## Setup

The CAWD builder is distributed in the C#V verification package, the only package a project references to enable the contract verification. The package, the properties that enable the verification and the options of the CAWD compiler are described in the [C#V Verification specification][verification-spec].

When the verification is enabled, the `CawdVerify` target of the `.targets` file of the package runs the builder after the build, with the `dotnet` host, and passes it all the values it needs on its command line (see the [Command Line Arguments](#command-line-arguments) section and the [C#V Verification Running the Builder section][verification-running-builder-spec]). The builder doesn't read the editorconfig file that MSBuild generates for the compilation, and doesn't need the properties to be visible to Roslyn: the `.props` file of the package makes them visible for the CAWD analyzer, which reads them from the editorconfig file (see the CAWD analyzer specification).

The `.targets` file also saves the command line of the C# compiler to the file given with `--args`, and makes Roslyn write the code produced by source generators to disk, since the builder doesn't run source generators itself (see the [C#V Verification Targets File section][verification-targets-spec] and the [Code Base](#code-base) section).

## Command Line Arguments

The following arguments are mandatory.

| Name | Comment |
| ---- | ---- |
| `--project` | The full path to the project, a `.csproj` file (`MSBuildProjectFullPath`). |
| `--intermediate-output-path` | The intermediate output path of the project (`IntermediateOutputPath`), without its trailing directory separator. |
| `--args` | A path to a file containing the full Roslyn command line of the compilation, one argument per line, written by MSBuild (see the [Reading the Arguments](#reading-the-arguments) section). |

The builder doesn't need the intermediate output path to be the one the CAWD analyzer reads: the client name, also part of the compilation ID, already makes the IDs of the builder and the analyzer different for the same compilation, so that their requests stay separate in the CAWD compiler.

The `--compiler-path` argument is the full path of the CAWD compiler executable (`CawdCompilerPath`). The `.targets` file of the verification package always gives it, and doesn't run the builder when its value is empty (see the [C#V Verification Checking the Platform section][verification-checking-platform-spec]). The builder accepts an empty or missing value, and reports it when it starts the compiler (see the [Starting the Compiler](#starting-the-compiler) section).

The `--pipe-count`, `--thread-count` and `--timeout` command line arguments are optional and passed to the CAWD compiler. See the [CAWD compiler Command Line Options section][cawd-compiler-options-spec]. When the builder is run by the `.targets` file of the verification package, these arguments always have a value, since the `.props` file of the package gives each of the corresponding properties a default value (see the [C#V Verification Default Options section][verification-default-options-spec]). If the user sets one of these properties to an empty value, the argument is empty and the builder reports an `InvalidCommandLine` error. When an argument is missing, for example when the builder is run outside of MSBuild, `--pipe-count` defaults to `DefaultPipeCount`, and `--thread-count` and `--timeout` default to `0`, so that the corresponding option is not given to the compiler.

## Exit Codes

The exit code is non-zero if an error occurred, as specified in the table below.

| Name | Code | Reason |
| ---- | ---- | ------ |
| `InvalidCommandLine` | 1 | Errors reported by the `McMaster.Extensions.CommandLineUtils` package. |
| `CannotFindCompiler` | 2 | The CAWD builder cannot find the compiler, or cannot connect to it. |
| `Failure` | 3 | The file given with `--args` could not be read or parsed, or the CAWD compiler reported a failure, rejected the request, closed the pipe unexpectedly or sent an invalid result. |
| `Timeout` | 4 | The CAWD compiler is no longer sending notifications of activity, or stopped sending the result before it was complete. |
| `VerificationErrors` | 5 | The verification ended with errors in the code base. |
| `Canceled` | 6 | The user pressed Ctrl+C, see the [Cancellation](#cancellation) section. |
| `CodeBaseTooLarge` | 7 | The request that contains the code base would be larger than `MaxFrameSize`, see the [Preparing Data](#preparing-data) section. |
| `Unsupported` | 8 | The code base uses features that the translation doesn't support. |
| `InvalidCodeBase` | 9 | The code base could not be verified as sent, for example because the C# code doesn't compile or a file has changed. |

Before it exits with a non-zero exit code, the builder displays at least one error, as specified in the [Error Format](#error-format) section. The only exception is `Canceled`, since the build is cancelled anyway.

## Error Format

The builder runs in the MSBuild `Exec` task, which recognizes errors and warnings in the output of the builder only when they follow the MSBuild format. They are then reported like the errors of the C# compiler: in the Error List of Visual Studio, and in the summary of `dotnet build`. The builder therefore writes each diagnostic, and each of its own errors, as a single line in this format on the standard output.

### Diagnostics of the Result

Each diagnostic of the verification result is displayed as follows:

`{FilePath}({Line},{Column},{EndLine},{EndColumn}): {Category} {Id}: {Message}`

Where:
+ `{FilePath}` is the `FilePath` of the `Location` of the diagnostic.
+ `{Line}`, `{Column}`, `{EndLine}` and `{EndColumn}` are the start and end of the `LineSpan` of the `Location`, plus one: `LinePositionSpan` counts lines and characters from zero, and MSBuild from one.
+ `{Category}` is `error` for the `Error` severity, and `warning` for the `Warning` severity. The MSBuild format has no category for other severities, and diagnostics with the `Info` or `Hidden` severity are not displayed.
+ `{Id}` is the `Id` of the diagnostic.
+ `{Message}` is the `Message` of the diagnostic, with each line break replaced with a space, followed by the related locations of the diagnostic, if any.

If the `FilePath` of the `Location` is empty, the diagnostic has no location in the C# source, and is displayed as follows:

`CAWD : {Category} {Id}: {Message}`

MSBuild has no notion of related locations, and the Error List of Visual Studio cannot show them. Rather than displaying each one as a separate error, which would change the count of errors, the builder appends each related location to the message, in order, as follows:
+ ` Related: {FilePath}({Line},{Column},{EndLine},{EndColumn}): {RelatedMessage}`, with the same rules as for the diagnostic.
+ ` Related: {RelatedMessage}` if the `FilePath` of the related location is empty.

For example:

```
C:\src\Foo.cs(12,9,12,30): error CAWD9001: A postcondition might not hold. Related: C:\src\Foo.cs(8,17,8,40): This is the postcondition.
```

### Errors of the Builder

The errors that the builder reports itself are displayed as follows:

`CAWD : error CAWD80{nn}: {Message}`

Where `{nn}` is the exit code of the error, on two digits, and `{Message}` is the message given in the [Operations](#operations) section, with each line break replaced with a space:

| Code | Exit code | Messages |
| ---- | --------- | -------- |
| `CAWD8001` | `InvalidCommandLine` | The errors reported by the `McMaster.Extensions.CommandLineUtils` package, which the builder catches to display them in this format. |
| `CAWD8002` | `CannotFindCompiler` | The path of the compiler is missing or empty, no pipe could be opened, or writing to the pipe failed. |
| `CAWD8003` | `Failure` | The file given with `--args` cannot be read or parsed, the request is rejected, the pipe is closed unexpectedly, the result is invalid, or the status of the result is `Failed`. |
| `CAWD8004` | `Timeout` | The compiler is no longer sending `Busy` notifications, or stopped sending the result. |
| `CAWD8005` | `VerificationErrors` | The result lists no error. |
| `CAWD8007` | `CodeBaseTooLarge` | The request that contains the code base would be larger than `MaxFrameSize`. |
| `CAWD8008` | `Unsupported` | The result lists no error. |
| `CAWD8009` | `InvalidCodeBase` | The `Message` of the result. |

For the `VerificationErrors` and `Unsupported` exit codes, the diagnostics of the result, which have their own codes, explain the error. The builder displays the `CAWD8005` or `CAWD8008` error only when no diagnostic of the result was displayed as an error (see the [Displaying Errors](#displaying-errors) section).

The builder catches the exceptions that the operations don't handle. It displays `The CAWD builder failed: {0}`, where `{0}` is the message of the exception, as a `CAWD8003` error, and exits with the `Failure` error.

### Summary Error

The `Exec` task that runs the builder ignores its exit code, and the `CawdVerify` target reports a single error of its own after the errors displayed by the builder when the exit code is not zero (see the [C#V Verification Summary Error section][verification-summary-error-spec]):

`error CAWD8000: The contract verification failed.`

## Cancellation

The builder has no time limit on the total duration of a verification. A verification ends when the CAWD compiler returns a result or when the user cancels the build.

The user cancels the build in the usual way: Ctrl+C in a `dotnet build` console, or **Build > Cancel** in Visual Studio. MSBuild then cancels the `Exec` task that runs the builder, by terminating the builder process and its child processes. The builder doesn't get a chance to perform any operation before it terminates, and the specification doesn't rely on one:
+ When the builder process terminates, the operating system closes its end of the pipe. The CAWD compiler detects the closed pipe and abandons the verification (see the [CAWD compiler Client Side section][cawd-compiler-client-side-spec]).
+ The CAWD compiler is started as a detached process (see the [CAWD interface Starting the Compiler section][cawd-interface-starting-compiler-spec]), so terminating the builder doesn't terminate the compiler, even when the builder started it. Other verifications in progress continue.
+ The `CawdVerify` target touches the `cawd.stamp` file only after a successful verification, so the next build verifies the code again (see the [C#V Verification Running the Builder section][verification-running-builder-spec]).

When the builder runs in a console, it can receive Ctrl+C before MSBuild terminates it. In that case, it closes its end of the pipe and exits with the `Canceled` exit code. This is a best effort only: MSBuild may terminate the builder first, and in Visual Studio the builder receives no signal at all.

## Operations

The builder executes the following operations.

### Reading the Arguments

The builder reads the file given with `--args`, one argument per line, and parses it with `CSharpCommandLineParser.Default.Parse`. The base directory is the directory of the project file given with `--project`, and no SDK directory is given, since MSBuild provides the full path of every reference. If the file cannot be read, the builder displays `The arguments file cannot be read: {0}`, where `{0}` is the message of the exception. If the parser reports diagnostics with the `Error` severity, the builder displays the message of each of them. In both cases, the builder exits with the `Failure` error. The parser also reports warnings, such as CS2029 for an invalid preprocessor symbol or CS1668 for an invalid `/lib:` path: the builder ignores them, since the C# compiler has already reported them.

### Starting the Compiler

If `--compiler-path` is missing or its value is empty, the builder displays `The CAWD compiler package is not referenced by the project.` and exits with the `CannotFindCompiler` error. This check is made whether the compiler is running or not, so that the outcome doesn't depend on the other projects of the user.

The builder then calls `IsCompilerRunning` and if this method returns `false`, starts the compiler calling `StartCompiler(string compilerPath, int pipeCount, int threadCount, int timeout)`:
+ `compilerPath` is the value of `--compiler-path` (see the [Command Line Arguments](#command-line-arguments) section).
+ The other parameters are the values of `--pipe-count`, `--thread-count` and `--timeout`, or their defaults (see the [Command Line Arguments](#command-line-arguments) section). They are passed unchanged, even when `--pipe-count` is out of range: the compiler ignores such a value.

### Compilation ID

The builder passes the values of `--project` and `--intermediate-output-path` (see the [Command Line Arguments](#command-line-arguments) section) unchanged, with the client name, to `GetCompilationId` to obtain the compilation ID (see the [CAWD interface Compilation ID section][cawd-interface-compilation-id-spec]).

The client name is `builder-` followed by a GUID, created once when the builder starts. Two builders that verify the same project at the same time therefore have different compilation IDs, and their requests don't replace each other in the CAWD compiler: otherwise, the request of one of them could be dropped, and its build would fail.

### Code Base

The builder fills the `CodeBase` record from the parsed arguments as follows:
+ `TriggerFilePath` is set to the empty string; only the CAWD analyzer uses it.
+ `Projects` contains a single `ProjectData` record, described below.
+ `SymbolIds` is empty, so that all the types declared in the source of the project are verified.

The `ProjectData` record is filled as follows:
+ `ProjectFilePath` is the value of `--project`.
+ `AssemblyName` is the compilation name given by the parsed arguments (`CompilationName`).
+ `SourceFiles` contains the source files of the parsed arguments, in the order of the command line, followed by the generated files (see below). For each source file:
  * `FilePath` is the full path of the file, as given by the parsed arguments.
  * `Text` is `null`: the file is saved, and the CAWD compiler reads it from disk.
  * `Checksum` is computed with `SourceFile.ComputeChecksum` from the text of the file (`SourceText.ToString()`). The file is read with `SourceText.From`, from a stream and with no encoding given, as the CAWD engine reads it (see the CAWD engine specification), so that both obtain the same text, including for a file without byte order mark that is not valid UTF-8. The `/codepage:` option is ignored, as it is by the engine.
+ The generated files are the `.cs` files in the directory given with the `/generatedfilesout:` option and its subdirectories, in the ordinal order of their full path. If the option is absent there are no generated files. For each generated file:
  * `FilePath` is the full path of the file. Since Roslyn names the generated trees after this directory, it is also the path of the tree in the compilation.
  * `Text` is the text of the file, read as for source files.
  * `Checksum` is computed as for source files.
+ `MetadataReferences` contains the references of the parsed arguments, in the order of the command line. For each reference, `FilePath` is the full path of the assembly, and `Aliases` and `EmbedInteropTypes` are the corresponding properties of the reference: references given with `/link:` embed their interop types.
+ `ProjectReferences` is empty: MSBuild gives the projects that the project references to Roslyn as assemblies, and they are in `MetadataReferences`.
+ `ParseOptions` is filled from the parse options of the parsed arguments: the effective `LanguageVersion`, the `PreprocessorSymbolNames`, the `DocumentationMode` and the `Features`. Contracts are read from documentation comments, so the project must generate a documentation file (`GenerateDocumentationFile`) for a correct verification: otherwise the documentation mode is `None` and the contracts are lost. The C#V toolchain requires this property, and the builder doesn't check it.
+ `CompilationOptions` is filled from the compilation options of the parsed arguments: `OutputKind`, `NullableContextOptions`, `AllowUnsafe`, `CheckOverflow`, `Platform`, `GeneralDiagnosticOption` and `SpecificDiagnosticOptions`.

Roslyn doesn't remove from the directory of generated files the files of a source generator that no longer produces them, for example after the generator is removed or a file is renamed. The builder sends these files as well, which can cause duplicate declarations. Cleaning the project removes them.

The editorconfig files given with the `/analyzerconfig:` option can change the severity of diagnostics for some files. The builder ignores them: `SpecificDiagnosticOptions` only contains the options of the command line.

### Preparing Data

The builder serializes the code base with `SerializeCodeBase`. It takes the default `BufferBlock` value of the CAWD interface, sets `CompilationId` to the compilation ID and `Data` to the serialized code base, then gets the bytes to send with `GetBufferBlockBytes`.

These bytes form the complete frame of the request (see the [CAWD interface Frames section][cawd-interface-frames-spec]). Its length, `RequestHeaderSize` plus the length of the serialized code base, can exceed `PipeSize`. If it exceeds `MaxFrameSize`, `GetBufferBlockBytes` cannot create the frame: the builder checks the length before calling this method, displays `The code base is too large to be verified ({0} bytes, the maximum is {1} bytes).`, where `{0}` is the length the frame would have and `{1}` is `MaxFrameSize`, and exits with the `CodeBaseTooLarge` error.

The data is prepared before a pipe is opened, so that the builder doesn't hold a pipe while it reads the files of the code base, and a code base that is too large never holds one.

### Opening a Pipe

The builder uses the value in `--pipe-count` to determine the number of available pipes. See the [CAWD compiler Command Line Options section][cawd-compiler-options-spec] for details. If this value is less than 1 or greater than `MaxPipeCount`, the builder uses `DefaultPipeCount` instead, as the compiler does.

The CAWD compiler might be already running with a different value. In that case either some pipes will never be available, or the builder will never test them. Either way, this limitation is by design.

The builder tries to open each pipe in sequence, from index 0, calling the `GetPipeName` method of the CAWD interface to get the name of the n-th pipe. Each pipe is opened with `PipeDirection.InOut`, and the `PipeOptions.Asynchronous` and `PipeOptions.CurrentUserOnly` options, with no wait: a pipe that doesn't exist, or whose single instance is connected to another client, can't be opened. If no pipe could be opened, the builder waits for a short delay, such as 100 milliseconds, and tries again from index 0.

A pipe can't be opened for two reasons, which the builder distinguishes with `IsCompilerRunning`:
+ If `IsCompilerRunning` returns `false`, the compiler is not running, or is still starting. If this lasts for 10 seconds, counted from the start of the search or from the last time `IsCompilerRunning` returned `true`, the builder displays `No connection to the CAWD compiler could be opened.` and exits with the `CannotFindCompiler` error.
+ If `IsCompilerRunning` returns `true`, the pipes exist but are all used by other clients, such as other builds or the CAWD analyzer, until their verification ends. The builder keeps trying with no time limit, as when it waits for the `Received` notification, until a pipe is freed or the user cancels the build (see the [Cancellation](#cancellation) section).

### Sending Data

The builder writes the bytes to the pipe. A request larger than `PipeSize` doesn't fit in the buffer of the pipe: the write is not complete until the CAWD compiler has read the request, which it does only when a compilation thread grabs it (see the [CAWD compiler Client Side section][cawd-compiler-client-side-spec]). As when it waits for the `Received` notification, the builder waits with no time limit, until the compiler has read the request or the user cancels the build (see the [Cancellation](#cancellation) section).

If writing fails, for example because the compiler was stopping for inactivity when the builder opened the pipe, the builder displays `The code base could not be sent to the CAWD compiler: {0}`, where `{0}` is the message of the exception, and exits with the `CannotFindCompiler` error. This case is rare, and the user can build again.

A CAWD compiler that uses version 1.0 of the CAWD interface drops a request larger than `PipeSize` as invalid, and closes the pipe without sending `Rejected` (see the [CAWD interface Frames section][cawd-interface-frames-spec]). In that case the builder displays `The code base could not be sent to the CAWD compiler: {0}` or `The CAWD compiler closed the connection unexpectedly.` rather than the message for `Rejected` (see the [Waiting for Received](#waiting-for-received) section), since it cannot tell the cause.

### Waiting for Received

The builder waits for the `Received` or `Rejected` notification. If `Received`, it goes to the next step.

If `Rejected`, the compiler that is running doesn't support the version of the CAWD interface used by the builder. This is not an error of the toolchain: the compiler is shared by all the projects of the user, and it was started by a project that uses another version of the CAWD packages. The builder displays `The running CAWD compiler doesn't support this version of the builder. It was started by a project that uses another version of the CAWD packages, and stops after it has been inactive for some time. Build again once it has stopped.` and exits with the `Failure` error.

If another value is received, the builder displays `The CAWD compiler sent an unexpected notification: {0}.`, where `{0}` is the code received, as a decimal integer. This includes a code that `TryGetNotification` doesn't know, such as a code added by a later minor version of the CAWD interface: the builder cannot tell what follows such a code (see the [CAWD interface Notifications section][cawd-interface-notifications-spec]), and displays the code itself rather than `None`. If the pipe is closed on the compiler's end, the builder displays `The CAWD compiler closed the connection unexpectedly.` In both cases, the builder exits with the `Failure` error.

There is no time limit: the builder waits until the compiler starts working on the request, or until the user cancels the build (see the [Cancellation](#cancellation) section).

### Waiting for Ready

At this point the CAWD compiler should send `Busy` notifications every `BusyInterval` seconds or so (see the CAWD interface). In this version, the builder uses them only to detect that the compiler is still working, and doesn't display any progress.

If no `Busy` notification was received for 10 times the value of `BusyInterval` (from the CAWD interface), counted from the `Received` notification and restarted at each `Busy` notification, the builder displays `The CAWD compiler stopped reporting activity.` and exits with the `Timeout` exit code.

If the pipe is closed on the compiler's end, the builder displays `The CAWD compiler closed the connection unexpectedly.` and exits with the `Failure` error. If another value is received, including a code unknown to `TryGetNotification`, the builder displays `The CAWD compiler sent an unexpected notification: {0}.`, where `{0}` is the code received, as a decimal integer, and exits with the `Failure` error.

If `Ready` is received, the builder goes to the next step. Note that the compiler could directly send `Ready` with no `Busy` notification before.

### Receiving Data

The builder reads the frame of the verification result from the pipe (see the [CAWD interface Frames section][cawd-interface-frames-spec]): first the `FrameHeaderSize` bytes of the length, decoded with `TryGetFrameLength` with `isRequest` set to `false`, then the `N` bytes of the content. It converts the complete frame with `ToVerificationResult`.

The frame can be larger than `PipeSize`, and arrive in several parts. The builder reads the parts as they arrive. It grows its buffer as the bytes arrive, starting with at most `PipeSize` bytes and doubling its size each time it is full, without exceeding the size of the frame, rather than allocating the whole frame before reading, so that a corrupted length doesn't cause a large allocation.

Each read, of the length or of the content, waits for at most `TransferTimeout` seconds (see the CAWD interface), counted from the `Ready` notification for the first read, and from the previous part for the others. If no byte arrives in that time, the compiler was interrupted: the builder displays `The CAWD compiler stopped sending the result.` and exits with the `Timeout` exit code. If `TryGetFrameLength` returns `false`, or if `ToVerificationResult` throws `InvalidDataException` because the content cannot be deserialized, the builder displays `The CAWD compiler sent an invalid result.` If the pipe is closed before the frame is complete, or if reading fails, the builder displays `The CAWD compiler closed the connection unexpectedly.` In these cases, the builder exits with the `Failure` error.

If the `CompilationId` of the result is not the compilation ID of the builder, including when it is zero because the data is invalid, the builder displays `The CAWD compiler sent an invalid result.` and exits with the `Failure` error.

The builder then closes its end of the pipe, since the CAWD compiler waits for the client to disconnect before reusing the pipe (see the [CAWD compiler Client Side section][cawd-compiler-client-side-spec]).

### Displaying Errors

The value of `IsTruncated` is ignored. The CAWD compiler truncates the result only for a client that uses version 1.0 of the CAWD interface (see the [CAWD interface GetVerificationResultBytes section][cawd-interface-get-verification-result-bytes-spec]), and the builder always receives the complete result.

The builder displays the diagnostics of the result (see the [Diagnostics of the Result](#diagnostics-of-the-result) section), then exits according to the `Status` of the result:

| Status | Operation | Exit code |
| ------ | --------- | --------- |
| `Verified` | Displays `Verification successful.` | 0 |
| `VerificationErrors` | If no diagnostic was displayed as an error, displays `The verification found errors, but the result doesn't list them.` as a `CAWD8005` error. | `VerificationErrors` |
| `Unsupported` | If no diagnostic was displayed as an error, displays `The code base uses unsupported features, but the result doesn't list them.` as a `CAWD8008` error. | `Unsupported` |
| `InvalidCodeBase` | Displays `Message` as a `CAWD8009` error. | `InvalidCodeBase` |
| `Failed` | Displays `Message` as a `CAWD8003` error. | `Failure` |
| Any other value | Displays `The verification result has an unknown status: {0}.`, where `{0}` is the value of the status, as a `CAWD8003` error. | `Failure` |

`Verification successful.` is a plain line, not an error or a warning.

[verification-spec]: https://github.com/C-Sharp-V/Verification/blob/master/Doc/CSharpV-Verification-Specifications.md
[verification-targets-spec]: https://github.com/C-Sharp-V/Verification/blob/master/Doc/CSharpV-Verification-Specifications.md#targets-file
[verification-running-builder-spec]: https://github.com/C-Sharp-V/Verification/blob/master/Doc/CSharpV-Verification-Specifications.md#running-the-builder
[verification-checking-platform-spec]: https://github.com/C-Sharp-V/Verification/blob/master/Doc/CSharpV-Verification-Specifications.md#checking-the-platform
[verification-default-options-spec]: https://github.com/C-Sharp-V/Verification/blob/master/Doc/CSharpV-Verification-Specifications.md#default-options
[verification-summary-error-spec]: https://github.com/C-Sharp-V/Verification/blob/master/Doc/CSharpV-Verification-Specifications.md#summary-error
[cawd-compiler-options-spec]: https://github.com/C-Sharp-V/CawdCompiler/blob/master/Doc/CSharpV-CAWD-Compiler-Specifications.md#command-line-options
[cawd-interface-compilation-id-spec]: https://github.com/C-Sharp-V/CawdInterface/blob/master/Doc/CSharpV-CAWD-Interface-Specifications.md#compilation-id
[cawd-interface-starting-compiler-spec]: https://github.com/C-Sharp-V/CawdInterface/blob/master/Doc/CSharpV-CAWD-Interface-Specifications.md#starting-the-compiler
[cawd-interface-finding-compiler-spec]: https://github.com/C-Sharp-V/CawdInterface/blob/master/Doc/CSharpV-CAWD-Interface-Specifications.md#finding-the-compiler
[cawd-compiler-client-side-spec]: https://github.com/C-Sharp-V/CawdCompiler/blob/master/Doc/CSharpV-CAWD-Compiler-Specifications.md#client-side
[cawd-interface-frames-spec]: https://github.com/C-Sharp-V/CawdInterface/blob/master/Doc/CSharpV-CAWD-Interface-Specifications.md#frames
[cawd-interface-get-verification-result-bytes-spec]: https://github.com/C-Sharp-V/CawdInterface/blob/master/Doc/CSharpV-CAWD-Interface-Specifications.md#getverificationresultbytes
[cawd-interface-notifications-spec]: https://github.com/C-Sharp-V/CawdInterface/blob/master/Doc/CSharpV-CAWD-Interface-Specifications.md#notifications
