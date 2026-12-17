namespace PayerLens.Domain.PriorAuth;

/// <summary>
/// Effective status: Pending with no decision; Approved if approved or the denial was overturned
/// on appeal; otherwise Denied.
/// </summary>
public enum PaStatus
{
    Approved,
    Denied,
    Pending,
}
