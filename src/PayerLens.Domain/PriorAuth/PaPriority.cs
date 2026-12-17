namespace PayerLens.Domain.PriorAuth;

/// <summary>Request priority; sets the decision deadline. Stored as the member name.</summary>
public enum PaPriority
{
    Expedited,
    Standard,
}
