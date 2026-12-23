namespace Dif.Common.Auth.Tests.Support;

using System.Globalization;
using Dif.Common.Auth.Contracts.Texts;

internal static class FrenchTexts
{
    public static readonly IAuthTexts Instance = new AuthTexts(new AuthTextOptions { Culture = CultureInfo.GetCultureInfo("fr") });
}
