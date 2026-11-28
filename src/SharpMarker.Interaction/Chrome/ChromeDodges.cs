using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Chrome;

/// <summary>
/// Floating chrome that slides aside from a contact under way: the toolbar, the status line, the zoom pill, the input HUD, the tour card,
/// the shortcut tip and a notice's toast. It says where it rests, and is told where it is drawn and hit from there: the router hands it input
/// where it rests, and its display nodes are drawn shifted, so it is hit where it shows.
/// </summary>
internal interface IDodging : ISurface
{
    /// <summary>Where the chrome rests now, or none while it shows nothing.</summary>
    Rect2? Resting { get; }

    /// <summary>The current drawn obstacles the surface must not slide over.</summary>
    IReadOnlyList<Rect2> Avoid => [];

    /// <summary>The chrome is now drawn and hit <paramref name="shift"/> from where it rests.</summary>
    void Dodged( Vector2 shift );
}

/// <summary>
/// The dodges of the chrome on the stack, one for each surface by its identity, kept by the runtime and moved after every input, tick,
/// command, reload and resize and as each frame is built, so that within a frame the chrome is drawn where it is hit. A surface gets a dodge
/// once a contact is under way; while none is and every dodge rests, an update costs one check. Chrome being pressed stays where it shows. A
/// surface that leaves the stack loses its dodge and rests, so chrome shown later starts where it rests.
/// </summary>
internal sealed class ChromeDodges( InteractionClock clock, ToolbarSurface toolbar )
{
    private readonly Dictionary<IDodging, ChromeDodge> _dodges = new( ReferenceEqualityComparer.Instance );

    private bool _settled = true;

    /// <summary>
    /// Moves each dodging surface's dodge for the contact, or its absence, and tells the surface where it is drawn now; the surface
    /// <paramref name="pressed"/> names, which a press holds, stays where it shows. With <paramref name="reduced"/> motion they jump instead of sliding.
    /// </summary>
    internal void Update( SurfaceStack surfaces, Size2 output, DodgeContact? contact, SurfaceId? pressed, bool enabled, bool reduced, long now, bool tick )
    {
        if ( contact is null && _settled )
        {
            return;
        }

        var settled = true;
        var items = surfaces.Items;

        // The toolbar moves first; the badge depends on all other floating chrome, so it moves in the second pass.
        for ( var pass = 0; pass < 2; pass++ )
        {
            for ( var index = -1; index < items.Count; index++ )
            {
                if ( index < 0 && !surfaces.Contains( toolbar.Id ) || index >= 0 && ReferenceEquals( items[index], toolbar ) )
                {
                    continue;
                }

                if ( (index < 0 ? toolbar : items[index]) is not IDodging dodging ||
                     (dodging is BoardBadgeSurface) != (pass == 1) ||
                     Dodge( dodging, contact is not null && enabled ) is not { } dodge )
                {
                    continue;
                }

                var resting = dodging.Resting ?? default;
                dodge.Avoid = resting.IsEmpty ? [] : dodging.Avoid;
                dodge.Reduced = reduced;
                if ( enabled && dodging.Id == pressed )
                {
                    dodge.Hold( );
                }
                else if ( tick )
                {
                    dodge.Tick( now, resting, output, contact, enabled );
                }
                else
                {
                    dodge.Update( now, resting, output, contact, enabled );
                }

                dodging.Dodged( dodge.Offset );
                settled &= dodge.Resting;
            }
        }

        _settled = settled;
    }

    /// <summary>A surface left the stack: it rests, and loses its dodge, so the same or another surface shown later starts where it rests.</summary>
    internal void Forget( ISurface surface )
    {
        if ( surface is IDodging dodging )
        {
            dodging.Dodged( default );
            _dodges.Remove( dodging );
        }
    }

    /// <summary>Puts every piece of chrome home at once, as when the overlay hides.</summary>
    internal void Rest( SurfaceStack surfaces )
    {
        foreach ( var dodge in _dodges.Values )
        {
            dodge.Rest( );
        }

        foreach ( var surface in surfaces.Items )
        {
            (surface as IDodging)?.Dodged( default );
        }

        _settled = true;
    }

    /// <summary>The surface's dodge, made for it once a contact is under way; none before.</summary>
    private ChromeDodge? Dodge( IDodging surface, bool create )
    {
        if ( _dodges.TryGetValue( surface, out var dodge ) || !create )
        {
            return dodge;
        }

        dodge = new( clock );
        _dodges.Add( surface, dodge );

        return dodge;
    }

    /// <summary>The earliest frame or return any dodge waits for.</summary>
    internal long? NextDeadline
    {
        get
        {
            long? next = null;
            foreach ( var dodge in _dodges.Values )
            {
                if ( dodge.NextDeadline is { } due && (next is null || due < next) )
                {
                    next = due;
                }
            }

            return next;
        }
    }
}
