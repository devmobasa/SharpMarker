using SharpMarker.Config;
using SharpMarker.Diagnostics;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Interaction.Widgets;
using SharpMarker.Services.Persistence;
using SkiaSharp;

namespace SharpMarker.App.Mac;

internal sealed partial class PreviewSmokeScenario
{
    private Task<MacSmokeEvent> DrawHistory( )
    {
        DrawAnnotations( );
        var original = Session.Controller.State.Scene.Shapes;
        Require( original.Length == AnnotationCount, "Pen, rectangle and text did not create three shapes." );
        Require( original.Any( shape => shape is StrokeShape ) && original.Any( shape => shape is RectangleShape ) &&
            original.Any( shape => shape is TextShape { Text: AnnotationText } ), "Drawing kinds or text differ." );
        for ( var index = 0; index < AnnotationCount; index++ )
        {
            Session.Execute( CommandNames.Undo );
        }

        Require( Session.Controller.State.Scene.Shapes.IsEmpty, "Undo left shapes behind." );
        for ( var index = 0; index < AnnotationCount; index++ )
        {
            Session.Execute( CommandNames.Redo );
        }

        Require( original.SequenceEqual( Session.Controller.State.Scene.Shapes ), "Redo did not restore exact shape identities/content." );

        return Task.FromResult( Success( MacSmokeProtocol.Draw, "Synthetic pen, rectangle and text; three Undo/Redo operations restored exact shapes." ) );
    }

    private void DrawAnnotations( )
    {
        Session.Execute( CommandNames.EnterPenMode );
        Drag( new( InkLeft, InkTop ), new( InkRight, InkBottom ) );
        Session.Execute( CommandNames.EnterRectangleMode );
        Drag( new( RectangleLeft, InkTop ), new( RectangleRight, InkBottom ) );
        Session.Execute( CommandNames.EnterTextMode );
        Click( new( InkLeft, TextTop ) );
        Session.Handle( new TextCommit( Session.Now, AnnotationText, 0, 0 ) );
        Session.Handle( new KeyEvent( Session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
    }

    private void Click( Point2 point )
    {
        Session.Handle( new PointerButton( Session.Now, point, MouseButton.Left, true, Modifiers.None ) );
        Session.Handle( new PointerButton( Session.Now, point, MouseButton.Left, false, Modifiers.None ) );
    }

    private void Drag( Point2 start, Point2 end )
    {
        Session.Handle( new PointerButton( Session.Now, start, MouseButton.Left, true, Modifiers.None ) );
        Session.Handle( new PointerMoved( Session.Now, end, PointerButtons.Left, Modifiers.None ) );
        Session.Handle( new PointerButton( Session.Now, end, MouseButton.Left, false, Modifiers.None ) );
    }

    private async Task<MacSmokeEvent> SaveToolbar( )
    {
        Session.Execute( CommandNames.ToolbarLayoutAdvanced );
        Session.Controller.Build( );
        Session.Controller.SettleVisualTransitions( );
        var toolbar = Session.Controller.State.Surfaces.Items
            .OfType<WidgetSurface>( )
            .Single( surface => surface.Id.Value == ToolbarId );
        var grip = toolbar.Layout.Find( GripId );
        Require( grip is not null, "Advanced toolbar has no grip." );
        var point = grip!.Bounds.Center + toolbar.Shift;
        var before = Session.Controller.State.Toolbar;
        Drag( point, point + new Vector2( ToolbarMoveX, ToolbarMoveY ) );
        var after = Session.Controller.State.Toolbar;
        Require( after.Layout == ToolbarLayout.Advanced && (after.PositionX != before.PositionX || after.PositionY != before.PositionY),
            "Toolbar layout or synthetic grip drag did not apply." );
        await _settings;
        var expected = MacSmokeProtocol.Encode( new( MacSmokeProtocol.ToolbarSave, MacSmokeProtocol.Pass,
            FormattableString.Invariant( $"{after.PositionX:R},{after.PositionY:R}" ) ) );
        await File.WriteAllTextAsync( Artifact( ToolbarExpected ), expected );

        return Success( MacSmokeProtocol.ToolbarSave, "Advanced layout and dragged position flushed through shared UI preferences." );
    }

    private Task<MacSmokeEvent> ReadToolbar( )
    {
        var expected = MacSmokeProtocol.Decode( File.ReadAllText( Artifact( ToolbarExpected ) ) );
        var toolbar = Session.Controller.State.Toolbar;
        var position = FormattableString.Invariant( $"{toolbar.PositionX:R},{toolbar.PositionY:R}" );
        Require( toolbar.Layout == ToolbarLayout.Advanced && position == expected.Reason, "Relaunched toolbar layout/position differ." );

        return Task.FromResult( Success( MacSmokeProtocol.ToolbarRead, "Relaunch restored Advanced and the exact saved position." ) );
    }

    private async Task<MacSmokeEvent> SaveSession( )
    {
        await Task.Run( ( ) => WriteImage( Artifact( MacSmokeProtocol.InputImage ) ) );
        Session.ImageFileRequested = _ => Task.FromResult<string?>( Artifact( MacSmokeProtocol.InputImage ) );
        Session.Execute( CommandNames.InsertImageObject );
        await Session.ImageWork;
        Require( Session.Controller.State.Scene.Shapes.Count( shape => shape is ImageShape ) == 1, "Image insertion failed." );
        using var snapshot = _files.Capture( Session.Snapshot );
        var work = _files.Prepare( snapshot, null, Artifact( MacSmokeProtocol.SessionFile ), null, SessionStorePolicy.Default, CancellationToken.None );
        using var delivery = await Task.Run( work );
        Require( delivery.Result.Success && delivery.Result.Active is not null, "Shared session save failed." );
        _files.Adopt( delivery );
        Session.ImagesPersisted( delivery.Result.Active!.Value );
        var stored = delivery.Result.Active.Value.Session;
        await File.WriteAllBytesAsync( Artifact( MacSmokeProtocol.Expected ), Canonical( stored ) );

        return Success( MacSmokeProtocol.SessionSave, "Generated PNG inserted by the engine and saved with retained assets.", MacSmokeProtocol.SessionFile );
    }

    private async Task<MacSmokeEvent> ReadSession( )
    {
        using var captured = _files.Capture( Session.Snapshot );
        var work = _files.Prepare( captured, SessionFileAction.Open, Artifact( MacSmokeProtocol.SessionFile ), null,
            SessionStorePolicy.Default, CancellationToken.None );
        using var delivery = await Task.Run( work );
        Require( delivery.Result.Success && delivery.Result.Active is not null, "Shared session reopen failed." );
        var stored = delivery.Result.Active!.Value;
        var expected = File.ReadAllBytes( Artifact( MacSmokeProtocol.Expected ) );
        Require( expected.SequenceEqual( Canonical( stored.Session ) ),
            "Relaunch changed session shapes, text, assets or history." );
        Require( stored.RetainedAssets.Count == 1, "Image asset is missing after relaunch." );
        _files.Adopt( delivery );
        Session.Restore( stored.Session );
        using var assets = Session.CaptureAssets( Session.Snapshot );
        foreach ( var id in stored.RetainedAssets.Keys )
        {
            var bytes = assets.Read( id, CancellationToken.None );
            Require( bytes is { Length: > 0 }, "Image asset bytes are missing." );
            using var decoded = SKBitmap.Decode( bytes!.Value.Span );
            Require( decoded is not null && decoded.Width == ImageSide, "Restored PNG asset does not decode." );
        }

        return Success( MacSmokeProtocol.SessionRead, "Exact session and history restored; retained image bytes decode after relaunch." );
    }

    private async Task<MacSmokeEvent> Checkpoint( )
    {
        DrawAnnotations( );
        var defaultPath = AppPaths.ForProfile( _options.Profile ).DefaultSession;
        using var store = new SessionStore( defaultPath );
        var saved = store.Save( Session.Snapshot, expectedRevision: 0 );
        using var stored = saved.Value;
        Require( saved.Success && stored is not null, "Session persistence checkpoint failed." );
        await File.WriteAllBytesAsync( Artifact( MacSmokeProtocol.RecoveryExpected ), Canonical( Session.Snapshot ) );

        return Success( MacSmokeProtocol.RecoveryReady, "Unsaved ink durably saved; waiting for tool-owned forced termination." );
    }

    private Task<MacSmokeEvent> Recover( )
    {
        var defaultPath = AppPaths.ForProfile( _options.Profile ).DefaultSession;
        using var store = new SessionStore( defaultPath );
        var loaded = store.Load( allowMissingImages: true );
        using var stored = loaded.Value;
        Require( loaded.Success && stored is not null, "Saved session was not found." );
        var expected = File.ReadAllBytes( Artifact( MacSmokeProtocol.RecoveryExpected ) );
        Require( expected.SequenceEqual( Canonical( stored!.Session ) ),
            "Recovery changed saved drawing/history." );
        Session.Restore( stored.Session );

        return Task.FromResult( Success( MacSmokeProtocol.RecoveryRead, "Relaunch restored the exact saved ink and history after forced termination." ) );
    }

    private static byte[] Canonical( Session snapshot ) => SessionCodec.Encode( snapshot, 0, CanonicalAssets, DateTimeOffset.UnixEpoch );

    private static void WriteImage( string path )
    {
        using var image = new SKBitmap( ImageSide, ImageSide );
        image.Erase( SKColors.Red );
        using var png = image.Encode( SKEncodedImageFormat.Png, PngQuality );
        File.WriteAllBytes( path, png.ToArray( ) );
    }

    private const int AnnotationCount = 3;

    private const string AnnotationText = "Smoke text · é";

    private const float InkLeft = 160;

    private const float InkRight = 300;

    private const float InkTop = 280;

    private const float InkBottom = 380;

    private const float RectangleLeft = 380;

    private const float RectangleRight = 540;

    private const float TextTop = 440;

    private const int ImageSide = 32;

    private const int PngQuality = 100;

    private const float ToolbarMoveX = 60;

    private const float ToolbarMoveY = 40;

    private const string ToolbarId = "toolbar";

    private const string GripId = "grip";

    private const string ToolbarExpected = "toolbar-expected.json";

    private const string CanonicalAssets = "smoke.assets";
}
