namespace Dif.Common.Auth.Tests.Application;

using Dif.Common.Auth.Application.ChangePassword;
using Dif.Common.Auth.Application.ConfirmEmail;
using Dif.Common.Auth.Application.RegisterUser;
using Dif.Common.Auth.Application.SignOut;

/// <summary>
/// LoggingBehavior writes every request with its <c>ToString</c>. Commands carrying passwords, tokens or addresses must not
/// print them.
/// </summary>
public class AuthCommandRedactionTests
{
    private const string _password = "Hunter2-Passw0rd!";
    private const string _currentPassword = "Old-Passw0rd-Value";
    private const string _token = "CfDJ8-opaque-token-value";
    private const string _email = "jane.doe@example.test";

    [Fact]
    public void RegisterUserCommand_WhenLogged_ShouldNotPrintAddressOrPassword()
    {
        // Arrange
        var command = new RegisterUserCommand(_email, _password, "Jane Doe");

        // Act
        var text = command.ToString();

        // Assert
        Assert.Multiple(
            () => Assert.DoesNotContain(_email, text, StringComparison.Ordinal),
            () => Assert.DoesNotContain(_password, text, StringComparison.Ordinal),
            () => Assert.DoesNotContain("Jane Doe", text, StringComparison.Ordinal),
            () => Assert.Contains("RegisterUserCommand", text, StringComparison.Ordinal),
            () => Assert.Contains("<redacted>", text, StringComparison.Ordinal));
    }

    [Fact]
    public void ChangePasswordCommand_WhenLogged_ShouldNotPrintAnyPassword()
    {
        // Arrange
        var command = new ChangePasswordCommand(_currentPassword, _password);

        // Act
        var text = command.ToString();

        // Assert
        Assert.Multiple(
            () => Assert.DoesNotContain(_currentPassword, text, StringComparison.Ordinal),
            () => Assert.DoesNotContain(_password, text, StringComparison.Ordinal),
            () => Assert.Contains("ChangePasswordCommand", text, StringComparison.Ordinal),
            () => Assert.Contains("<redacted>", text, StringComparison.Ordinal));
    }

    [Fact]
    public void ConfirmEmailCommand_WhenLogged_ShouldNotPrintUserIdOrToken()
    {
        // Arrange
        var command = new ConfirmEmailCommand("9f0c2a7e-user", _token);

        // Act
        var text = command.ToString();

        // Assert
        Assert.Multiple(
            () => Assert.DoesNotContain(_token, text, StringComparison.Ordinal),
            () => Assert.DoesNotContain("9f0c2a7e-user", text, StringComparison.Ordinal),
            () => Assert.Contains("ConfirmEmailCommand", text, StringComparison.Ordinal),
            () => Assert.Contains("<redacted>", text, StringComparison.Ordinal));
    }
}
