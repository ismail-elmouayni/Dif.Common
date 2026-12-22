using System.Globalization;
using System.Text.Json;
using Dif.Common.AiHarness.Application.Capabilities;
using Dif.Common.AiHarness.Application.Common;
using Dif.Common.AiHarness.Application.Options;
using Dif.Common.AiHarness.Application.Ports;
using Dif.Common.AiHarness.Application.Ports.Storage;
using Dif.Common.AiHarness.Application.Providers;
using Dif.Common.AiHarness.Application.Texts;
using Dif.Common.AiHarness.Contracts;
using Dif.Common.AiHarness.Domain.Enums;
using Dif.Common.AiHarness.Domain.Policy;
using Dif.Common.AiHarness.Domain.ValueObjects;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Transactions;
using FluentResults;

namespace Dif.Common.AiHarness.Application.Policy.UpdateAiPolicy;

/// <summary>Saves the administrator's policy. The change is audited in the same transaction.</summary>
public sealed class UpdateAiPolicyCommandHandler(
    IAiHostContext host,
    IAiTenantDirectory tenants,
    IAiPolicyStore policies,
    AiCapabilityRegistry registry,
    AiProviderCatalog providers,
    IAiAuditStore audit,
    IUnitOfWork unitOfWork,
    AiPolicyRuleSet ruleSet,
    LocalAiModelOptions? local = null) : ICommandHandler<UpdateAiPolicyCommand, AiPolicyResponse>
{
    public async Task<Result<AiPolicyResponse>> HandleAsync(UpdateAiPolicyCommand command, CancellationToken cancellationToken)
    {
        if (host.TenantId != command.TenantId)
        {
            return Result.Fail<AiPolicyResponse>(AiPolicyFailures.TenantNotFound(command.TenantId));
        }

        if (!await AiTenantAccess.IsAdministratorAsync(host, tenants, command.TenantId, cancellationToken))
        {
            return Result.Fail<AiPolicyResponse>(AiTenantAccess.NotAdministrator(AiServerTexts.Get("Access.AdminOnlyPolicyUpdate")));
        }

        var rules = new List<AiPolicyRule>();
        foreach (var rule in command.Rules)
        {
            if (!AiCapabilityFamily.TryParse(rule.Family, out var family)
                || !Enum.TryParse<AiEffectLevel>(rule.Level, ignoreCase: true, out var level)
                || !Enum.TryParse<AiPolicyDecision>(rule.Decision, ignoreCase: true, out var decision))
            {
                return Result.Fail<AiPolicyResponse>(AiPolicyFailures.Invalid(AiServerTexts.Get("Policy.RuleUnknown"), nameof(command.Rules)));
            }

            if (!registry.Supports(family, level))
            {
                return Result.Fail<AiPolicyResponse>(AiPolicyFailures.Invalid(
                    string.Format(CultureInfo.InvariantCulture, AiServerTexts.Get("Policy.NoCapability"), family.Name, level),
                    nameof(command.Rules)));
            }

            rules.Add(new AiPolicyRule(family, level, decision));
        }

        var allowed = new List<AiProviderId>();
        foreach (var name in command.AllowedProviders)
        {
            if (!AiProviderId.TryParse(name, out var provider) || !providers.TryGet(provider, out var descriptor))
            {
                return Result.Fail<AiPolicyResponse>(AiPolicyFailures.Invalid(AiServerTexts.Get("Connection.ProviderUnavailable"), nameof(command.AllowedProviders)));
            }

            // An external MCP client has its own switch, and the platform assistant needs its offer: neither is allowed as a plain provider.
            if (descriptor.AuthMode == AiProviderAuthMode.ExternalClient)
            {
                return Result.Fail<AiPolicyResponse>(AiPolicyFailures.Invalid(
                    AiServerTexts.Get("Policy.ExternalClientsNotProvider"),
                    nameof(command.AllowedProviders)));
            }

            if (descriptor.AuthMode == AiProviderAuthMode.PlatformManaged && local is not { Offered: true })
            {
                return Result.Fail<AiPolicyResponse>(AiPolicyFailures.Invalid(
                    AiServerTexts.Get("Policy.LocalNotOffered"),
                    nameof(command.AllowedProviders)));
            }

            allowed.Add(provider);
        }

        var existing = await policies.FindAsync(command.TenantId, cancellationToken);
        var policy = existing ?? TenantAiPolicy.Create(command.TenantId);
        var replaced = policy.ReplaceRules(rules, ruleSet);
        if (replaced.IsFailed)
        {
            return Result.Fail<AiPolicyResponse>(replaced.Errors);
        }

        policy.SetEnabled(command.Enabled);
        policy.SetAllowedProviders(allowed);
        if (command.AllowExternalMcpClients is { } externalMcp)
        {
            policy.SetExternalMcpAccess(externalMcp);
        }

        if (existing is null)
        {
            policies.Add(policy);
        }

        audit.Record(
            command.TenantId,
            "ai.policy.updated",
            "TenantAiPolicy",
            command.TenantId.ToString(),
            JsonSerializer.Serialize(new { enabled = command.Enabled, providers = allowed.Count, rules = rules.Count }, AiJson.Options));

        // The external switch has its own audit row, written only when the administrator touched it.
        if (command.AllowExternalMcpClients is { } changed)
        {
            audit.Record(command.TenantId, "ai.policy_mcp", "TenantAiPolicy", command.TenantId.ToString(), JsonSerializer.Serialize(new { allowed = changed }, AiJson.Options));
        }

        try
        {
            await unitOfWork.SaveChangesAsync(cancellationToken);
        }
        catch (AiConcurrentChangeException)
        {
            // Another administrator saved the policy since it was read: the rules and switches of this request are not applied.
            return Result.Fail<AiPolicyResponse>(AiPolicyFailures.Conflict(AiServerTexts.Get("Policy.Conflict")));
        }

        return Result.Ok(AiPolicyMapping.ToResponse(policy, AiPolicyCombinations.From(registry)));
    }
}
