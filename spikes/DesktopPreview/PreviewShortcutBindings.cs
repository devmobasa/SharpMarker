namespace SharpMarker.DesktopPreview;

internal enum PreviewShortcutAction
{
    Toggle,
    Hold,
    Stroke,
    Passthrough
}

internal interface IPreviewShortcutRegistration : IDisposable
{
    void ResetHeld( );

    void ResetForLifecycle( );
}

internal delegate IPreviewShortcutRegistration? PreviewShortcutRegister( PreviewShortcut gesture, Action pressed, out int status, Action? released );

internal delegate IPreviewShortcutRegistration? PreviewTemporaryShortcutRegister( Action pressed, out int status );

internal sealed record PreviewSettings( int Version, PreviewShortcut Shortcut, PreviewShortcut? HoldShortcut = null,
    PreviewShortcut? StrokeShortcut = null, PreviewShortcut? PassthroughShortcut = null )
{
    internal const int CurrentVersion = 2;

    internal static PreviewSettings Default => new( CurrentVersion, PreviewShortcut.Default );

    internal PreviewShortcut? Get( PreviewShortcutAction action )
    {
        switch ( action )
        {
            case PreviewShortcutAction.Toggle:
                return Shortcut;
            case PreviewShortcutAction.Hold:
                return HoldShortcut;
            case PreviewShortcutAction.Stroke:
                return StrokeShortcut;
            case PreviewShortcutAction.Passthrough:
                return PassthroughShortcut;
            default:
                throw new ArgumentOutOfRangeException( nameof( action ) );
        }
    }

    internal PreviewSettings With( PreviewShortcutAction action, PreviewShortcut? gesture )
    {
        switch ( action )
        {
            case PreviewShortcutAction.Toggle when gesture is { } toggle:
                return this with { Shortcut = toggle };
            case PreviewShortcutAction.Hold:
                return this with { HoldShortcut = gesture };
            case PreviewShortcutAction.Stroke:
                return this with { StrokeShortcut = gesture };
            case PreviewShortcutAction.Passthrough:
                return this with { PassthroughShortcut = gesture };
            default:
                throw new ArgumentOutOfRangeException( nameof( action ) );
        }
    }

    internal bool IsValid( )
    {
        var distinct = new HashSet<PreviewShortcut>( );
        foreach ( var action in Enum.GetValues<PreviewShortcutAction>( ) )
        {
            if ( Get( action ) is { } gesture && (!gesture.IsValid || !distinct.Add( gesture )) )
            {
                return false;
            }
        }

        return Shortcut.IsValid;
    }
}
