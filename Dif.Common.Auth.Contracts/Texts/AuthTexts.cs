namespace Dif.Common.Auth.Contracts.Texts;

using System.Globalization;
using System.Resources;

/// <summary>The package texts: <c>Resources/AuthTexts.resx</c> (French, the neutral culture) and <c>AuthTexts.en.resx</c>.</summary>
public sealed class AuthTexts : IAuthTexts
{
    public const string BaseName = "Dif.Common.Auth.Contracts.Resources.AuthTexts";

    private readonly AuthTextOptions _options;

    public AuthTexts(AuthTextOptions options)
    {
        ArgumentNullException.ThrowIfNull(options);
        _options = options;
    }

    public static ResourceManager PackageResources { get; } = new(BaseName, typeof(AuthTexts).Assembly);

    public string this[string key]
    {
        get
        {
            ArgumentException.ThrowIfNullOrWhiteSpace(key);
            return _options.AdditionalResources.Append(PackageResources)
                .Select(resources => resources.GetString(key, Culture))
                .FirstOrDefault(text => text is not null) ?? key;
        }
    }

    private CultureInfo Culture => _options.Culture ?? CultureInfo.CurrentUICulture;

    public string Format(string key, params object?[] arguments) => string.Format(Culture, this[key], arguments);
}
