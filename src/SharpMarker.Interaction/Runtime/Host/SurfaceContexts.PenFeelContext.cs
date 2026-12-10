using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Pickers;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class PenFeelContext
{
    internal UiText UiText => _owner.UiText;

    private readonly InteractionRuntime _owner;

    internal PenFeelContext( InteractionRuntime owner ) => _owner = owner;

    internal Outcome? HandleForwardedShortcut( KeyEvent key ) => _owner.HandleForwardedShortcut( key );

    internal Size2 Size => _owner.State.Viewport.Size;

    internal float ToolbarScale => _owner.State.Toolbar.Scale;

    internal int Smoothing => _owner.State.Session.Tools.SmoothingPasses;

    internal int Detection => _owner.State.Config.Drawing.RecognitionSensitivity;

    /// <summary>Shape detection shows only for the Shape Pen, the one tool it changes.</summary>
    internal bool ShapePen => _owner.State.Session.Tools.CurrentTool == Tool.ShapePen;

    internal Outcome SetSmoothing( int level ) => ScreenQuestion.RefuseCommand( _owner ) ?? _owner.SetPenSmoothing( level );

    internal Outcome SetDetection( int level ) => ScreenQuestion.RefuseCommand( _owner ) ?? _owner.SetShapeDetection( level );

    internal void Close( ) => _owner.State.Surfaces.Remove( PenFeelSurface.SurfaceId );
}
