namespace Dif.Common.Auth.Web.Session;

/// <summary>The address of the API and the connections every circuit shares.</summary>
internal sealed class AuthApiConnection(Func<Uri> address) : IDisposable
{
    public Uri Address => address();

    public SocketsHttpHandler Handler { get; } = new() { PooledConnectionLifetime = TimeSpan.FromMinutes(2) };

    public void Dispose() => Handler.Dispose();
}
