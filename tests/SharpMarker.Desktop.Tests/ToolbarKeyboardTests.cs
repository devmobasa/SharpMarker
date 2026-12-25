using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using MouseButton = Avalonia.Input.MouseButton;
using Slider = SharpMarker.Interaction.Widgets.Slider;

namespace SharpMarker.Desktop.Tests;

/// <summary>Keyboard tests hold model time still so AddTestScene's toolbar dodge cannot move the entry between lookup and press.</summary>
public sealed class ToolbarKeyboardTests
{
    [AvaloniaTheory]
    [InlineData( RawInputModifiers.Meta )]
    [InlineData( RawInputModifiers.Meta | RawInputModifiers.Shift )]
    public void CommandHistoryKeysLeaveWidthEntryEditableAndCanvasHistoryUntouched( RawInputModifiers modifiers )
    {
        var session = new PreviewSession( new PreviewSessionServices { Time = new ManualTimeProvider( ) } );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 960, Height = 640, Content = canvas };
        try
        {
            session.AddTestScene( );
            session.AddTestScene( );
            session.Execute( CommandNames.Undo );
            OpenWidthEntry( window, canvas, session );
            var before = session.Snapshot;
            Press( window, Key.Z, "z", modifiers );
            Press( window, Key.Z, "z", modifiers );
            Assert.True( session.Controller.Router.AcceptsText );
            Assert.Same( before, session.Snapshot );
            PressText( window, Key.D8, "8" );
            Press( window, Key.Return );
            Assert.False( session.Controller.Router.AcceptsText );
            Assert.Equal( 8, session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
            Assert.Same( before.Document, session.Snapshot.Document );
            Assert.Same( before.Histories, session.Snapshot.Histories );
            Press( window, Key.Z, "z", modifiers );
            var expectedShapes = modifiers.HasFlag( RawInputModifiers.Shift ) ? 2 : 0;
            Assert.Equal( expectedShapes, session.Snapshot.Document.Active.Shapes.Length );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void CommandAAndBackspaceEditTheWidthWithoutSelectingOrDeletingDrawings( )
    {
        var session = new PreviewSession( new PreviewSessionServices { Time = new ManualTimeProvider( ) } );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 960, Height = 640, Content = canvas };
        try
        {
            session.AddTestScene( );
            OpenWidthEntry( window, canvas, session );
            var before = session.Snapshot;
            PressText( window, Key.D9, "9" );
            Press( window, Key.A, "a", RawInputModifiers.Meta );
            Press( window, Key.Back );
            Assert.True( session.Controller.Router.AcceptsText );
            Assert.Empty( session.Controller.State.Selection );
            Assert.Same( before.Document, session.Snapshot.Document );
            PressText( window, Key.D8, "8" );
            Press( window, Key.Return );
            Assert.Equal( 8, session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
            Assert.Same( before.Document, session.Snapshot.Document );
            Assert.Same( before.Histories, session.Snapshot.Histories );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void KeypadDigitsAndDecimalPermitCommittedTextInWidthEntry( )
    {
        var session = new PreviewSession( new PreviewSessionServices { Time = new ManualTimeProvider( ) } );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 960, Height = 640, Content = canvas };
        try
        {
            OpenWidthEntry( window, canvas, session );
            PressText( window, Key.NumPad8, "8" );
            PressText( window, Key.Decimal, "." );
            PressText( window, Key.NumPad5, "5" );
            Press( window, Key.Return );
            Assert.Equal( 8.5f, session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
            Assert.False( session.Controller.Router.AcceptsText );
            Assert.Empty( session.Snapshot.Document.Active.Shapes );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void EscapeCancelsWidthEntryAndHidesTheOverlayOnceTheGuardHasPassed( )
    {
        var time = new ManualTimeProvider( );
        var session = new PreviewSession( new PreviewSessionServices { Time = time } );
        using var canvas = new PreviewCanvas( session ) { Focusable = true };
        var window = new Window { Width = 960, Height = 640, Content = canvas };
        var hides = 0;
        session.HideRequested += ( ) => hides++;
        try
        {
            var width = session.Snapshot.Tools.StyleFor( Tool.Pen ).Width;
            OpenWidthEntry( window, canvas, session );
            PressText( window, Key.D9, "9" );
            Press( window, Key.Escape );
            Assert.False( session.Controller.Router.AcceptsText );
            Assert.Equal( 0, hides );
            Assert.Equal( width, session.Snapshot.Tools.StyleFor( Tool.Pen ).Width );
            Press( window, Key.Escape );
            Assert.Equal( 0, hides );
            time.Advance( TimeSpan.FromMilliseconds( 400 ) );
            Press( window, Key.Escape );
            Assert.Equal( 1, hides );
        }
        finally
        {
            canvas.Pause( );
            window.Close( );
        }
    }

    private static void OpenWidthEntry( Window window, PreviewCanvas canvas, PreviewSession session )
    {
        window.Show( );
        canvas.Resume( );
        Dispatcher.UIThread.RunJobs( );
        var toolbar = EditingTestHost.FindToolbar( session );
        var box = toolbar.Layout.Find( "width" )!;
        var slider = Assert.IsType<Slider>( box.Widget );
        var entry = slider.EntryIn( box.Bounds ).Center + toolbar.Shift;
        var point = new Point( entry.X, entry.Y );
        window.MouseDown( point, MouseButton.Left );
        window.MouseUp( point, MouseButton.Left );
        Assert.True( session.Controller.Router.AcceptsText, ClosedEntryReport( session ) );
    }

    /// <summary>
    /// Names the input owners and blockers when a press on the width value does not open its entry.
    /// </summary>
    private static string ClosedEntryReport( PreviewSession session )
    {
        var controller = session.Controller;
        var surfaces = controller.State.Surfaces.Items;
        var slots = Enum.GetValues<OperationSlot>( );
        var progress = slots
            .Select( slot => OperationSpecs.For( slot ).Surface )
            .ToHashSet( );

        var top = surfaces.Count == 0 ? "none" : surfaces[^1].Id.Value;
        var stack = string.Join( ", ", surfaces.Select( surface => $"{surface.Id.Value} ({surface.Traits})" ) );
        var modal = surfaces.Any( surface => surface.Traits.HasFlag( SurfaceTraits.Modal ) );
        var shown = surfaces.Any( surface => progress.Contains( surface.Id ) );
        var busy = string.Join( ", ", slots.Where( controller.State.Operations.IsBusy ) );
        var router = controller.Router;
        string[] parts =
        [
            $"top surface {top}", $"stack, bottom to top: {stack}", $"AcceptsText {router.AcceptsText}",
            $"pointer captured by {router.Captured?.Value ?? "none"}", $"buttons held {router.ButtonsHeld}", $"gesture {controller.HasGesture}",
            $"modal surface {modal}", $"progress surface {shown}", $"busy slots [{busy}]", $"notice \"{controller.State.Notices.Text}\""
        ];

        return "The width entry did not open: " + string.Join( "; ", parts );
    }

    private static void PressText( Window window, Key key, string symbol )
    {
        KeyEventArgs? delivered = null;
        window.AddHandler( InputElement.KeyDownEvent, Observe, RoutingStrategies.Bubble, handledEventsToo: true );
        try
        {
            window.KeyPress( key, RawInputModifiers.None, PhysicalKey.None, symbol );
            Assert.NotNull( delivered );
            Assert.False( delivered.Handled );
            window.KeyTextInput( symbol );
            window.KeyRelease( key, RawInputModifiers.None, PhysicalKey.None, symbol );
        }
        finally
        {
            window.RemoveHandler( InputElement.KeyDownEvent, Observe );
        }

        void Observe( object? sender, KeyEventArgs args ) => delivered = args;
    }

    private static void Press( Window window, Key key, string? symbol = null, RawInputModifiers modifiers = RawInputModifiers.None )
    {
        window.KeyPress( key, modifiers, PhysicalKey.None, symbol );
        window.KeyRelease( key, modifiers, PhysicalKey.None, symbol );
    }
}
