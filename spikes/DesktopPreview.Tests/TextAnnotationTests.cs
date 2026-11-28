using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using SharpMarker.Domain;
using Slider = SharpMarker.Interaction.Widgets.Slider;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class TextAnnotationTests
{
    [AvaloniaTheory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void TextToolCreatesStyledUnicodeAndMultilineTextWithoutTriggeringDrawingShortcuts( double scale )
    {
        var time = new AnnotationTimeProvider( );
        using var host = new EditingTestHost( scale, time: time );
        host.Click( "tool.text" );
        Assert.Null( host.Toolbar.Layout.Find( "width" ) );
        host.Click( "swatch:1" );
        host.Entry( "font", "36" );
        host.ClickAt( new( 160, 450 ) );
        Assert.True( host.Session.Controller.Router.AcceptsText );
        host.Key( Key.E );
        host.Window.KeyTextInput( "Text é 🙂" );
        host.Key( Key.Return, RawInputModifiers.Shift );
        host.Window.KeyTextInput( "Second line" );
        Assert.Empty( host.Session.Snapshot.Document.Active.Shapes );
        var hides = 0;
        host.Session.HideRequested += ( ) => hides++;
        host.Key( Key.Escape );
        var text = Assert.IsType<TextShape>( Assert.Single( host.Session.Snapshot.Document.Active.Shapes ) );
        Assert.Equal( "Text é 🙂\nSecond line", text.Text );
        Assert.Equal( EditingTestHost.Swatch( host.Session, 1 ), text.Style.Stroke );
        Assert.Equal( 36, text.TextStyle.Size );
        Assert.Equal( 0, hides );
        Assert.False( host.Session.Controller.Router.AcceptsText );
        time.Advance( TimeSpan.FromSeconds( 1 ) );
        host.Key( Key.Escape );
        Assert.Equal( 1, hides );
    }

    [AvaloniaTheory]
    [InlineData( 1 )]
    [InlineData( 2 )]
    public void SelectedTextCanBeRestyledMovedResizedAndReopenedWithHistory( double scale )
    {
        using var directory = new PreviewTemporaryDirectory( );
        using var host = new EditingTestHost( scale );
        var rectangle = host.Rectangle( new( 600, 450 ), new( 750, 550 ) );
        var untouched = host.Rectangle( rectangle );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        host.Window.KeyTextInput( "Annotation" );
        host.Key( Key.Return );
        var original = Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) );
        var defaults = host.Session.Snapshot.Tools.Text;
        host.Click( "tool.select" );
        host.Key( Key.A, RawInputModifiers.Meta );
        host.Entry( "font", "48" );
        host.Click( "swatch:1" );
        Assert.Equal( 48, Text( host ).TextStyle.Size );
        Assert.Equal( defaults, host.Session.Snapshot.Tools.Text );
        Assert.Equal( untouched.Style.Width, host.Rectangle( rectangle ).Style.Width );
        host.Key( Key.Right );
        Assert.Equal( original.Placement.Origin.X + 1, Text( host ).Placement.Origin.X );
        var handle = Assert.Single( host.Session.Controller.Build( ), node => node.Key.Owner == "selection:se" ).Bounds.Center;
        host.Drag( new( handle.X, handle.Y ), new( handle.X + 80, handle.Y + 40 ) );
        Assert.NotEqual( 48, Text( host ).TextStyle.Size );
        var path = directory.File( "text.wayscriber" );
        SavedDrawings.Save( path, host.Session.Snapshot );
        var resized = Text( host );
        host.Session.Restore( SavedDrawings.Load( path ) );
        Assert.Equal( resized, Text( host ) );
        host.Key( Key.Z, RawInputModifiers.Meta );
        Assert.Equal( 48, Text( host ).TextStyle.Size );
        host.Key( Key.Z, RawInputModifiers.Meta | RawInputModifiers.Shift );
        Assert.Equal( resized, Text( host ) );
    }

    [AvaloniaFact]
    public void TextSelectionAndUndoStayInsideTheEditorAndTypingControlsTrackTheDraft( )
    {
        using var host = new EditingTestHost( );
        host.Rectangle( new( 600, 450 ), new( 750, 550 ) );
        host.Click( "tool.text" );
        host.ClickAt( new( 160, 450 ) );
        var document = host.Session.Snapshot.Document;
        host.Window.KeyTextInput( "Replace me" );
        host.Key( Key.A, RawInputModifiers.Meta );
        host.Window.KeyTextInput( "New text" );
        Assert.Equal( "New text", host.Session.Controller.Router.TextInput!.Text );
        host.Key( Key.Z, RawInputModifiers.Meta );
        Assert.Equal( "Replace me", host.Session.Controller.Router.TextInput!.Text );
        Assert.Same( document, host.Session.Snapshot.Document );
        host.Key( Key.Z, RawInputModifiers.Meta | RawInputModifiers.Shift );
        host.Click( "swatch:0" );
        Assert.Equal( EditingTestHost.Swatch( host.Session, 0 ), host.Session.Controller.Widgets.TypedControls!.Value.Style.Stroke );
        host.Entry( "font", "40" );
        var size = Assert.IsType<Slider>( host.Toolbar.Layout.Find( "font" )!.Widget );
        Assert.Equal( 40, size.Value );
        host.Key( Key.Return );
        Assert.Equal( "New text", Text( host ).Text );
        Assert.Equal( EditingTestHost.Swatch( host.Session, 0 ), Text( host ).Style.Stroke );
        Assert.Equal( 40, Text( host ).TextStyle.Size );
    }

    private static TextShape Text( EditingTestHost host ) => Assert.Single( host.Session.Snapshot.Document.Active.Shapes.OfType<TextShape>( ) );

    private sealed class AnnotationTimeProvider : TimeProvider
    {
        private long _timestamp;

        public override long GetTimestamp( ) => _timestamp;

        internal void Advance( TimeSpan duration ) => _timestamp += ( long ) (duration.TotalSeconds * TimestampFrequency);
    }
}
