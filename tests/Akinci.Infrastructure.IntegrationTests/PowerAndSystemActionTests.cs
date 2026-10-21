using Akinci.Application.Ports;
using Akinci.Domain.Enums;
using Akinci.Infrastructure.Power;
using Akinci.Infrastructure.SystemActions;
using Xunit;

namespace Akinci.Infrastructure.IntegrationTests;

public class PowerAndSystemActionTests
{
    [Fact]
    public void PowerManagementService_PreventAndAllowSleep_TogglesStateSafely()
    {
        var powerService = new WindowsPowerManagementService();

        Assert.False(powerService.IsSleepPrevented);

        powerService.PreventSleep();
        Assert.True(powerService.IsSleepPrevented);

        powerService.AllowSleep();
        Assert.False(powerService.IsSleepPrevented);
    }

    [Fact]
    public async Task SystemActionService_ExecuteAction_HandlesNoneAndExitSafely()
    {
        bool exitCalled = false;
        var systemAction = new SystemActionService(() => exitCalled = true);

        // None should do nothing
        await systemAction.ExecuteActionAsync(PostDownloadAction.None);
        Assert.False(systemAction.HasPendingShutdown);
        Assert.False(exitCalled);

        // ExitApplication should invoke callback
        await systemAction.ExecuteActionAsync(PostDownloadAction.ExitApplication);
        Assert.True(exitCalled);
    }

    [Fact]
    public async Task SystemActionService_ShutdownAndCancel_TracksStateAndFiresEvents()
    {
        var executedCommands = new List<(string file, string args)>();
        var systemAction = new SystemActionService(
            exitAppCallback: null,
            processRunner: (file, args) =>
            {
                executedCommands.Add((file, args));
                return true;
            });

        var states = new List<bool>();
        systemAction.ShutdownStateChanged += state => states.Add(state);

        await systemAction.ExecuteActionAsync(PostDownloadAction.Shutdown, countdownSeconds: 60);

        Assert.True(systemAction.HasPendingShutdown);
        Assert.Single(executedCommands);
        Assert.Contains("shutdown", executedCommands[0].file);
        Assert.Equal(new[] { true }, states);

        systemAction.CancelPendingShutdown();

        Assert.False(systemAction.HasPendingShutdown);
        Assert.Equal(2, executedCommands.Count);
        Assert.Equal(new[] { true, false }, states);
    }
}
