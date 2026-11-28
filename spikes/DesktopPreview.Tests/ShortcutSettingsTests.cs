using Avalonia.Input;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class ShortcutSettingsTests
{
    [Theory]
    [InlineData( "Toggle" )]
    [InlineData( "Hold" )]
    [InlineData( "Stroke" )]
    [InlineData( "Passthrough" )]
    public void GetAndWithKeepIndependentBindings( string name )
    {
        var action = Enum.Parse<PreviewShortcutAction>( name );
        var gesture = new PreviewShortcut( Key.J, KeyModifiers.Control );
        var changed = PreviewSettings.Default.With( action, gesture );
        Assert.Equal( gesture, changed.Get( action ) );
        foreach ( var other in Enum.GetValues<PreviewShortcutAction>( ) )
        {
            if ( other != action )
            {
                Assert.Equal( PreviewSettings.Default.Get( other ), changed.Get( other ) );
            }
        }
    }

    [Fact]
    public void InvalidActionAndClearingToggleStillThrowArgumentOutOfRange( )
    {
        const PreviewShortcutAction invalid = ( PreviewShortcutAction ) int.MaxValue;
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => PreviewSettings.Default.Get( invalid ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => PreviewSettings.Default.With( invalid, null ) );
        Assert.Throws<ArgumentOutOfRangeException>( ( ) => PreviewSettings.Default.With( PreviewShortcutAction.Toggle, null ) );
    }
}
