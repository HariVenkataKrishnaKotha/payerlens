namespace PayerLens.Domain.Claims;

/// <summary>Kind of claim. Stored as the member name (for example "Professional").</summary>
public enum ClaimType
{
    Professional,
    Institutional,
    Pharmacy,
}
