namespace CSharpV.Cawd.Builder;

using System.Globalization;
using CSharpV.Cawd.Interface;

/// <content>
/// Contains the display of the verification result.
/// </content>
internal partial class Program
{
    // IsTruncated is ignored: the compiler truncates the result only for a client of version 1.0 of the CAWD interface.
    private static ExitCode DisplayResult(MessageWriter writer, VerificationResult result)
    {
        bool HasDisplayedError = false;

        foreach (VerificationDiagnostic Diagnostic in result.Diagnostics)
            HasDisplayedError |= writer.WriteDiagnostic(Diagnostic);

        switch (result.Status)
        {
            case VerificationStatus.Verified:
                writer.WriteLine("Verification successful.");
                return ExitCode.Success;

            case VerificationStatus.VerificationErrors:
                return ReportUnlistedErrors(writer, HasDisplayedError, ExitCode.VerificationErrors, "The verification found errors, but the result doesn't list them.");

            case VerificationStatus.Unsupported:
                return ReportUnlistedErrors(writer, HasDisplayedError, ExitCode.Unsupported, "The code base uses unsupported features, but the result doesn't list them.");

            case VerificationStatus.InvalidCodeBase:
                writer.WriteError(ExitCode.InvalidCodeBase, result.Message);
                return ExitCode.InvalidCodeBase;

            case VerificationStatus.Failed:
                writer.WriteError(ExitCode.Failure, result.Message);
                return ExitCode.Failure;

            default:
                writer.WriteError(ExitCode.Failure, string.Create(CultureInfo.InvariantCulture, $"The verification result has an unknown status: {(int)result.Status}."));
                return ExitCode.Failure;
        }
    }

    // The builder always displays at least one error before it exits with a non-zero exit code.
    private static ExitCode ReportUnlistedErrors(MessageWriter writer, bool hasDisplayedError, ExitCode code, string message)
    {
        if (!hasDisplayedError)
            writer.WriteError(code, message);

        return code;
    }
}
