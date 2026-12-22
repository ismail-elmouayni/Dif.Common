namespace Dif.Common.AiHarness.Application.Chat;

using Dif.Common.AiHarness.Application.Texts;

/// <summary>
/// The notices the turn stores in the conversation. They are the server's texts of the package; a host replaces them through its resources.
/// No notice names a provider other than the one of the conversation.
/// </summary>
public static class AiChatNotices
{
    public static string ConnectionUnusable => AiServerTexts.Get("Notice.ConnectionUnusable");
    public static string ProviderUnavailable => AiServerTexts.Get("Notice.ProviderUnavailable");
    public static string ToolsUnavailable => AiServerTexts.Get("Notice.ToolsUnavailable");
    public static string Stopped => AiServerTexts.Get("Notice.Stopped");
    public static string Busy => AiServerTexts.Get("Notice.Busy");
    public static string Disabled => AiServerTexts.Get("Notice.Disabled");
    public static string ProviderDisabled => AiServerTexts.Get("Notice.ProviderDisabled");
    public static string LocalNotOffered => AiServerTexts.Get("Notice.LocalNotOffered");
    public static string LocalNotValidated => AiServerTexts.Get("Notice.LocalNotValidated");
    public static string LocalConfigurationInvalid => AiServerTexts.Get("Notice.LocalConfigurationInvalid");
    public static string LocalInferenceError => AiServerTexts.Get("Notice.LocalInferenceError");
    public static string LocalEngineRefused => AiServerTexts.Get("Notice.LocalEngineRefused");
    public static string KeyRevoked => AiServerTexts.Get("Notice.KeyRevoked");
    public static string KeyUnreadable => AiServerTexts.Get("Notice.KeyUnreadable");
    public static string ModelUnavailable => AiServerTexts.Get("Notice.ModelUnavailable");
    public static string RateLimited => AiServerTexts.Get("Notice.RateLimited");
    public static string ProviderNoAnswer => AiServerTexts.Get("Notice.ProviderNoAnswer");
    public static string ContextLimit => AiServerTexts.Get("Notice.ContextLimit");
    public static string Truncated => AiServerTexts.Get("Notice.Truncated");
    public static string ConfirmationNeeded => AiServerTexts.Get("Notice.ConfirmationNeeded");
    public static string ConfirmationPending => AiServerTexts.Get("Notice.ConfirmationPending");
    public static string BudgetReached => AiServerTexts.Get("Notice.BudgetReached");
    public static string Expired => AiServerTexts.Get("Notice.Expired");
    public static string ImpersonationRefused => AiServerTexts.Get("Notice.ImpersonationRefused");
    public static string Interrupted => AiServerTexts.Get("Notice.Interrupted");
    public static string NotInterrupted => AiServerTexts.Get("Notice.NotInterrupted");
    public static string NoRunningTurn => AiServerTexts.Get("Notice.NoRunningTurn");
    public static string UnfinishedTurn => AiServerTexts.Get("Notice.UnfinishedTurn");
    public static string EmptyMessage => AiServerTexts.Get("Notice.EmptyMessage");
    public static string MessageTooLong => AiServerTexts.Get("Notice.MessageTooLong");
    public static string UnknownProvider => AiServerTexts.Get("Notice.UnknownProvider");
    public static string Confirmation => AiServerTexts.Get("Notice.Confirmation");
    public static string ToolLimitReached => AiServerTexts.Get("Notice.ToolLimitReached");
    public static string TimeLimit => AiServerTexts.Get("Notice.TimeLimit");
}
