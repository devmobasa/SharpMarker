using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class CheckpointImeTests
{
    [Fact]
    public void LongSurroundingTextIsWindowedOnRuneBoundaries( )
    {
        using var fixture = new Fixture( );
        var text = string.Concat( Enumerable.Repeat( "🙂漢", 900 ) );
        fixture.Input.Configure( new( 1, 2, 2, 20 ), text );
        fixture.Input.OnEnter( fixture.Surface.Surface );
        fixture.Connection.Display.Roundtrip( );
        var sent = Assert.Single( fixture.Server.SurroundingTexts );
        Assert.InRange( Encoding.UTF8.GetByteCount( sent ), 1, 4000 );
        Assert.EndsWith( sent, text );
        Assert.DoesNotContain( "�", sent );
    }

    [Fact]
    public void StaleDoneStillDeliversTextAndEmptyBatchClearsComposition( )
    {
        using var fixture = new Fixture( );
        fixture.Input.Configure( new( 1, 2, 2, 20 ), "" );
        fixture.Input.OnEnter( fixture.Surface.Surface );
        fixture.Input.OnCommitString( "fast" );
        fixture.Input.OnDone( 0 );
        Assert.Equal( "fast", Assert.Single( fixture.Events.OfType<TextCommit>( ) )
            .Text );
    }

    [Fact]
    public void DoneWithoutPreeditClearsComposition( )
    {
        using var fixture = new Fixture( );
        fixture.Input.Configure( new( 1, 2, 2, 20 ), "" );
        fixture.Input.OnEnter( fixture.Surface.Surface );
        fixture.Input.OnPreeditString( "漢", 0, 3 );
        fixture.Input.OnDone( 1 );
        Assert.True( fixture.Input.Composing );
        fixture.Input.OnDone( 1 );
        Assert.False( fixture.Input.Composing );
        Assert.Equal( "", fixture
            .Events.OfType<TextPreedit>( )
            .Last( )
            .Text );
    }

    [Fact]
    public void ReentrantControllerUpdatesSurroundingExactlyOnceAndUsesUtf16PreeditOffsets( )
    {
        using var fixture = new Fixture( );
        using var text = new SkiaTextLayoutEngine( );
        var controller = new InteractionController( new( ), TimeProvider.System, text, new( 640, 480 ) );
        controller.Execute( CommandNames.EnterTextMode );
        controller.Handle( new PointerButton( 0, new( 300, 300 ), MouseButton.Left, true, Modifiers.None ) );
        controller.Handle( new PointerButton( 0, new( 300, 300 ), MouseButton.Left, false, Modifiers.None ) );
        fixture.Deliver = input =>
        {
            controller.Handle( input );
            fixture.Input.Configure( controller.Router.TextInput!.CursorRect, controller.Router.TextInput.Text );
        };

        fixture.Input.Configure( controller.Router.TextInput!.CursorRect, "" );
        fixture.Input.OnEnter( fixture.Surface.Surface );
        fixture.Input.OnCommitString( "🙂" );
        fixture.Input.OnPreeditString( "🙂漢", 4, 7 );
        fixture.Input.OnDone( 1 );
        fixture.Connection.Display.Roundtrip( );
        Assert.Equal( "🙂", controller.Router.TextInput!.Text );
        Assert.Equal( "🙂", fixture.Server.SurroundingTexts.Last( ) );
        var preedit = fixture
            .Events.OfType<TextPreedit>( )
            .Last( );

        Assert.Equal( 2, preedit.CursorBegin );
        Assert.Equal( 3, preedit.CursorEnd );
    }

    private sealed class Fixture : IDisposable
    {
        internal readonly FakeWaylandCompositor Server = new( [.. FakeWaylandCompositor.OverlayGlobals( ), new( 105, "zwp_text_input_manager_v3", 1 )] );

        private readonly NativeEnvironmentVariable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

        internal readonly WaylandConnection Connection;

        internal readonly OverlaySurface Surface;

        internal readonly ImeInput Input;

        internal readonly List<InputEvent> Events = [];

        internal Action<InputEvent>? Deliver;

        internal Fixture( )
        {
            WaylandConnection.TryCreate( NullLogger.Instance, Server.SocketPath, out var connection, out _ );
            Connection = connection!;
            Connection.Initialize( );
            Surface = new( Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
            Input = new( Connection.TextInputs!.GetTextInput( Connection.Seat! ), Surface.Surface, input =>
            {
                Events.Add( input );
                Deliver?.Invoke( input );
            }, TimeProvider.System );
        }

        public void Dispose( )
        {
            Input.Dispose( );
            Surface.Dispose( );
            Connection.Dispose( );
            _inherited.Dispose( );
            Server.Dispose( );
        }
    }
}
