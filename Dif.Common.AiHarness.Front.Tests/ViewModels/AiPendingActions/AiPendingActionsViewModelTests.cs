using Dif.Common.AiHarness.Client.ViewModels;
using Dif.Common.AiHarness.Front.Tests.ViewModels.Support;

namespace Dif.Common.AiHarness.Front.Tests.ViewModels.AiPendingActions;

/// <summary>The pending confirmations: the count shared with the header, the actions of one host object, and the single-action opening.</summary>
public sealed class AiPendingActionsViewModelTests
{
    private readonly AiPendingActionsFixture _fixture = new();

    [Fact]
    public async Task LoadAsync_WhenActionsPending_ShouldExposeThemAndUpdateTheSharedCount()
    {
        var scenario = _fixture.CreateList()
            .WithPending(2, AiTestData.PendingAction(Guid.NewGuid()), AiTestData.PendingAction(Guid.NewGuid(), minute: 1));

        await scenario.ActAsync(list => list.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.Equal(2, scenario.List.Count),
            () => Assert.Equal(2, scenario.List.Items.Count),
            () => Assert.Equal(2, scenario.Session.PendingCount),
            () => Assert.Null(scenario.List.Error),
            () => Assert.False(scenario.List.Loading));
    }

    [Fact]
    public async Task LoadAsync_WhenUnreachable_ShouldReportUnavailableAndLeaveTheCountAtZero()
    {
        var scenario = _fixture.CreateList().WithPendingNoAnswer();

        await scenario.ActAsync(list => list.LoadAsync(AiTestData.Tenant));

        Assert.Multiple(
            () => Assert.Equal("common.unavailable", scenario.List.Error),
            () => Assert.Empty(scenario.List.Items),
            () => Assert.Equal(0, scenario.Session.PendingCount));
    }

    [Fact]
    public async Task ItemsFor_WhenTargetsAreMixed_ShouldKeepTheTargetOldestFirst()
    {
        var target = Guid.NewGuid();
        var later = AiTestData.PendingAction(Guid.NewGuid(), target, minute: 5);
        var other = AiTestData.PendingAction(Guid.NewGuid(), Guid.NewGuid(), minute: 1);
        var earlier = AiTestData.PendingAction(Guid.NewGuid(), target, minute: 2);
        var scenario = _fixture.CreateList().WithPending(3, later, other, earlier);
        await scenario.ActAsync(list => list.LoadAsync(AiTestData.Tenant));

        var items = scenario.List.ItemsFor(target);

        Assert.Equal(new[] { earlier.Id, later.Id }, items.Select(item => item.Id).ToArray());
    }

    [Fact]
    public async Task OpenIfSingle_WhenOneAction_ShouldOpenIt()
    {
        var action = AiTestData.PendingAction(Guid.NewGuid());
        var scenario = _fixture.CreateList().WithPending(1, action);
        await scenario.ActAsync(list => list.LoadAsync(AiTestData.Tenant));

        scenario.Act(list => list.OpenIfSingle(list.Items));

        Assert.Equal(action.Id, scenario.List.OpenedActionId);
    }

    [Fact]
    public async Task OpenIfSingle_WhenSeveralActions_ShouldStayOnTheList()
    {
        var scenario = _fixture.CreateList().WithPending(2, AiTestData.PendingAction(Guid.NewGuid()), AiTestData.PendingAction(Guid.NewGuid()));
        await scenario.ActAsync(list => list.LoadAsync(AiTestData.Tenant));

        scenario.Act(list => list.OpenIfSingle(list.Items));

        Assert.Null(scenario.List.OpenedActionId);
    }

    [Fact]
    public async Task Back_WhenAnActionIsOpened_ShouldReturnToTheList()
    {
        var action = AiTestData.PendingAction(Guid.NewGuid());
        var scenario = _fixture.CreateList().WithPending(1, action);
        await scenario.ActAsync(list => list.LoadAsync(AiTestData.Tenant));
        scenario.Act(list => list.Open(action.Id));

        scenario.Act(list => list.Back());

        Assert.Null(scenario.List.OpenedActionId);
    }
}
