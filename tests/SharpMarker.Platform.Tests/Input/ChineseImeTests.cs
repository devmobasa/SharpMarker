using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Platform.Tests;

/// <summary>Protocol-to-document composition and surface-local candidate anchors on an owned fake display.</summary>
[Collection( "Native environment" )]
public sealed class ChineseImeTests
{
    [Theory]
    [InlineData( false, 120 )]
    [InlineData( true, 120 )]
    [InlineData( false, 240 )]
    [InlineData( true, 240 )]
    [InlineData( false, 200 )]
    [InlineData( true, 200 )]
    public void CompositionReplacementDeletionAndFocusKeepHanIndependentOfTheInterface( bool chinese, int scaleUnits )
    {
        using var f = new RuntimeFixture( textInput: true,
            outputs: Outputs( scaleUnits ), outputName: LocalNames.Output, fractional: true );
        f.Controller.ApplyConfiguration( new AppConfig( ), chinese ? UiText.SimplifiedChinese : UiText.English );
        Assert.Equal( scaleUnits / 120f, f.Runtime.RasterScale, 5 );
        f.Controller.Execute( CommandNames.EnterTextMode );
        f.Server.EnterPointer( 160, 160 );
        f.Server.LeftButton( true );
        f.Server.LeftButton( false );
        f.Flush( );
        f.Server.TextEnter( );
        f.Flush( );
        var origin = Cursor( f );

        Compose( f, "zhong", 1, 4 );
        Assert.Equal( "", f.Controller.Router.TextInput!.Text );
        var latinPreedit = Cursor( f );
        Assert.True( latinPreedit.X > origin.X );
        Compose( f, "中", 0, 3 );
        Assert.Equal( "", f.Controller.Router.TextInput!.Text );
        Assert.NotEqual( latinPreedit.X, Cursor( f ).X );
        Commit( f, "中文" );
        Assert.Equal( "中文", f.Controller.Router.TextInput!.Text );
        Assert.True( Cursor( f ).X > origin.X );

        // Replacing a reversed selection must not translate or discard neighbouring Han text.
        f.Controller.Handle( new KeyEvent( 0, KeyCode.ArrowLeft, "", true, false, Modifiers.Shift ) );
        f.Flush( );
        Compose( f, "guo", 0, 3 );
        Commit( f, "国" );
        Assert.Equal( "中国", f.Controller.Router.TextInput!.Text );
        f.Server.DeleteSurrounding( 3, 0 );
        f.Server.CommitText( "文" );
        Done( f );
        Assert.Equal( "中文", f.Controller.Router.TextInput!.Text );

        Compose( f, "取消", 0, 6 );
        Compose( f, "", 0, 0 );
        Assert.Equal( "中文", f.Controller.Router.TextInput!.Text );
        LoseAndRegainFocus( f );
        Commit( f, "输入" );
        Assert.Equal( "中文输入", f.Controller.Router.TextInput!.Text );
        f.Controller.Handle( new KeyEvent( 0, KeyCode.Enter, "", true, false, Modifiers.None ) );
        Assert.Equal( "中文输入", Assert.IsType<TextShape>( Assert.Single( f.Controller.State.Scene.Shapes ) ).Text );
        Assert.Null( f.Server.Failure );
    }

    private static void LoseAndRegainFocus( RuntimeFixture f )
    {
        Compose( f, "未提交", 0, 9 );
        f.Server.TextLeave( );
        f.Server.LeaveKeyboard( );
        f.Flush( );
        Assert.DoesNotContain( f.Controller.Build( ), node => node.Key.Owner == "text-preedit" );
        var rectangles = f.Server.CursorRectangles.Count;
        f.Server.CommitText( "过期" );
        Done( f, focused: false );
        Assert.Equal( rectangles, f.Server.CursorRectangles.Count );
        Assert.Equal( "中文", f.Controller.Router.TextInput!.Text );
        f.Server.EnterKeyboard( );
        f.Server.TextEnter( );
        f.Flush( );
    }

    private static FakeGlobal[] Outputs( int units ) =>
    [
        new( 120, "wl_output", 4, new( LocalNames.Output, 600 * units / 120, 360 * units / 120, 0, 0, 600, 360 ) ),
        new( 121, "zxdg_output_manager_v1", 3 ),
        new( 122, "wp_fractional_scale_manager_v1", 1 ),
        new( 123, "wp_viewporter", 1 )
    ];

    private static void Compose( RuntimeFixture f, string value, int begin, int end )
    {
        f.Server.Preedit( value, begin, end );
        Done( f );

        var marks = f.Controller
            .Build( )
            .Where( node => node.Key.Owner == "text-preedit" )
            .ToArray( );
        if ( value.Length == 0 )
        {
            Assert.Empty( marks );
        }
        else
        {
            Assert.IsType<TextSelectionVisual>( Assert.Single( marks ).Payload );
        }
    }

    private static void Commit( RuntimeFixture f, string value )
    {
        f.Server.CommitText( value );
        f.Server.Preedit( "", 0, 0 );
        Done( f );
    }

    private static void Done( RuntimeFixture f, bool focused = true )
    {
        var serial = ( uint ) f.Server.Requests.Count( request => request == "zwp_text_input_v3.commit" );
        f.Server.TextDone( serial );
        f.Flush( );
        if ( focused )
        {
            Cursor( f );
        }
    }

    private static (int X, int Y, int Width, int Height) Cursor( RuntimeFixture f )
    {
        var rect = f.Controller.Router.TextInput!.CursorRect;
        var actual = f.Server.CursorRectangles.Last( );
        Assert.Equal( (( int ) rect.Left, ( int ) rect.Top, Math.Clamp( ( int ) MathF.Ceiling( rect.Width ), 1, 4 ),
            Math.Max( 1, ( int ) MathF.Ceiling( rect.Height ) )), actual );

        return actual;
    }
}

file static class LocalNames
{
    internal const string Output = "IME-TEST";
}
