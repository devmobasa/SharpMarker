using SharpMarker.Platform.Wayland;

namespace SharpMarker.Platform.Tests;

public sealed class XdgFocusGateTests
{
    [Fact]
    public void GnomeGate_RejectsInputUntilKeyboardFocusAndOutputArrive( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        var focus = gate.OnKeyboardEnter( );
        var output = gate.OnOutputEnter( );
        Assert.Equal( XdgFocusTransition.None, focus );
        Assert.Equal( XdgFocusTransition.Activate, output );
        Assert.True( gate.AcceptsInput );
        Assert.False( gate.IsAwaitingActivation );
    }

    [Fact]
    public void GnomeGate_ActivatesWhenFocusArrivesAfterOutput( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        var output = gate.OnOutputEnter( );
        var focus = gate.OnKeyboardEnter( );
        Assert.Equal( XdgFocusTransition.None, output );
        Assert.Equal( XdgFocusTransition.Activate, focus );
        Assert.True( gate.AcceptsInput );
    }

    [Fact]
    public void GnomeGate_DeadlineSuppressesAndCannotBeReactivated( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        var deadline = gate.OnDeadline( );
        var lateFocus = gate.OnKeyboardEnter( );
        Assert.Equal( XdgFocusTransition.SuppressAndUnmap, deadline );
        Assert.Equal( XdgFocusTransition.None, lateFocus );
        Assert.False( gate.AcceptsInput );
    }

    [Fact]
    public void ObservedKeyboardFocus_SurvivesDeadlineWhileAwaitingOutput( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        _ = gate.OnKeyboardEnter( );
        var deadline = gate.OnDeadline( );
        var output = gate.OnOutputEnter( );
        Assert.Equal( XdgFocusTransition.None, deadline );
        Assert.Equal( XdgFocusTransition.Activate, output );
        Assert.True( gate.AcceptsInput );
    }

    [Fact]
    public void ObservedKeyboardFocusLoss_IsTerminalWhileAwaitingOutput( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        _ = gate.OnKeyboardEnter( );
        var focusLoss = gate.OnKeyboardLeave( );
        var output = gate.OnOutputEnter( );
        Assert.Equal( XdgFocusTransition.SuppressAndUnmap, focusLoss );
        Assert.Equal( XdgFocusTransition.None, output );
        Assert.False( gate.AcceptsInput );
    }

    [Fact]
    public void GnomeGate_FocusLossSuppressesAndUnmaps( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        _ = gate.OnOutputEnter( );
        _ = gate.OnKeyboardEnter( );
        var transition = gate.OnKeyboardLeave( );
        Assert.Equal( XdgFocusTransition.SuppressAndUnmap, transition );
        Assert.False( gate.AcceptsInput );
    }

    [Fact]
    public void NonGnomeGate_RemainsActiveAcrossKeyboardLeave( )
    {
        var gate = new XdgFocusGate( confirmationRequired: false );
        var transition = gate.OnKeyboardLeave( );
        Assert.Equal( XdgFocusTransition.None, transition );
        Assert.True( gate.AcceptsInput );
    }

    [Fact]
    public void FocusLostBeforeOutput_DoesNotActivateOnLateOutput( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        _ = gate.OnKeyboardEnter( );
        _ = gate.OnKeyboardLeave( );
        var transition = gate.OnOutputEnter( );
        Assert.Equal( XdgFocusTransition.None, transition );
        Assert.False( gate.AcceptsInput );
    }

    [Fact]
    public void OutputLostBeforeFocus_DoesNotActivateOnLateFocus( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        _ = gate.OnOutputEnter( );
        _ = gate.OnOutputReassignmentStarted( );
        var transition = gate.OnKeyboardEnter( );
        Assert.Equal( XdgFocusTransition.None, transition );
        Assert.False( gate.AcceptsInput );
    }

    [Fact]
    public void ActiveGate_SuspendsOnLastOutputLeaveAndResumesOnEnter( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        _ = gate.OnKeyboardEnter( );
        _ = gate.OnOutputEnter( );
        var suspended = gate.OnOutputReassignmentStarted( );
        var resumed = gate.OnOutputEnter( );
        Assert.Equal( XdgFocusTransition.Suspend, suspended );
        Assert.Equal( XdgFocusTransition.Activate, resumed );
        Assert.True( gate.AcceptsInput );
    }

    [Fact]
    public void ActiveGate_SuspendsWhenOverlappingOutputReassignmentStarts( )
    {
        var gate = new XdgFocusGate( confirmationRequired: true );
        _ = gate.OnKeyboardEnter( );
        _ = gate.OnOutputEnter( );
        var suspended = gate.OnOutputReassignmentStarted( );
        Assert.Equal( XdgFocusTransition.Suspend, suspended );
        Assert.False( gate.AcceptsInput );
        var resumed = gate.OnOutputEnter( );
        Assert.Equal( XdgFocusTransition.Activate, resumed );
        Assert.True( gate.AcceptsInput );
    }

    [Fact]
    public void NonGnomeGate_DoesNotSuspendForOutputReassignment( )
    {
        var gate = new XdgFocusGate( confirmationRequired: false );
        var transition = gate.OnOutputReassignmentStarted( );
        Assert.Equal( XdgFocusTransition.None, transition );
        Assert.True( gate.AcceptsInput );
    }
}
