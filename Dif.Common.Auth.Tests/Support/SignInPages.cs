namespace Dif.Common.Auth.Tests.Support;

using System.Globalization;
using Dif.Common.Auth.Api;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Contracts.Texts;

internal static class SignInPages
{
    /// <summary>The page of a product that sets its own name, sentence and theme key, in French.</summary>
    public static SignInPage Product() => Create("Compta.AI", "fr", new AuthPageOptions
    {
        Subtitle = "Accédez à la comptabilité de vos sociétés.",
        ThemeStorageKey = "dif-theme",
    });

    public static SignInPage Create(string productName, string culture, AuthPageOptions page) => new(
        new AuthServerOptions { ProductName = productName, Page = page },
        new AuthEmailOptions(),
        new AuthTexts(new AuthTextOptions { Culture = CultureInfo.GetCultureInfo(culture) }));
}
