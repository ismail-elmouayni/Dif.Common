namespace Dif.Common.AiHarness.Client.ViewModels;

/// <summary>
/// The element ids of one provider on the account page. The page ViewModel names the element that takes the focus after an action, and the view
/// gives these ids to its elements, so both read them from here.
/// </summary>
public static class AiConnectionElementIds
{
    /// <summary>The heading of the provider card or row (its name).</summary>
    public static string Card(string provider) => $"aih-provider-{provider}";

    /// <summary>The button of a row that opens the provider (Connect or Manage).</summary>
    public static string Open(string provider) => $"aih-connect-{provider}";

    /// <summary>The button of the active card that opens the model step.</summary>
    public static string OpenModel(string provider) => $"aih-model-open-{provider}";

    /// <summary>The button of the active card that opens the key step.</summary>
    public static string OpenKey(string provider) => $"aih-key-open-{provider}";

    /// <summary>The heading of the open step.</summary>
    public static string Step(string provider) => $"aih-step-{provider}";

    /// <summary>The key field.</summary>
    public static string KeyField(string provider) => $"aih-key-{provider}";

    /// <summary>The consent checkbox.</summary>
    public static string Consent(string provider) => $"aih-consent-{provider}";

    /// <summary>The delete button.</summary>
    public static string Delete(string provider) => $"aih-provider-delete-{provider}";
}
