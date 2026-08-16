using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public record McpInputContract(
    string Name,
    string ExpectedType,
    bool IsRequired
);

public record McpOutputContract(
    string ExpectedType,
    string OutputFormat
);

public record McpCapabilityContract(
    string ServerName,
    string ToolName,
    IReadOnlyList<McpInputContract> Inputs,
    McpOutputContract Output,
    IReadOnlyList<string> Preconditions,
    IReadOnlyList<string> Postconditions
);
