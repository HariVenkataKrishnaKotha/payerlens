namespace PayerLens.Domain.Members;

/// <summary>A chronic condition with its onset date. <see cref="System"/> is "SNOMED-CT".</summary>
public sealed record ChronicCondition(string Code, string System, string Display, DateOnly Onset);
