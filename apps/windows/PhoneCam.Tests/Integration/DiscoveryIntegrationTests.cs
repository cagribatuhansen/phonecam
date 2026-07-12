using PhoneCam.Discovery;
using Xunit;

namespace PhoneCam.Tests.Integration;

public class DiscoveryIntegrationTests
{
    [Fact]
    public async Task Client_DiscoversResponderOnLoopbackBroadcast()
    {
        // Use an ephemeral-ish port to avoid clashing with a running host instance.
        int port = 45231;
        await using var responder = new UdpDiscoveryResponder(() => new DiscoveryBeacon
        {
            DeviceName = "TEST-PC",
            SignalingPort = 43100,
            HostId = "host-abc",
            AppVersion = "1.0.0-test",
        }, port);
        responder.Start();

        var client = new UdpDiscoveryClient(port);
        var found = await client.DiscoverAsync(TimeSpan.FromSeconds(2));

        Assert.Contains(found, b => b.DeviceName == "TEST-PC" && b.HostId == "host-abc");
    }

    [Fact]
    public void NetworkInterfaces_ReturnsCandidatesWithoutThrowing()
    {
        var candidates = NetworkInterfaces.GetCandidates();
        // Real adapters sort before virtual ones.
        Assert.All(candidates, c => Assert.False(string.IsNullOrWhiteSpace(c.Ip)));
    }
}
