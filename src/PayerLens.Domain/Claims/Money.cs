namespace PayerLens.Domain.Claims;

/// <summary>The four amounts on a claim line or claim total.</summary>
public sealed record Money(decimal Charged, decimal Allowed, decimal Paid, decimal MemberResponsibility);
