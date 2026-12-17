namespace PayerLens.Domain.Claims;

/// <summary>A diagnosis on a claim. <see cref="System"/> is "SNOMED-CT" or "ICD-10-CM".</summary>
public sealed record Diagnosis(string Code, string System, int Sequence);
