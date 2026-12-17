namespace PayerLens.Domain.PriorAuth;

/// <summary>
/// A prior authorization request with the fields the CMS-0057-F metrics need.
/// All timestamps are UTC instants. <see cref="DeadlineAt"/> and <see cref="Status"/> are derived
/// when the PA is generated; <see cref="DecidedAt"/> is null while pending.
/// </summary>
public sealed record PriorAuthorization(
    string AuthId,
    string MemberId,
    string PlanId,
    string ContractId,
    string RequestingNpi,
    string ServiceCode,
    string ServiceSystem,
    string ServiceDescription,
    PaPriority Priority,
    DateTimeOffset RequestedAt,
    DateTimeOffset? DecidedAt,
    bool ExtensionApplied,
    DateTimeOffset DeadlineAt,
    PaDecision? Decision,
    AppealOutcome? AppealOutcome,
    PaStatus Status,
    DateTimeOffset UpdatedAt);
