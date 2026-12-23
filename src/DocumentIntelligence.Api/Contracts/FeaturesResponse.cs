namespace DocumentIntelligence.Api.Contracts;

/// <summary>Optional features of this installation, so a client can hide what is switched off.</summary>
public sealed record FeaturesResponse(bool SearchByMeaning, bool Questions, bool Chat);
