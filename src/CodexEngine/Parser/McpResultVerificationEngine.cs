using System;

namespace CodexEngine.Parser;

public enum McpVerificationResultStatus
{
    VERIFIED,
    PARTIALLY_VERIFIED,
    UNVERIFIED,
    CONTRADICTED,
    FAILED
}

public class McpResultVerificationEngine
{
    public McpVerificationResultStatus VerifyResult(
        McpCapabilityContract contract,
        string inputArguments,
        string rawOutput,
        out string? validationError)
    {
        validationError = null;

        if (contract == null)
        {
            validationError = "Missing contract configuration.";
            return McpVerificationResultStatus.FAILED;
        }

        if (string.IsNullOrEmpty(rawOutput))
        {
            validationError = "Empty raw response output.";
            return McpVerificationResultStatus.FAILED;
        }

        // Validate basic properties: e.g. for "read_file", check if output matches contract constraints.
        if (contract.ToolName.Equals("read_file", StringComparison.OrdinalIgnoreCase))
        {
            if (rawOutput.Contains("File not found") || rawOutput.Contains("Access denied"))
            {
                validationError = "File system operation failed on target file.";
                return McpVerificationResultStatus.FAILED;
            }
        }

        // Simulating contradiction: if output explicitly states error or failure but is passed to verify
        if (rawOutput.Contains("Exception:") || rawOutput.Contains("Error:"))
        {
            validationError = "Response contains error indicator.";
            return McpVerificationResultStatus.CONTRADICTED;
        }

        return McpVerificationResultStatus.VERIFIED;
    }
}
