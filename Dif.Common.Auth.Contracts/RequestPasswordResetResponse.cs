namespace Dif.Common.Auth.Contracts;

/// <summary>Fixed generic message, returned whether or not the email belongs to an account.</summary>
public sealed record RequestPasswordResetResponse(string Message);
