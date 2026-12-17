namespace PayerLens.Domain.Constants;

/// <summary>
/// MongoDB collection names in the operational <c>payerlens</c> database.
/// The Insights service owns its own collections in a separate database; they are not listed here.
/// </summary>
public static class CollectionNames
{
    public const string Members = "members";
    public const string Providers = "providers";
    public const string Claims = "claims";
    public const string PriorAuthorizations = "prior_authorizations";
    public const string AnalyticsSnapshots = "analytics_snapshots";
}
