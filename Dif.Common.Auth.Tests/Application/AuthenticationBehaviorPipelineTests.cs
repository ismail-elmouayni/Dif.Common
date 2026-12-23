namespace Dif.Common.Auth.Tests.Application;

using Dif.Common.UseCaseHandling.Extensions;
using Dif.Common.UseCaseHandling.Handlers;
using Dif.Common.UseCaseHandling.Pipeline;
using FluentResults;
using Dif.Common.UseCaseHandling.Pipeline.Behaviors.Authentication;
using Dif.Common.Auth.Application;
using Dif.Common.Auth.Application.ChangePassword;
using Dif.Common.Auth.Application.SignOut;
using Microsoft.Extensions.DependencyInjection;
using Microsoft.Extensions.Logging;

/// <summary>
/// Exercises the real mediator pipeline (not a handler fixture) to prove
/// <see cref="AuthenticationBehavior{TRequest, TResponse}"/> is opt-in — it gates only requests that implement
/// <see cref="IRequireAuthentication"/> (<see cref="ChangePasswordCommand"/>, <see cref="SignOutCommand"/>) and has
/// no effect on a query such as <see cref="PingQuery"/>.
/// </summary>
public sealed class AuthenticationBehaviorPipelineTests
{
    private sealed class FakeCurrentPrincipalAccessor(bool isAuthenticated) : ICurrentPrincipalAccessor
    {
        public bool IsAuthenticated { get; } = isAuthenticated;
    }

    private static ServiceProvider BuildProvider(
        bool principalAuthenticated,
        Mock<IAuthCaller> currentUser,
        Mock<IAuthAccountService> identity)
    {
        var services = new ServiceCollection();
        services.AddLogging();
        services.AddMediatorPipeline(typeof(AuthenticationBehaviorPipelineTests).Assembly, typeof(SignOutCommand).Assembly);
        services.AddScoped(typeof(IPipelineBehavior<,>), typeof(AuthenticationBehavior<,>));
        services.AddScoped(_ => currentUser.Object);
        services.AddScoped(_ => identity.Object);
        services.AddScoped<ICurrentPrincipalAccessor>(_ => new FakeCurrentPrincipalAccessor(principalAuthenticated));
        return services.BuildServiceProvider();
    }

    [Fact]
    public async Task SignOutCommand_WithUnauthenticatedPrincipal_FailsBeforeTheHandlerRuns()
    {
        // IAuthCaller (the handler's own inline guard) says authenticated, so a failure here can only
        // come from the pipeline behavior rejecting it first — isolating the new behavior from the pre-existing
        // inline check in SignOutCommandHandler.
        var currentUser = new Mock<IAuthCaller>();
        currentUser.SetupGet(x => x.IsAuthenticated).Returns(true);
        currentUser.SetupGet(x => x.Subject).Returns("subject-1");
        var identity = new Mock<IAuthAccountService>();

        using var provider = BuildProvider(principalAuthenticated: false, currentUser, identity);
        var mediator = provider.GetRequiredService<IMediator>();

        var result = await mediator.SendAsync(new SignOutCommand());

        Assert.True(result.IsFailed);
        identity.Verify(x => x.SignOutAsync(It.IsAny<string>(), It.IsAny<CancellationToken>()), Times.Never);
    }

    [Fact]
    public async Task ChangePasswordCommand_WithUnauthenticatedPrincipal_FailsBeforeTheHandlerRuns()
    {
        var currentUser = new Mock<IAuthCaller>();
        currentUser.SetupGet(x => x.IsAuthenticated).Returns(true);
        currentUser.SetupGet(x => x.Subject).Returns("subject-1");
        var identity = new Mock<IAuthAccountService>();

        using var provider = BuildProvider(principalAuthenticated: false, currentUser, identity);
        var mediator = provider.GetRequiredService<IMediator>();

        var result = await mediator.SendAsync(new ChangePasswordCommand("Current-Passw0rd!", "New-Passw0rd!"));

        Assert.True(result.IsFailed);
        identity.Verify(
            x => x.ChangePasswordAsync(It.IsAny<string>(), It.IsAny<string>(), It.IsAny<string>(), It.IsAny<CancellationToken>()),
            Times.Never);
    }

    [Fact]
    public async Task SignOutCommand_WithAuthenticatedPrincipal_ReachesTheHandler()
    {
        var currentUser = new Mock<IAuthCaller>();
        currentUser.SetupGet(x => x.IsAuthenticated).Returns(true);
        currentUser.SetupGet(x => x.Subject).Returns("subject-1");
        var identity = new Mock<IAuthAccountService>();
        identity
            .Setup(x => x.SignOutAsync("subject-1", It.IsAny<CancellationToken>()))
            .ReturnsAsync(Dif.Common.ResultExtensions.ResultExtensions.Success());

        using var provider = BuildProvider(principalAuthenticated: true, currentUser, identity);
        var mediator = provider.GetRequiredService<IMediator>();

        var result = await mediator.SendAsync(new SignOutCommand());

        Assert.True(result.IsSuccess);
        identity.Verify(x => x.SignOutAsync("subject-1", It.IsAny<CancellationToken>()), Times.Once);
    }

    [Fact]
    public async Task PingQuery_WithUnauthenticatedPrincipal_IsUnaffected()
    {
        // PingQuery does not implement IRequireAuthentication:
        // AuthenticationBehavior must be a no-op pass-through for it regardless of the principal's state.
        var currentUser = new Mock<IAuthCaller>();
        var identity = new Mock<IAuthAccountService>();

        using var provider = BuildProvider(principalAuthenticated: false, currentUser, identity);
        var mediator = provider.GetRequiredService<IMediator>();

        var result = await mediator.SendAsync<PingQuery, PingResponse>(new PingQuery());

        Assert.True(result.IsSuccess);
        Assert.Equal("Pong", result.Value.Message);
    }

    public sealed record PingResponse(string Message);

    public sealed record PingQuery : IQuery<PingResponse>;

    public sealed class PingQueryHandler : IQueryHandler<PingQuery, PingResponse>
    {
        public Task<Result<PingResponse>> HandleAsync(PingQuery query, CancellationToken cancellationToken) =>
            Task.FromResult(Result.Ok(new PingResponse("Pong")));
    }
}
