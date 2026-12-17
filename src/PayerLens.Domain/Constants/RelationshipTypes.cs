namespace PayerLens.Domain.Constants;

/// <summary>Neo4j relationship types.</summary>
public static class RelationshipTypes
{
    public const string Referred = "REFERRED";
    public const string TreatedBy = "TREATED_BY";
    public const string WorksAt = "WORKS_AT";
    public const string AttributedTo = "ATTRIBUTED_TO";
}
