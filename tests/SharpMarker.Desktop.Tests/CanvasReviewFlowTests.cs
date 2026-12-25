using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Interaction;
using SkiaSharp;

namespace SharpMarker.Desktop.Tests;

public sealed class CanvasReviewFlowTests
{
    [AvaloniaFact]
    public async Task CanvasReviewHasOnlyTheLinuxExportButtons( )
    {
        using var session = new PreviewSession( );
        session.Resize( new( 800, 600 ), 1 );
        session.Execute( CommandNames.ReviewCanvasPng );
        await IdleAsync( session, OperationSlot.Review );
        var buttons = session.Controller
            .Build( )
            .Where( IsReviewButton )
            .Select( node => node.Key.Owner );

        Assert.Equal( ["review:reset", "review:copy", "review:save", "review:close"], buttons );
    }

    [AvaloniaFact]
    public async Task CutShortcutsLeaveCanvasCropEditableAndEscapeClosesReview( )
    {
        using var session = new PreviewSession( );
        session.Resize( new( 800, 600 ), 1 );
        session.AddTestScene( );
        var snapshot = session.Snapshot;
        session.Execute( CommandNames.ReviewCanvasPng );
        await IdleAsync( session, OperationSlot.Review );
        Key( session, KeyCode.ArrowRight, Modifiers.Ctrl | Modifiers.Alt );
        var cropped = Visual( session );

        Key( session, KeyCode.X );
        Key( session, KeyCode.Z, Modifiers.Ctrl );
        Key( session, KeyCode.Y, Modifiers.Ctrl );
        Key( session, KeyCode.Z, Modifiers.Ctrl | Modifiers.Shift );

        Assert.Equal( cropped, Visual( session ) );
        Assert.False( Visual( session ).CropLocked );
        Assert.False( session.Controller.State.Operations.IsBusy( OperationSlot.ReviewCut ) );
        Key( session, KeyCode.ArrowRight, Modifiers.Ctrl | Modifiers.Alt );
        Assert.True( Visual( session ).CropBounds.Left > cropped.CropBounds.Left );
        Key( session, KeyCode.Escape );
        Assert.DoesNotContain( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "review" );
        Assert.Same( snapshot, session.Snapshot );
    }

    [AvaloniaTheory]
    [InlineData( true, true )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( false, false )]
    public async Task CanvasReviewResetsCropsDeliversAndClosesWithoutChangingTheDrawing( bool copy, bool button )
    {
        using var files = new ExportTestDirectory( );
        var clipboard = new ExportTestClipboard( );
        using var session = new PreviewSession( new PreviewSessionServices { ImageClipboard = clipboard } );
        session.Resize( new( 800, 600 ), 1 );
        var preferences = PreviewPreferences.Defaults;
        session.ApplyPreferences( preferences with { Authored = preferences.Authored with { Capture = files.Config } } );
        session.AddTestScene( );
        var snapshot = session.Snapshot;
        session.Execute( CommandNames.ReviewCanvasPng );
        await IdleAsync( session, OperationSlot.Review );
        var whole = Visual( session );

        Key( session, KeyCode.ArrowRight, Modifiers.Ctrl | Modifiers.Alt );
        Assert.True( Visual( session ).CropBounds.Left > whole.CropBounds.Left );
        Click( session, ResetButton );
        Assert.Equal( whole.CropBounds, Visual( session ).CropBounds );
        Key( session, KeyCode.ArrowRight, Modifiers.Ctrl | Modifiers.Alt );

        if ( button )
        {
            Click( session, copy ? CopyButton : SaveButton );
        }
        else
        {
            Key( session, copy ? KeyCode.C : KeyCode.S, Modifiers.Ctrl );
        }

        await IdleAsync( session, OperationSlot.ReviewDelivery );
        var paths = Directory.GetFiles( files.Path );
        Assert.Equal( copy ? 0 : 1, paths.Length );
        Assert.Equal( copy, clipboard.Bytes is not null );
        var png = clipboard.Bytes ?? File.ReadAllBytes( Assert.Single( paths ) );
        using var pixels = SKBitmap.Decode( png );
        Assert.Equal( 799, pixels.Width );
        Assert.Equal( 600, pixels.Height );
        Assert.Same( snapshot, session.Snapshot );
        Click( session, CloseButton );
        Assert.DoesNotContain( session.Controller.State.Surfaces.Items, surface => surface.Id.Value == "review" );
    }

    private static bool IsReviewButton( DisplayNode node )
    {
        return node.Key.Owner.StartsWith( ReviewPrefix, StringComparison.Ordinal ) && node.Payload is WidgetVisual { Kind: WidgetKind.Button };
    }

    private static void Click( PreviewSession session, string owner )
    {
        var node = Assert.Single( session.Controller.Build( ), node => node.Key.Owner == owner );
        var position = node.Bounds.Center;
        session.Handle( new PointerButton( session.Now, position, MouseButton.Left, true, Modifiers.None ) );
        session.Handle( new PointerButton( session.Now, position, MouseButton.Left, false, Modifiers.None ) );
    }

    private static ReviewVisual Visual( PreviewSession session )
    {
        var visuals = session.Controller
            .Build( )
            .Select( node => node.Payload )
            .OfType<ReviewVisual>( );

        return Assert.Single( visuals );
    }

    private static void Key( PreviewSession session, KeyCode key, Modifiers mods = Modifiers.None )
    {
        session.Handle( new KeyEvent( session.Now, key, "", true, false, mods ) );
        session.Handle( new KeyEvent( session.Now, key, "", false, false, mods ) );
    }

    private static async Task IdleAsync( PreviewSession session, OperationSlot slot )
    {
        var completed = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        void Observe( )
        {
            if ( !session.Controller.State.Operations.IsBusy( slot ) )
            {
                completed.TrySetResult( );
            }
        }

        session.OperationChanged += Observe;
        try
        {
            Observe( );
            await completed.Task.WaitAsync( TimeSpan.FromSeconds( CompletionTimeoutSeconds ) );
        }
        finally
        {
            session.OperationChanged -= Observe;
        }
    }

    private const string ReviewPrefix = "review:";

    private const string ResetButton = ReviewPrefix + "reset";

    private const string CopyButton = ReviewPrefix + "copy";

    private const string SaveButton = ReviewPrefix + "save";

    private const string CloseButton = ReviewPrefix + "close";

    private const int CompletionTimeoutSeconds = 10;
}
