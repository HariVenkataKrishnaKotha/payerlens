namespace PayerLens.Domain.Members;

/// <summary>Risk tier from the chronic-condition count: 0 Low, 1-2 Medium, 3+ High. Stored as the member name.</summary>
public enum RiskTier
{
    Low,
    Medium,
    High,
}
