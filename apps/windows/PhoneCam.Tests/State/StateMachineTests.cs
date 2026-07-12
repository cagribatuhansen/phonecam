using PhoneCam.Core.State;
using Xunit;

namespace PhoneCam.Tests.State;

public class StateMachineTests
{
    [Fact]
    public void HappyPath_ReachesStreaming()
    {
        var m = new ConnectionStateMachine();
        Assert.True(m.TryTransition(ConnectionState.Discovering));
        Assert.True(m.TryTransition(ConnectionState.Pairing));
        Assert.True(m.TryTransition(ConnectionState.Paired));
        Assert.True(m.TryTransition(ConnectionState.Connecting));
        Assert.True(m.TryTransition(ConnectionState.Negotiating));
        Assert.True(m.TryTransition(ConnectionState.Streaming));
        Assert.Equal(ConnectionState.Streaming, m.Current);
    }

    [Fact]
    public void InvalidTransition_IsRejected()
    {
        var m = new ConnectionStateMachine();
        Assert.False(m.TryTransition(ConnectionState.Streaming)); // Idle -> Streaming not allowed
        Assert.Equal(ConnectionState.Idle, m.Current);
    }

    [Fact]
    public void SelfTransition_IsIdempotentAndRaisesNoEvent()
    {
        var m = new ConnectionStateMachine();
        int events = 0;
        m.Transitioned += (_, _) => events++;
        Assert.True(m.TryTransition(ConnectionState.Idle));
        Assert.Equal(0, events);
    }

    [Fact]
    public void Transition_RaisesEventWithReason()
    {
        var m = new ConnectionStateMachine();
        StateTransition? seen = null;
        m.Transitioned += (_, t) => seen = t;
        m.TryTransition(ConnectionState.Discovering, "user tapped scan");
        Assert.Equal(ConnectionState.Idle, seen!.From);
        Assert.Equal(ConnectionState.Discovering, seen.To);
        Assert.Equal("user tapped scan", seen.Reason);
    }

    [Fact]
    public void Streaming_CanEnterReconnecting_AndRecover()
    {
        var m = new ConnectionStateMachine();
        m.Reset(ConnectionState.Streaming);
        Assert.True(m.TryTransition(ConnectionState.Reconnecting));
        Assert.True(m.TryTransition(ConnectionState.Streaming));
    }
}
