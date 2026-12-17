using PayerLens.Domain.Common;

namespace PayerLens.Domain.Providers;

/// <summary>A provider (synthetic NPI). <see cref="Specialty"/> keeps the source data's spelling.</summary>
public sealed record Provider(
    string Npi,
    string DisplayName,
    string Specialty,
    string Gender,
    OrganizationRef Organization,
    Address Address,
    NetworkStatus NetworkStatus,
    ProviderStats Stats,
    DateTimeOffset UpdatedAt);
