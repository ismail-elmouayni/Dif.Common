namespace Dif.Common.Auth.Contracts.Texts;

using System.Globalization;
using System.Resources;

public sealed class AuthTextOptions
{
    /// <summary>The language of every text. Null follows the culture of the request.</summary>
    public CultureInfo? Culture { get; set; }

    /// <summary>Resources of the host. Their keys win over the package ones, in list order.</summary>
    public IList<ResourceManager> AdditionalResources { get; } = [];
}
