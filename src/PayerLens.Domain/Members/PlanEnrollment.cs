namespace PayerLens.Domain.Members;

/// <summary>The member's plan. <see cref="EffectiveTo"/> is null while the enrollment is open.</summary>
public sealed record PlanEnrollment(
    string PlanId,
    string PlanType,
    string ProductType,
    DateOnly EffectiveFrom,
    DateOnly? EffectiveTo);
