namespace Dif.Common.Auth.Web.Session;

using Microsoft.AspNetCore.Components;

public static class AuthNavigation
{
    /// <summary>Sends the browser to the sign-in and brings it back to the current page afterwards.</summary>
    public static void NavigateToSignIn(this NavigationManager navigation)
    {
        ArgumentNullException.ThrowIfNull(navigation);

        // The sign-in is an endpoint outside the Blazor router, so it needs a real navigation.
        var returnUrl = Uri.EscapeDataString(new Uri(navigation.Uri).PathAndQuery);
        navigation.NavigateTo($"{AuthWebDefaults.LoginPath}?returnUrl={returnUrl}", forceLoad: true);
    }
}
