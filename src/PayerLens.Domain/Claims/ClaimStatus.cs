namespace PayerLens.Domain.Claims;

/// <summary>Adjudication state of a claim. Stored as the member name.</summary>
public enum ClaimStatus
{
    Adjudicated,
    Denied,
    Pending,
}
