namespace SharpMarker.Platform.Wayland;

internal sealed class XdgFocusGate( bool confirmationRequired )
{
    private readonly bool _confirmationRequired = confirmationRequired;

    private bool _activationObserved;

    private bool _keyboardFocused;

    private bool _outputObserved;

    private XdgFocusState _state = confirmationRequired ? XdgFocusState.AwaitingActivation : XdgFocusState.Active;

    public bool AcceptsInput => _state == XdgFocusState.Active;

    public bool IsAwaitingActivation => _state == XdgFocusState.AwaitingActivation;

    public XdgFocusTransition OnKeyboardEnter( )
    {
        if ( _state != XdgFocusState.AwaitingActivation )
        {
            return XdgFocusTransition.None;
        }

        _activationObserved = true;
        _keyboardFocused = true;

        return TryActivate( );
    }

    public XdgFocusTransition OnOutputEnter( )
    {
        if ( _state != XdgFocusState.AwaitingActivation )
        {
            return XdgFocusTransition.None;
        }

        _outputObserved = true;

        return TryActivate( );
    }

    public XdgFocusTransition OnOutputReassignmentStarted( ) => SuspendForOutputTransition( );

    private XdgFocusTransition SuspendForOutputTransition( )
    {
        if ( !_confirmationRequired )
        {
            return XdgFocusTransition.None;
        }

        _outputObserved = false;
        if ( _state != XdgFocusState.Active )
        {
            return XdgFocusTransition.None;
        }

        _state = XdgFocusState.AwaitingActivation;

        return XdgFocusTransition.Suspend;
    }

    public XdgFocusTransition OnKeyboardLeave( )
    {
        if ( !_confirmationRequired )
        {
            return XdgFocusTransition.None;
        }

        _keyboardFocused = false;
        if ( _state != XdgFocusState.Active && !_activationObserved )
        {
            return XdgFocusTransition.None;
        }

        _state = XdgFocusState.Terminal;

        return XdgFocusTransition.SuppressAndUnmap;
    }

    public XdgFocusTransition OnDeadline( )
    {
        if ( _state != XdgFocusState.AwaitingActivation )
        {
            return XdgFocusTransition.None;
        }

        // Keyboard enter is the activation-observation contract. Output enter
        // independently gates visibility and may legitimately arrive later.
        if ( _activationObserved )
        {
            return XdgFocusTransition.None;
        }

        _state = XdgFocusState.Terminal;

        return XdgFocusTransition.SuppressAndUnmap;
    }

    private XdgFocusTransition TryActivate( )
    {
        if ( !_keyboardFocused || !_outputObserved )
        {
            return XdgFocusTransition.None;
        }

        _state = XdgFocusState.Active;

        return XdgFocusTransition.Activate;
    }

    private enum XdgFocusState
    {
        AwaitingActivation,
        Active,
        Terminal,
    }
}

internal enum XdgFocusTransition
{
    None,
    Activate,
    Suspend,
    SuppressAndUnmap,
}
