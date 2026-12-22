namespace Dif.Common.AiHarness.Application.Ports.Storage;

/// <summary>
/// A save lost a race on an AI record (an action confirmed or decided twice). The host persistence maps its own concurrency exception to this one, so
/// the use cases answer with the stored state instead of failing.
/// </summary>
public class AiConcurrentChangeException(string message, Exception? innerException = null) : Exception(message, innerException);
