using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Commands;

internal sealed partial class ToolbarCommands
{
    private Outcome? ReplayMenuAction( string command )
    {
        if ( Chosen<ReplayScope>( command, ChromeMenuNames.ReplayChooseScope ) is { } scope )
        {
            return _owner.Playback.ChooseReplayScope( scope );
        }

        if ( Chosen<ReplayRange>( command, ChromeMenuNames.ReplayChooseRange ) is { } range )
        {
            return _owner.Playback.ChooseReplayRange( range );
        }

        if ( Chosen<ReplayFormat>( command, ChromeMenuNames.ReplayChooseFormat ) is { } format )
        {
            return _owner.Playback.ChooseReplayFormat( format );
        }

        if ( Chosen<ReplaySpeed>( command, ChromeMenuNames.ReplayChooseSpeed ) is { } speed )
        {
            return _owner.Playback.ChooseReplaySpeed( speed );
        }

        return ReplayOptionAction( command );
    }

    /// <summary>The options under the bar's More, which are settings: they apply at once and are kept in the configuration.</summary>
    private Outcome? ReplayOptionAction( string command )
    {
        var drawing = State.Config.Drawing;
        if ( command == ChromeMenuNames.ReplayToggleAnimate )
        {
            return _owner.Playback.ChangeReplayOptions( drawing with { ReplayAnimateStrokes = !drawing.ReplayAnimateStrokes } );
        }

        if ( Chosen<ReplayPacing>( command, ChromeMenuNames.ReplayChoosePacing ) is { } pacing )
        {
            return _owner.Playback.ChangeReplayOptions( drawing with { ReplayPacing = pacing } );
        }

        if ( Chosen<ReplayPageTransition>( command, ChromeMenuNames.ReplayChooseTransition ) is { } transition )
        {
            return _owner.Playback.ChangeReplayOptions( drawing with { ReplayPageTransition = transition } );
        }

        if ( Chosen<ReplaySize>( command, ChromeMenuNames.ReplayChooseSize ) is { } size )
        {
            return _owner.Playback.ChangeReplayOptions( drawing with { ReplaySize = size } );
        }

        if ( Chosen<ReplayLivePage>( command, ChromeMenuNames.ReplayChooseLivePage ) is { } page )
        {
            return _owner.Playback.ChangeReplayOptions( drawing with { ReplayLivePage = page } );
        }

        if ( Seconds( command, ChromeMenuNames.ReplayChooseHoldFirst ) is { } first )
        {
            return _owner.Playback.ChangeReplayOptions( drawing with { ReplayHoldFirstSeconds = first } );
        }

        if ( Seconds( command, ChromeMenuNames.ReplayChooseHoldLast ) is { } last )
        {
            return _owner.Playback.ChangeReplayOptions( drawing with { ReplayHoldLastSeconds = last } );
        }

        return null;
    }

    private static T? Chosen<T>( string command, string prefix ) where T : struct, Enum
    {
        if ( command.StartsWith( prefix, StringComparison.Ordinal ) && Enum.TryParse<T>( command[prefix.Length..], out var value ) )
        {
            return value;
        }

        return null;
    }

    private static int? Seconds( string command, string prefix )
    {
        if ( command.StartsWith( prefix, StringComparison.Ordinal ) &&
             int.TryParse( command.AsSpan( prefix.Length ), CultureInfo.InvariantCulture, out var value ) )
        {
            return value;
        }

        return null;
    }
}
