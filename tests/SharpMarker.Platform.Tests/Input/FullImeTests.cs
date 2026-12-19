using System.Text;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "Native environment" )]
public sealed class FullImeTests
{
    [Theory]
    [InlineData( null, false, "abXYcd" )]
    [InlineData( "", false, "abXYcd" )]
    [InlineData( "", true, "aXYd" )]
    [InlineData( "漢", false, "abcd" )]
    public void ResetAndDeleteOnlyBatchesPreserveSelectionUntilRealComposition( string? preedit, bool delete, string expected )
    {
        using var f = new Fixture( );
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "abXYcd" );

        s
            .Key( TestKeys.Home )
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.ArrowRight )
            .Key( TestKeys.ShiftArrowRight )
            .Key( TestKeys.ShiftArrowRight );

        f.Deliver = input =>
        {
            s.Send( input );
            var state = s.App.Router.TextInput!;
            f.Input.Configure( state.CursorRect, state.Text, caret: state.Caret, anchor: state.Anchor );
        };

        var snapshot = s.App.Router.TextInput!;
        f.Input.Configure( snapshot.CursorRect, snapshot.Text, caret: snapshot.Caret, anchor: snapshot.Anchor );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Server.Preedit( preedit, 0, preedit is null ? 0 : Encoding.UTF8.GetByteCount( preedit ) );
        if ( delete )
        {
            f.Server.DeleteSurrounding( 1, 1 );
        }

        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( expected, s.App.Router.TextInput!.Text );
        if ( !string.IsNullOrEmpty( preedit ) )
        {
            Assert.Equal( 2, s.App.Router.TextInput.Caret );
            Assert.Equal( 2, s.App.Router.TextInput.Anchor );
            Assert.Contains( s.App.Build( ), node => node.Payload is TextSelectionVisual { Underline: true } );
            Assert.DoesNotContain( s.App.Build( ), node => node.Payload is TextSelectionVisual { Underline: false } );

            f.Server.Preedit( null, 0, 0 );
            f.Server.TextDone( 2 );
            f.Connection.Display.Roundtrip( );
            Assert.Equal( "abcd", s.App.Router.TextInput.Text );
            Assert.DoesNotContain( s.App.Build( ), node => node.Payload is TextSelectionVisual );
        }

        f.Server.CommitText( "Z" );
        f.Server.Preedit( "", 0, 0 );
        f.Server.TextDone( string.IsNullOrEmpty( preedit ) ? 2u : 3u );
        f.Connection.Display.Roundtrip( );
        s.Key( TestKeys.Enter );
        Assert.Equal( delete ? "aZd" : "abZcd", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void ProtocolDeleteIsOutwardFromReversedSelectionAndUsesExactCodePoints( )
    {
        using var f = new Fixture( );
        var s = Scenario
            .Start( )
            .Command( CommandNames.EnterTextMode )
            .Press( 200, 200 )
            .Release( )
            .Text( "abक्XY🙂cd" );

        s.Send( new KeyEvent( 0, KeyCode.Home, "", true, false, Modifiers.Ctrl ) );

        // Select XY backwards: selection [4,6], caret=4, anchor=6.
        for ( var i = 0; i < 5; i++ )
        {
            s.Key( TestKeys.ArrowRight );
        }

        s
            .Key( TestKeys.ShiftArrowLeft )
            .Key( TestKeys.ShiftArrowLeft );

        f.Deliver = input =>
        {
            s.Send( input );
            var state = s.App.Router.TextInput!;
            f.Input.Configure( state.CursorRect, state.Text, caret: state.Caret, anchor: state.Anchor );
        };

        var snapshot = s.App.Router.TextInput!;
        f.Input.Configure( snapshot.CursorRect, snapshot.Text, caret: snapshot.Caret, anchor: snapshot.Anchor );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Server.DeleteSurrounding( 3, 4 ); // Virama immediately before XY, emoji immediately after.
        f.Server.CommitText( "Z" );
        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( "abकZcd", s.App.Router.TextInput!.Text );
        s.Key( TestKeys.Enter );
        Assert.Equal( "abकZcd", Assert.IsType<TextShape>( Assert.Single( s.Scene.Shapes ) )
            .Text );
    }

    [Fact]
    public void NullCommitCancelsAnEarlierCommitInTheSameProtocolBatch( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 1, 2, 2, 20 ), "unchanged" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Server.CommitText( "stale" );
        f.Server.CommitText( null );
        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );
        Assert.Empty( f.Events.OfType<TextCommit>( ) );
    }

    [Fact]
    public void SurroundingWindowIsUtf8BoundedAndCentredOnTheSelection( )
    {
        using var f = new Fixture( );
        var text = string.Concat( Enumerable.Repeat( "🙂漢", 900 ) );
        f.Input.Configure( new( 1, 2, 2, 20 ), text, caret: 3, anchor: 6 );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        var sent = Assert.Single( f.Server.SurroundingTexts );
        Assert.StartsWith( "🙂漢🙂漢", sent );
        var state = Assert.Single( f.Server.SurroundingStates );
        Assert.Equal( 7, state.Caret );
        Assert.Equal( 14, state.Anchor );
        Assert.InRange( Encoding.UTF8.GetByteCount( sent ), 1, 4000 );
        Assert.DoesNotContain( "�", sent );
        Assert.Contains( "zwp_text_input_v3/4", f.Server.Requests );
        Assert.Contains( "zwp_text_input_v3/5", f.Server.Requests );
    }

    [Fact]
    public void AStaleDoneAppliesTextWithoutSendingAnyProtocolStateUntilANonImeEdit( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 1, 2, 2, 20 ), "original" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        var sent = f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" );
        f.Server.CommitText( "stale" );
        f.Server.TextDone( 0 );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( "stale", Assert.Single( f.Events.OfType<TextCommit>( ) )
            .Text );

        Assert.Equal( sent, f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );
        f.Input.Configure( new( 2, 2, 3, 20 ), "originalstale!" );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( sent + 1, f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );
    }

    [Fact]
    public void LeaveClearsPreeditAndReenterKeepsTheProtocolSerial( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 1, 2, 2, 20 ), "" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Server.Preedit( "漢", 0, 3 );
        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );
        Assert.True( f.Input.Composing );
        f.Server.TextLeave( );
        f.Connection.Display.Roundtrip( );
        Assert.False( f.Input.Composing );
        Assert.Equal( "", f
            .Events.OfType<TextPreedit>( )
            .Last( )
            .Text );

        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        var sent = f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" );
        f.Server.CommitText( "再" );
        f.Server.TextDone( 2 );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( sent + 1, f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );
    }

    [Fact]
    public void EmptyDoneEchoOnEveryCommitSettlesWithoutLoopingOrPreedit( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 1, 2, 2, 20 ), "hello" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        var commits = f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" );
        Assert.Equal( 1, commits );

        for ( var round = 0; round < 5; round++ )
        {
            f.Server.TextDone( ( uint ) commits );
            f.Connection.Display.Roundtrip( );
            f.Connection.Display.Roundtrip( );
        }

        Assert.Equal( 1, f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );
        Assert.Empty( f.Events.OfType<TextPreedit>( ) );
    }

    [Fact]
    public void PreeditCursorMoveAndHiddenCursorStillDispatchWithSameText( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 1, 2, 2, 20 ), "" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );

        f.Server.Preedit( "漢", 0, 3 );
        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );

        f.Server.Preedit( "漢", 0, 0 );
        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );

        f.Server.Preedit( "漢", -1, -1 );
        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );

        var preedits = f.Events.OfType<TextPreedit>( ).ToArray( );
        Assert.Equal( 3, preedits.Length );
        Assert.Equal( (0, 1), (preedits[0].CursorBegin, preedits[0].CursorEnd) );
        Assert.Equal( (0, 0), (preedits[1].CursorBegin, preedits[1].CursorEnd) );
        Assert.Equal( (-1, -1), (preedits[2].CursorBegin, preedits[2].CursorEnd) );
    }

    [Fact]
    public void StaleDoneFollowedByFreshEmptyDoneFlushesPendingSurroundingText( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 1, 2, 2, 20 ), "a" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        var commitsBefore = f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" );

        f.Server.CommitText( "b" );
        f.Server.TextDone( 0 );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( commitsBefore, f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );

        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( commitsBefore + 1, f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );
        Assert.Equal( "ab", f.Server.SurroundingTexts.Last( ) );
    }

    [Fact]
    public void SubpixelCursorRectangleJitterDoesNotResendCommit( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 20.1f, 30.2f, 21.1f, 50.2f ), "text" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        var commitsBefore = f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" );

        f.Input.Configure( new( 20.8f, 30.7f, 21.8f, 50.7f ), "text" );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( commitsBefore, f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );
    }

    [Fact]
    public void ResentIdenticalPreeditStillDispatchesAfterEditorClearsPreedit( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 1, 2, 2, 20 ), "hello" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );

        f.Server.Preedit( "漢", 0, 3 );
        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );

        f.Server.Preedit( "漢", 0, 3 );
        f.Server.TextDone( 1 );
        f.Connection.Display.Roundtrip( );

        var preedits = f.Events.OfType<TextPreedit>( ).ToArray( );
        Assert.Equal( 2, preedits.Length );
        Assert.Equal( "漢", preedits[1].Text );
    }

    [Fact]
    public void EnterWithoutPrecedingLeaveResendsCurrentWireState( )
    {
        using var f = new Fixture( );
        f.Input.Configure( new( 1, 2, 2, 20 ), "hello" );
        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        var commitsBefore = f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" );

        f.Server.TextEnter( );
        f.Connection.Display.Roundtrip( );
        f.Connection.Display.Roundtrip( );
        Assert.Equal( commitsBefore + 1, f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" ) );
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

            Connection.Display.Roundtrip( );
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
