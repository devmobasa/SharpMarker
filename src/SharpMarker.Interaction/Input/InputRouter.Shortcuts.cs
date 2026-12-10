using SharpMarker.Config;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Input;

/// <summary>The router's last rows: the shortcuts a key falls through to, the limits surfaces put on them, and a command run by name.</summary>
public sealed partial class InputRouter
{
    public Func<KeyEvent, Outcome>? Shortcuts { get; set; }

    /// <summary>A surface on the stack limits the shortcuts, as Help and the text being typed do, so a key they refuse is taken there.</summary>
    public bool LimitsShortcuts
    {
        get
        {
            var surfaces = _stack.Items;
            for ( var index = 0; index < surfaces.Count; index++ )
            {
                if ( surfaces[index].LimitsShortcuts )
                {
                    return true;
                }
            }

            return false;
        }
    }

    /// <summary>Whether a shortcut may run this command: no surface on the stack that limits the shortcuts refuses it.</summary>
    public bool AllowsShortcut( CommandSpecification command )
    {
        var surfaces = _stack.Items;
        for ( var index = 0; index < surfaces.Count; index++ )
        {
            if ( surfaces[index].LimitsShortcuts && !surfaces[index].AllowsShortcut( command ) )
            {
                return false;
            }
        }

        return true;
    }

    /// <summary>Modal surfaces handle their own commands or refuse them before the catalogue's shortcut rules apply.</summary>
    public Outcome RouteCommand( string name, Func<string, Outcome> shortcut, Action<string> refuse, Func<ISurface, string> describeRefusal )
    {
        var combined = Outcome.Ignored;
        foreach ( var surface in _stack.Items
                     .Reverse( )
                     .ToArray( ) )
        {
            if ( !surface.Traits.HasFlag( SurfaceTraits.Modal ) )
            {
                continue;
            }

            var result = surface.HandleCommand( name );
            if ( result is null )
            {
                refuse( describeRefusal( surface ) );

                return combined.Combine( Outcome.Consumed );
            }

            combined = combined.Combine( result );
            if ( result.Handled )
            {
                return combined;
            }
        }

        return combined.Combine( shortcut( name ) );
    }
}
