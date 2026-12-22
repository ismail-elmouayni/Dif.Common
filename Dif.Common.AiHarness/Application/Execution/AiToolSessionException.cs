namespace Dif.Common.AiHarness.Application.Execution;

/// <summary>
/// The tool session of a platform-managed turn could not open or list its tools (the internal server failed or refused the handshake). The turn
/// ends as a provider error with its own notice; no other provider is used.
/// </summary>
public sealed class AiToolSessionException(string message, Exception? inner = null) : Exception(message, inner);
