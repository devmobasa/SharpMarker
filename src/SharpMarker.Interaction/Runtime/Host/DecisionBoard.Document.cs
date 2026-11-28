using System.Collections.Immutable;
using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class DecisionBoard
{
    private MissingImages? _missingImages;

    private RestoredDrawings? _restoredDrawings;

    private ShapeObservation? _shapeObservation;

    internal void MissingImagesFound( ImmutableArray<AssetId> assets )
    {
        if ( assets.IsEmpty )
        {
            Remove( DecisionKind.MissingImages );

            return;
        }

        var session = owner.State.Session.Info.Id;
        var next = _missingImages is { } previous && previous.Session == session ? previous.Next % assets.Length : 0;
        _missingImages = new( session, assets, next );
        Offer( MissingImagesDecision( ) );
    }

    internal ImmutableArray<AssetId> MissingAssets => _missingImages?.Assets ?? [];

    internal void RemoveMissingImages( ImmutableArray<AssetId> removed )
    {
        if ( _missingImages is not { } missing || removed.IsEmpty )
        {
            return;
        }

        var retained = RemainingMissingImages( missing.Assets, removed );
        if ( retained.Length != missing.Assets.Length )
        {
            MissingImagesFound( retained );
        }
    }

    private static ImmutableArray<AssetId> RemainingMissingImages( ImmutableArray<AssetId> missing, ImmutableArray<AssetId> removed ) => missing
        .Where( asset => !removed.Contains( asset ) )
        .ToImmutableArray( );

    internal void ImageRestored( AssetId asset )
    {
        if ( _missingImages is { } missing )
        {
            MissingImagesFound( missing.Assets.Remove( asset ) );
        }
    }

    private Decision MissingImagesDecision( )
    {
        var missing = _missingImages!;
        var identity = missing.Session.ToString( );
        DecisionAction retry = new( nameof( RetryMissingImage ), owner.UiText.Decisions.Retry, DecisionRole.Primary,
            RetryMissingImage, Answers: false );

        return new( DecisionKind.MissingImages, identity, owner.UiText.Decisions.MissingImages( missing.Assets.Length ), [retry] );
    }

    private Outcome RetryMissingImage( )
    {
        if ( _missingImages is not { Assets.IsEmpty: false } missing )
        {
            return Outcome.Consumed;
        }

        var asset = missing.Assets[missing.Next];
        _missingImages = missing with { Next = (missing.Next + 1) % missing.Assets.Length };
        foreach ( var scene in owner.State.Session.Document.Scenes )
        {
            if ( scene.Background is ImageBackground background && background.Asset == asset )
            {
                var switched = owner.Scenes.SwitchScene( scene.Id );

                return switched.Combine( owner.Execute( CommandNames.RetrySceneImage ) );
            }

            foreach ( var shape in scene.Shapes )
            {
                var assets = owner.State.Kinds
                    .For( shape )
                    .Inspect( shape, owner.State.Session.Document.Assets ).Assets;
                if ( assets.Contains( asset ) )
                {
                    var switched = owner.Scenes.SwitchScene( scene.Id );

                    return switched.Combine( owner.Publisher.RetryImageObject( shape.Id ) );
                }
            }
        }

        return owner.Chrome.StartOperation( OperationSlot.Import,
            operation => new LoadImage( operation, owner.State.Scene.Id, asset ) { AnySessionReference = true } );
    }

    internal void AnnounceDrawings( )
    {
        _restoredDrawings = new( owner.State.Session.Info.Id, owner.State.Scene.Id, owner.State.Scene.Shapes.Length );
        Offer( RestoredDrawingsDecision( ) );
    }

    private Decision RestoredDrawingsDecision( )
    {
        var facts = _restoredDrawings!;
        var text = owner.UiText.Decisions;
        DecisionAction keep = new( nameof( owner.UiText.Decisions.Keep ), text.Keep, DecisionRole.Primary, ( ) => Outcome.Consumed );
        DecisionAction clear = new( CommandNames.ClearCanvas, owner.UiText.Feedback.Clear, DecisionRole.Destructive,
            ( ) => owner.Execute( CommandNames.ClearCanvas ), Answers: false, Undoable: true );

        return new( DecisionKind.RestoredDrawings, facts.Scene.ToString( ), owner.UiText.AppNotices.RestoredAnnotations( facts.Count ), [keep, clear] );
    }

    private void RefreshDocumentConditions( )
    {
        var state = owner.State;
        if ( _missingImages is { } missing && missing.Session != state.Session.Info.Id )
        {
            Remove( DecisionKind.MissingImages );
        }

        if ( _restoredDrawings is { } drawings && !AreDrawingsCurrent( drawings ) )
        {
            Remove( DecisionKind.RestoredDrawings );
        }

        ObserveSessionLimits( );
    }

    private bool AreDrawingsCurrent( RestoredDrawings facts ) => owner.State.Session.Info.Id == facts.Session &&
        owner.State.Scene.Id == facts.Scene && owner.State.Scene.Shapes.Length > 0 && owner.State.Backdrop.IsLive;

    internal void ObserveSessionLimits( bool start = false )
    {
        var document = owner.State.Session.Document;
        var limit = owner.State.Config.Session.MaxShapesPerPage;
        if ( !start && _shapeObservation is null )
        {
            return;
        }

        if ( !start && _shapeObservation is { } observed )
        {
            if ( observed.Session != owner.State.Session.Info.Id )
            {
                _shapeObservation = null;
                Remove( DecisionKind.ShapesOverLimit );

                return;
            }

            if ( IsSameShapeObservation( observed, document, limit ) )
            {
                return;
            }
        }

        var page = ObservedShapePage( document, limit );
        _shapeObservation = new( owner.State.Session.Info.Id, new( document ), limit, page?.Id );
        if ( page is null )
        {
            Remove( DecisionKind.ShapesOverLimit );

            return;
        }

        var count = page.Shapes.Length;
        if ( count <= limit )
        {
            Remove( DecisionKind.ShapesOverLimit );

            return;
        }

        var identity = string.Create( CultureInfo.InvariantCulture, $"{owner.State.Session.Info.Id}:{page.Id}:{limit}" );
        ConditionFound( new( DecisionKind.ShapesOverLimit, identity, new PageShapeLimitNotice( page.Name, limit, count ),
            DecisionResolution.Settings, ConfiguratorFieldTarget.ShapeLimit ), null );
    }

    private static bool IsSameShapeObservation( ShapeObservation observed, Document document, int limit ) =>
        observed.Limit == limit && observed.Document.TryGetTarget( out var known ) && ReferenceEquals( known, document );

    private Scene? ObservedShapePage( Document document, int limit )
    {
        if ( _shapeObservation?.Page is { } observed )
        {
            foreach ( var page in document.Scenes )
            {
                if ( page.Id == observed && page.Shapes.Length > limit )
                {
                    return page;
                }
            }
        }

        return document.Scenes.MaxBy( scene => scene.Shapes.Length );
    }

    private sealed record MissingImages( Guid Session, ImmutableArray<AssetId> Assets, int Next );

    private sealed record ShapeObservation( Guid Session, WeakReference<Document> Document, int Limit, SceneId? Page );

    private sealed record RestoredDrawings( Guid Session, SceneId Scene, int Count );
}
