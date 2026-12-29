using Akinci.Infrastructure.Adapters;
using Xunit;

namespace Akinci.Infrastructure.IntegrationTests;

public class NetworkConnectivityTests
{
    [Fact]
    public void NetworkConnectivityService_InitialState_MatchesChecker()
    {
        bool isOnline = true;
        using var service = new NetworkConnectivityService(
            availabilityChecker: () => isOnline,
            debounceDelay: TimeSpan.FromMilliseconds(50));

        Assert.True(service.IsNetworkAvailable);

        isOnline = false;
        Assert.False(service.IsNetworkAvailable);
    }

    [Fact]
    public async Task NetworkConnectivityService_StateChange_DebouncesAndFiresEvent()
    {
        bool isOnline = true;
        var transitions = new List<bool>();

        using var service = new NetworkConnectivityService(
            availabilityChecker: () => isOnline,
            debounceDelay: TimeSpan.FromMilliseconds(50));

        service.ConnectivityChanged += state => transitions.Add(state);

        // Simulate network disconnect
        isOnline = false;
        service.ScheduleStateEvaluation();

        // Wait for debounce to fire
        await Task.Delay(150);

        Assert.Single(transitions);
        Assert.False(transitions[0]);

        // Simulate network reconnect
        isOnline = true;
        service.ScheduleStateEvaluation();

        await Task.Delay(150);

        Assert.Equal(2, transitions.Count);
        Assert.True(transitions[1]);
    }
}
