namespace Dif.Common.Auth.Client.Session;

/// <summary>Which answer of the token endpoint ends a session.</summary>
public enum RefreshPolicy
{
    /// <summary>Every answer without tokens ends the session. For a web application, where signing in again is one redirect.</summary>
    AnyRefusal,

    /// <summary>Only <c>invalid_grant</c> ends the session; any other answer without tokens is an outage. For a mobile application.</summary>
    InvalidGrantOnly,
}
