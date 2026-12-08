using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class OperationContext
{
    internal UiText UiText => _owner.UiText;

    internal PresentationConfig MessageOptions => _owner.State.Config.Overlay;

    internal bool UnderPointer( SurfaceId id ) => !_owner.Held.PointerAway && _owner.Router.SurfaceAt( _owner.Held.Pointer ) == id;

    private readonly InteractionRuntime _owner;

    internal OperationContext( InteractionRuntime owner ) => _owner = owner;

    internal Size2 Size => _owner.State.Viewport.Size;

    internal ITextLayoutEngine TextLayout => _owner.State.ShapeContext.TextLayout;

    /// <summary>Fills <paramref name="obstacles"/> with what <paramref name="toast"/> must not slide onto while it dodges a stroke.</summary>
    internal void FillToastObstacles( ISurface toast, List<Rect2> obstacles ) => _owner.ChromeLayout.FillToastObstacles( toast, obstacles );

    /// <summary>Fills <paramref name="obstacles"/> with what a notice's toast must not rest on.</summary>
    internal void FillToastRestingObstacles( List<Rect2> obstacles ) => _owner.ChromeLayout.FillToastRestingObstacles( obstacles );

    internal void Close( SurfaceId id ) => _owner.State.Surfaces.Remove( id );

    internal void RememberNotice( ClosedNotice.Result result ) => _owner.State.Notices.Remember( result );

    internal Outcome Cancel( OperationSlot slot ) => _owner.CancelSlot( slot );

    /// <summary>Whether <paramref name="key"/> is one of <paramref name="command"/>'s bindings, so the key that started a mode can end it.</summary>
    internal bool Bound( KeyEvent key, string command ) => _owner
        .Commands.Matches( key )
        .Any( match => match.Name == command );

    internal InteractionClock Clock => _owner.State.Clock;

    /// <summary>Where the pointer is now, so a surface opened by a key starts where the pointer already is.</summary>
    internal Point2 Pointer => _owner.Held.Pointer;

    internal Outcome CopyPath( string path ) => _owner.WriteColorClipboard( path, static text => text.Feedback.PathCopied, UiText.Feedback.CopyPath );

    internal Outcome OpenFolder( string path ) => Outcome.With( new OpenFolder( path ), new Exit( "Open folder" ) );
}
