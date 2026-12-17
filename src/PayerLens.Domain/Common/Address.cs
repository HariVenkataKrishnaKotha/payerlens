namespace PayerLens.Domain.Common;

/// <summary>A postal address. <see cref="County"/> is known for members, not for providers.</summary>
public sealed record Address(string City, string State, string Zip, string? County);
