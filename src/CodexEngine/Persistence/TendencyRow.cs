namespace CodexEngine.Persistence;

/// <summary>
/// Data Transfer Object for reading tendency records from the database.
/// </summary>
public record TendencyRow(
    string Scope,
    string Dimension,
    double Alpha,
    double Beta,
    string LastSeen
);
