using System;

namespace CodexEngine.Parser;

public enum CorrelationStatus
{
    STATIC_ONLY,
    RUNTIME_ONLY,
    STATIC_RUNTIME_CORRELATED,
    STATIC_RUNTIME_CONTRADICTED
}

public class RuntimeCorrelationEngine
{
    public CorrelationStatus Correlate(
        bool hasStaticConnection,
        bool hasRuntimeExecution,
        string staticToolName,
        string runtimeToolName)
    {
        if (hasStaticConnection && !hasRuntimeExecution)
        {
            return CorrelationStatus.STATIC_ONLY;
        }

        if (!hasStaticConnection && hasRuntimeExecution)
        {
            return CorrelationStatus.RUNTIME_ONLY;
        }

        if (hasStaticConnection && hasRuntimeExecution)
        {
            if (staticToolName.Equals(runtimeToolName, StringComparison.OrdinalIgnoreCase))
            {
                return CorrelationStatus.STATIC_RUNTIME_CORRELATED;
            }
            else
            {
                return CorrelationStatus.STATIC_RUNTIME_CONTRADICTED;
            }
        }

        return CorrelationStatus.STATIC_ONLY;
    }
}
