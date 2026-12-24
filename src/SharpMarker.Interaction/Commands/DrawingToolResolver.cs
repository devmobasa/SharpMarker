using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Commands;

/// <summary>
/// The tool passthrough draws with. Entering passthrough draws with <c>passthrough.drawTool</c> (the Pen by default), unless the Laser is
/// on, which stays the Laser. A tool chosen in
/// passthrough sets the tool and the presentation pair together, so the Pen chosen while the Laser is on draws ink. Leaving restores the
/// pair from before, unless the user chose a tool, the Laser or the Spotlight meanwhile, even the same one; passthrough's own changes never
/// count as a choice.
/// </summary>
internal sealed class DrawingToolResolver( InteractionRuntime owner )
{
    private (Tool Tool, PresentationMode Mode)? _before;

    private bool _chosen;

    private PresentationState Presentation => owner.Canvas.Presentation;

    internal Action SaveForQuestion( )
    {
        var before = _before;
        var chosen = _chosen;

        return ( ) =>
        {
            _before = before;
            _chosen = chosen;
        };
    }

    internal void Enter( )
    {
        _before = (owner.State.Session.Tools.CurrentTool, Presentation.Mode);
        _chosen = false;
        if ( Presentation.Mode == PresentationMode.Laser )
        {
            return;
        }

        Presentation.ClearMode( );
        switch ( owner.State.Config.Passthrough.DrawTool )
        {
            case PassthroughDrawTool.Laser:
                Presentation.Toggle( PresentationMode.Laser );

                break;
            case PassthroughDrawTool.Highlighter:
                SetTool( Tool.Highlighter );

                break;
            default:
                SetTool( Tool.Pen );

                break;
        }
    }

    /// <summary>A tool chosen in passthrough clears Laser or Highlight as an explicit pointer choice. Leaving keeps that choice.</summary>
    internal void Chose( bool tool )
    {
        _chosen = true;
        if ( tool && Presentation.Mode is PresentationMode.Laser or PresentationMode.Highlight )
        {
            Presentation.ClearMode( );
            owner.Presenter.NotePointerChoice( );
        }
    }

    internal void Leave( )
    {
        if ( _before is { } before && !_chosen )
        {
            SetTool( before.Tool );
            if ( Presentation.Mode != before.Mode )
            {
                Presentation.ClearMode( );
                if ( before.Mode != PresentationMode.None )
                {
                    Presentation.Toggle( before.Mode );
                }
            }
        }

        _before = null;
    }

    private void SetTool( Tool tool )
    {
        if ( owner.State.Session.Tools.CurrentTool != tool )
        {
            owner.Publisher.Publish( owner.State.Session with { Tools = owner.State.Session.Tools with { CurrentTool = tool } } );
        }
    }
}
