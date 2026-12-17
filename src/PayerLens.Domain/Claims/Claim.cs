namespace PayerLens.Domain.Claims;

/// <summary>
/// A medical or pharmacy claim. <see cref="PriorAuthId"/> is the one link between claims and
/// prior authorizations (claim to PA, as a real claim carries the authorization number);
/// the PA does not point back.
/// </summary>
public sealed record Claim(
    string ClaimId,
    ClaimType ClaimType,
    string MemberId,
    string PlanId,
    string RenderingNpi,
    string? ReferringNpi,
    string BillingOrgId,
    DateOnly ServiceDate,
    DateOnly? ServiceEndDate,
    string PlaceOfService,
    IReadOnlyList<Diagnosis> Diagnoses,
    IReadOnlyList<ClaimLine> Lines,
    Money Totals,
    ClaimStatus Status,
    string? DenialReason,
    string? PriorAuthId,
    bool IsSynthSalt,
    string? SaltScenario,
    DateTimeOffset CreatedAt);
