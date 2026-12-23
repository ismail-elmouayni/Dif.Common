namespace Dif.Common.Emailing.Contracts;

/// <summary>Context values used to render a template without sending. Values are never logged or stored.</summary>
public sealed record PreviewEmailTemplateRequest(IReadOnlyDictionary<string, string> Values);
