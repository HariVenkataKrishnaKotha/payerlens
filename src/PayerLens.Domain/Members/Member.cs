using PayerLens.Domain.Common;

namespace PayerLens.Domain.Members;

/// <summary>A plan member (synthetic). <see cref="PcpNpi"/> is the attributed primary care provider.</summary>
public sealed record Member(
    string MemberId,
    string DisplayName,
    DateOnly BirthDate,
    string Gender,
    bool IsDeceased,
    Address Address,
    PlanEnrollment Plan,
    string PcpNpi,
    IReadOnlyList<ChronicCondition> ChronicConditions,
    RiskTier RiskTier,
    DateTimeOffset UpdatedAt);
