using System;
using System.Collections.Generic;

namespace CodexEngine.Parser;

public class ConstraintEngine
{
    private readonly HashSet<string> _sanitizers = new(StringComparer.OrdinalIgnoreCase);
    private readonly HashSet<string> _constants = new(StringComparer.OrdinalIgnoreCase);

    public void RegisterSanitizer(string symbolName)
    {
        if (string.IsNullOrEmpty(symbolName)) return;
        _sanitizers.Add(symbolName);
    }

    public void RegisterConstant(string variableName)
    {
        if (string.IsNullOrEmpty(variableName)) return;
        _constants.Add(variableName);
    }

    public bool IsSanitized(string callName)
    {
        return _sanitizers.Contains(callName);
    }

    public bool IsConstant(string varName)
    {
        return _constants.Contains(varName);
    }

    public bool ValidateTaintFlow(string fromVar)
    {
        if (string.IsNullOrEmpty(fromVar)) return false;
        return !_constants.Contains(fromVar);
    }
}
