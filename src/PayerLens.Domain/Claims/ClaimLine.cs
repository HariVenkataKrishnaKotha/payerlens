namespace PayerLens.Domain.Claims;

/// <summary>
/// One service line. <see cref="ProcedureSystem"/> is "SNOMED-CT", "CPT", "HCPCS", "RxNorm" or "LOINC".
/// <see cref="DiagnosisPointers"/> refer to <see cref="Diagnosis.Sequence"/> on the claim.
/// </summary>
public sealed record ClaimLine(
    int LineNumber,
    string ProcedureCode,
    string ProcedureSystem,
    IReadOnlyList<string> Modifiers,
    decimal Units,
    string PlaceOfService,
    IReadOnlyList<int> DiagnosisPointers,
    Money Amounts);
