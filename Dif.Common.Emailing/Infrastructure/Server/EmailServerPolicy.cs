namespace Dif.Common.Emailing.Infrastructure.Server;

using System.Net;
using System.Net.Sockets;
using Dif.Common.Emailing.Application;
using Dif.Common.Emailing.Domain;
using FluentResults;
using Microsoft.Extensions.Options;

/// <summary>
/// Allow-lists for the test API. A host is approved when it is the configured baseline host or listed in <c>Emailing:TestApi:AllowedHosts</c>.
/// Loopback names are approved only in local environments. An approved host that is not listed explicitly must not resolve to a loopback, private,
/// link-local or metadata address. Recipients: the operator's own address or an approved domain.
/// </summary>
public sealed class EmailServerPolicy(
    IOptions<SmtpEmailOptions> baseline,
    EmailingTestApiOptions options,
    IEmailingEnvironment environment) : IEmailServerPolicy
{
    private static readonly IPAddress _metadataAddress = IPAddress.Parse("169.254.169.254");

    public async Task<Result> ValidateHostAsync(string host, CancellationToken cancellationToken)
    {
        var name = (host ?? string.Empty).Trim();
        var isLoopback = IsLoopbackName(name);
        if (isLoopback)
        {
            return environment.IsDevelopment ? Result.Ok() : NotAllowed();
        }

        var listed = options.AllowedHosts.Any(entry => string.Equals(entry, name, StringComparison.OrdinalIgnoreCase));
        var baselineHost = string.Equals(baseline.Value.Host, name, StringComparison.OrdinalIgnoreCase);
        if (!listed && !baselineHost)
        {
            return NotAllowed();
        }

        if (listed)
        {
            return Result.Ok();
        }

        return await IsSafeAddressAsync(name, cancellationToken) ? Result.Ok() : NotAllowed();
    }

    public Result<string> ValidateRecipient(string recipient, string? operatorEmail)
    {
        var normalized = EmailAddress.Normalize(recipient, "To");
        if (normalized.IsFailed)
        {
            return Result.Fail<string>(EmailingErrors.Problem(EmailingErrors.RecipientNotAllowed, "The recipient is not approved.", "To"));
        }

        if (operatorEmail is not null && string.Equals(normalized.Value, operatorEmail.Trim(), StringComparison.OrdinalIgnoreCase))
        {
            return Result.Ok(normalized.Value);
        }

        var domain = normalized.Value[(normalized.Value.IndexOf('@', StringComparison.Ordinal) + 1)..];
        return options.AllowedRecipientDomains.Any(entry => string.Equals(entry, domain, StringComparison.OrdinalIgnoreCase))
            ? Result.Ok(normalized.Value)
            : Result.Fail<string>(EmailingErrors.Problem(EmailingErrors.RecipientNotAllowed, "The recipient is not approved.", "To"));
    }

    private async Task<bool> IsSafeAddressAsync(string name, CancellationToken cancellationToken)
    {
        if (IPAddress.TryParse(name, out var literal))
        {
            return !IsUnsafe(literal) || options.AllowPrivateHosts;
        }

        try
        {
            var addresses = await Dns.GetHostAddressesAsync(name, cancellationToken);
            return addresses.Length > 0 && (options.AllowPrivateHosts || addresses.All(address => !IsUnsafe(address)));
        }
        catch (SocketException)
        {
            return false;
        }
    }

    /// <summary>
    /// Blocks loopback, unspecified, "this network" (0.0.0.0/8), private (RFC 1918), carrier-grade NAT (100.64.0.0/10), link-local, unique-local
    /// IPv6 and the metadata address. An IPv4-mapped IPv6 literal is judged as the IPv4 address it names.
    /// </summary>
    private static bool IsUnsafe(IPAddress address)
    {
        var candidate = Normalize(address);
        if (candidate.Equals(_metadataAddress) || IPAddress.IsLoopback(candidate))
        {
            return true;
        }

        if (candidate.AddressFamily == AddressFamily.InterNetworkV6)
        {
            var bytes = candidate.GetAddressBytes();
            return bytes.All(octet => octet == 0)
                || (bytes[0] & 0xFE) == 0xFC
                || (bytes[0] == 0xFE && (bytes[1] & 0xC0) == 0x80);
        }

        var octets = candidate.GetAddressBytes();
        return octets[0] switch
        {
            0 => true,
            10 => true,
            100 => octets[1] is >= 64 and <= 127,
            172 => octets[1] is >= 16 and <= 31,
            192 => octets[1] == 168,
            169 => octets[1] == 254,
            _ => false,
        };
    }

    private static IPAddress Normalize(IPAddress address) => address.IsIPv4MappedToIPv6 ? address.MapToIPv4() : address;

    private static bool IsLoopbackName(string name) =>
        string.Equals(name, "localhost", StringComparison.OrdinalIgnoreCase)
        || (IPAddress.TryParse(name, out var address) && IPAddress.IsLoopback(Normalize(address)));

    private static Result NotAllowed() => Result.Fail(EmailingErrors.Problem(EmailingErrors.HostNotAllowed, "The SMTP host is not approved for this operation.", "Host"));
}
