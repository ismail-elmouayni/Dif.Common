namespace Dif.Common.Emailing.Tests.Support;

using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;

/// <summary>
/// The templates a test host declares, with every kind of rule: mandatory link and value, optional link, no link. The sample product name and
/// texts are data that the moved assertions read; the packages know none of them.
/// </summary>
internal static class EmailTemplateIds
{
    public const string PasswordReset = "password-reset";
    public const string AccountCreation = "account-creation";
    public const string PasswordChanged = "password-changed";
    public const string ProductName = "Compta.AI";

    public static readonly IReadOnlyList<string> All = [PasswordReset, AccountCreation, PasswordChanged];

    private static readonly string[] _links = ["recovery_url", "confirmation_url", "logo_url"];

    public static readonly EmailTemplateDefinitions Definitions = new EmailTemplateDefinitions()
        .Add(new EmailTemplateDefinition(PasswordReset, ["recovery_url", "validity_duration"], [], _links))
        .Add(new EmailTemplateDefinition(AccountCreation, ["confirmation_url"], ["logo_url"], _links))
        .Add(new EmailTemplateDefinition(PasswordChanged, ["changed_at"], [], _links));

    public static IReadOnlyList<string> MandatoryKeys(string id) => Definitions.Find(id)!.MandatoryKeys;

    public static Stream OpenSeed() => typeof(EmailTemplateIds).Assembly.GetManifestResourceStream("sample-templates.json")!;

    public static string SeedJson()
    {
        using var reader = new StreamReader(OpenSeed());
        return reader.ReadToEnd();
    }

    /// <summary>The options of a host with these templates.</summary>
    public static EmailingOptions Options(bool withSeed = true)
    {
        var options = new EmailingOptions { ProductName = ProductName, SeedCatalog = withSeed ? OpenSeed : null };
        foreach (var definition in Definitions)
        {
            options.Templates.Add(definition);
        }

        return options;
    }
}
