namespace Dif.Common.Auth.Contracts;

/// <summary>Identical for a new and an already-registered email, so the response never discloses account existence.</summary>
public sealed record RegisterUserResponse(string Message);
