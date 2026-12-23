namespace Dif.Common.Emailing.Infrastructure.Templates;

/// <summary>
/// <c>Emailing:TemplatesPath</c>. The writable catalog. Empty means <c>{ContentRoot}/App_Data/email-templates.json</c>, resolved at
/// registration. The file is never inside appsettings and is never rewritten by the appsettings loader.
/// </summary>
public sealed class EmailCatalogOptions
{
    public string TemplatesPath { get; set; } = string.Empty;
}
