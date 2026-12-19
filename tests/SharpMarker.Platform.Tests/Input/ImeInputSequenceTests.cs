using CsCheck;
using Microsoft.Extensions.Logging.Abstractions;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Platform.Wayland;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

[Collection( "NativeEnvironment" )]
public sealed class ImeInputSequenceTests
{
    private static readonly string[] SampleTexts = ["", "a", "hello", "漢🙂文", "alpha beta"];

    private static readonly string[] SampleCommits = ["x", "界", "🙂"];

    private static readonly string[] SamplePreedits = ["", "漢", "かな"];

    [Fact]
    public void RandomConfigureEnterLeaveAndDoneSequencesMatchFreshWireState( )
    {
        var steps = StepGenerator( ).List[1, 14];
        steps.Sample( sequence =>
        {
            using var warm = new Fixture( );
            var entered = false;
            Rect2? rect = null;
            var text = "";
            var caret = 0;
            var anchor = 0;
            var serial = 0u;
            var hasStaleEdit = false;

            foreach ( var step in sequence )
            {
                switch ( step.Kind )
                {
                    case StepKind.Configure:
                        rect = step.HasRect ? step.Rect : null;
                        text = step.Text;
                        caret = Math.Clamp( step.Caret, 0, text.Length );
                        anchor = Math.Clamp( step.Anchor, 0, text.Length );
                        warm.Input.Configure( rect, text, force: false, caret: caret, anchor: anchor );
                        warm.Flush( );
                        serial = warm.CommitCount( );
                        if ( entered && rect is not null )
                        {
                            hasStaleEdit = false;
                        }

                        break;
                    case StepKind.Enter:
                        entered = true;
                        warm.Server.TextEnter( );
                        warm.Flush( );
                        serial = warm.CommitCount( );
                        if ( rect is not null )
                        {
                            hasStaleEdit = false;
                        }

                        break;
                    case StepKind.Leave:
                        entered = false;
                        warm.Server.TextLeave( );
                        warm.Flush( );
                        hasStaleEdit = false;

                        break;
                    case StepKind.Done:
                        var enabledBefore = warm.Input.Enabled;
                        if ( step.Commit is { } commit )
                        {
                            warm.Server.CommitText( commit );
                        }

                        if ( step.Preedit.Length > 0 )
                        {
                            warm.Server.Preedit( step.Preedit, 0, System.Text.Encoding.UTF8.GetByteCount( step.Preedit ) );
                        }

                        var doneSerial = StaleOrFreshSerial( step.Fresh, serial );
                        warm.Server.TextDone( doneSerial );
                        warm.Flush( );
                        if ( enabledBefore && (step.Commit is not null || step.Preedit.Length > 0) )
                        {
                            ApplyLocalEdit( ref text, ref caret, ref anchor, step.Commit, step.Preedit );
                            if ( !step.Fresh )
                            {
                                hasStaleEdit = true;
                            }
                        }

                        if ( enabledBefore && step.Fresh )
                        {
                            hasStaleEdit = false;
                        }

                        serial = warm.CommitCount( );

                        break;
                }
            }

            if ( hasStaleEdit && warm.Input.Enabled )
            {
                warm.Server.TextDone( serial );
                warm.Flush( );
                serial = warm.CommitCount( );
            }

            using var fresh = new Fixture( );
            fresh.Input.Configure( rect, text, force: false, caret: caret, anchor: anchor );
            if ( entered )
            {
                fresh.Server.TextEnter( );
            }

            fresh.Flush( );

            Assert.Equal( fresh.Input.Enabled, warm.Input.Enabled );
            if ( fresh.Input.Enabled )
            {
                Assert.Equal( fresh.Server.SurroundingStates.Last( ), warm.Server.SurroundingStates.Last( ) );
                Assert.Equal( fresh.Server.CursorRectangles.Last( ), warm.Server.CursorRectangles.Last( ) );

                // An empty done echoing the current serial while idle must settle with no new commit or preedit.
                if ( !warm.Input.Composing )
                {
                    var commitsBefore = warm.CommitCount( );
                    var preeditsBefore = warm.Events.OfType<TextPreedit>( ).Count( );
                    warm.Server.TextDone( serial );
                    warm.Flush( );
                    Assert.Equal( commitsBefore, warm.CommitCount( ) );
                    Assert.Equal( preeditsBefore, warm.Events.OfType<TextPreedit>( ).Count( ) );
                }
            }
        }, iter: 35 );
    }

    private static uint StaleOrFreshSerial( bool fresh, uint serial )
    {
        if ( fresh )
        {
            return serial;
        }

        return serial > 0 ? serial - 1 : 99u;
    }

    private static void ApplyLocalEdit( ref string text, ref int caret, ref int anchor, string? commit, string preedit )
    {
        var start = Math.Min( caret, anchor );
        var end = Math.Max( caret, anchor );
        var replacement = commit is null && preedit.Length == 0 ? text[start..end] : commit ?? "";
        text = text[..start] + replacement + text[end..];
        if ( commit is not null || preedit.Length > 0 )
        {
            caret = start + replacement.Length;
            anchor = caret;
        }
    }

    private static Gen<Step> StepGenerator( )
    {
        var texts = Gen.Int[0, SampleTexts.Length - 1].Select( index => SampleTexts[index] );
        var commits = Gen.Int[0, SampleCommits.Length - 1].Select( index => SampleCommits[index] );
        var preedits = Gen.Int[0, SamplePreedits.Length - 1].Select( index => SamplePreedits[index] );
        var configure = Gen
            .Select( Gen.Bool, Gen.Float[0, 80], Gen.Float[0, 80], Gen.Float[1, 6], Gen.Float[8, 30], texts, Gen.Int[0, 12], Gen.Int[0, 12] )
            .Select( ( hasRect, left, top, width, height, text, caret, anchor ) =>
                new Step( StepKind.Configure, hasRect, new( left, top, left + width, top + height ), text, caret, anchor, false, null, "" ) );

        var enter = Gen.Const( new Step( StepKind.Enter, false, default, "", 0, 0, false, null, "" ) );
        var leave = Gen.Const( new Step( StepKind.Leave, false, default, "", 0, 0, false, null, "" ) );
        var done = Gen
            .Select( Gen.Bool, Gen.Bool, commits, preedits )
            .Select( ( fresh, hasCommit, commit, preedit ) =>
                new Step( StepKind.Done, false, default, "", 0, 0, fresh, hasCommit ? commit : null, preedit ) );

        return Gen.Frequency( (4, configure), (2, enter), (1, leave), (4, done) );
    }

    private enum StepKind
    {
        Configure,
        Enter,
        Leave,
        Done
    }

    private readonly record struct Step( StepKind Kind, bool HasRect, Rect2 Rect, string Text, int Caret, int Anchor,
        bool Fresh, string? Commit, string Preedit );

    private sealed class Fixture : IDisposable
    {
        internal readonly FakeWaylandCompositor Server = new( [.. FakeWaylandCompositor.OverlayGlobals( ), new( 105, "zwp_text_input_manager_v3", 1 )] );

        private readonly NativeEnvironmentVariable _inherited = NativeEnvironmentVariable.Unset( "WAYLAND_SOCKET" );

        internal readonly WaylandConnection Connection;

        internal readonly OverlaySurface Surface;

        internal readonly ImeInput Input;

        internal readonly List<InputEvent> Events = [];

        internal Fixture( )
        {
            WaylandConnection.TryCreate( NullLogger.Instance, Server.SocketPath, out var connection, out _ );
            Connection = connection!;
            Connection.Initialize( );
            Surface = new( Connection, null, new LayerShellAdapter( NullLogger.Instance ), NullLogger.Instance );
            Input = new( Connection.TextInputs!.GetTextInput( Connection.Seat! ), Surface.Surface, Events.Add, TimeProvider.System );
            Connection.Display.Roundtrip( );
        }

        internal void Flush( )
        {
            Connection.Display.Roundtrip( );
            Connection.Display.Roundtrip( );
        }

        internal uint CommitCount( ) => ( uint ) Server.Requests.Count( request => request == "zwp_text_input_v3.commit" );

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
