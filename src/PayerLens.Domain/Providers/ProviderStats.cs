namespace PayerLens.Domain.Providers;

/// <summary>Activity counts from the source data.</summary>
public sealed record ProviderStats(int Encounters, int Procedures);
