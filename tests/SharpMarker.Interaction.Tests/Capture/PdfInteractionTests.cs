using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class PdfInteractionTests
{
    public static IEnumerable<object[]> Gestures( ) =>
        from command in new[] { "save_scene_pdf", "save_board_pdf", "save_all_scenes_pdf" }
        from gesture in new[] { "stroke", "move", "resize", "bend", "text" }
        select new object[] { command, gesture };

    [Theory]
    [MemberData( nameof( Gestures ) )]
    public void PdfOptionsDoNotBypassOrCancelAnActiveInteraction( string command, string gesture )
    {
        var s = Start( gesture );
        if ( gesture == "stroke" )
        {
            s
                .Command( CommandNames.EnterPenMode )
                .Press( 600, 500 )
                .Move( 650, 550 );
        }
        else if ( gesture == "text" )
        {
            s
                .Command( CommandNames.EnterTextMode )
                .Press( 600, 500 )
                .Release( )
                .Text( "unfinished" );
        }
        else
        {
            s
                .Command( CommandNames.EnterSelectMode )
                .Command( CommandNames.SelectAllObjects );

            var start = gesture switch
            {
                "resize" => s
                    .App.Build( )
                    .Single( node => node.Key.Owner == "selection:se" )
                    .Bounds.Center,
                "bend" => s
                    .App.Build( )
                    .Single( node => node.Key.Owner == "selection:bend" )
                    .Bounds.Center,
                _ => new Point2( 350, 275 )
            };

            s
                .Press( start.X, start.Y )
                .Move( start.X + 30, start.Y + 30 );
        }

        var session = s.Session;
        var capture = s.App.Router.Captured;
        var draft = s.App.Widgets.TypedShape;
        Assert.False( s.App.Availability( command )
            .Available );

        s.Command( command );

        Assert.Empty( s.Effects.OfType<SavePdf>( ) );
        Assert.Same( session, s.Session );
        Assert.Equal( capture, s.App.Router.Captured );
        Assert.Equal( draft, s.App.Widgets.TypedShape );
        if ( gesture != "text" )
        {
            Assert.True( s.App.HasGesture );
            s.Release( );
            Assert.NotEqual( session.Document, s.Session.Document );
        }
    }

    [Theory]
    [InlineData( TestSurfaceNames.Menu )]
    [InlineData( TestSurfaceNames.Picker )]
    [InlineData( "fonts" )]
    public void AReboundPdfKeyStaysWithTheOpenMenuOrPicker( string surface )
    {
        var s = Start( "" );
        s.App.ApplyConfiguration(
            s.App.State.Config with { Keybindings = s.App.State.Config.Keybindings.Add( new( "share.save-scene-pdf" ), ["Ctrl+Alt+Y"] ) } );

        switch ( surface )
        {
            case "menu":
                s
                    .Press( 1000, 700, button: MouseButton.Right )
                    .Release( button: MouseButton.Right );

                break;
            case "picker":
                s.App.OpenColorPicker( );

                break;
            case "fonts":
                s.Command( CommandNames.OpenFontPicker );

                break;
        }

        Assert.Contains( surface, s.Surfaces );
        var session = s.Session;

        s.Key( TestKeys.CtrlAltY );

        Assert.Empty( s.Effects.OfType<SavePdf>( ) );
        Assert.Same( session, s.Session );
        Assert.Contains( surface, s.Surfaces );
    }

    private static Scenario Start( string gesture )
    {
        var session = Session.Create( );
        var arrow = new ArrowShape
        {
            Id = ShapeId.New( ),
            Placement = new( new( 300, 250 ), 0 ),
            Style = session.Tools.StyleFor( Tool.Arrow ),
            End = new( 150, 50 ),
            ArrowStyle = ArrowStyle.Curved,
            Bend = .25f
        };

        session = session with
        {
            Document = session.Document with
            {
                Scenes =
                [
                    session.Document.Active with
                    {
                        Shapes =
                        [
                            gesture == "bend"
                                ? arrow
                                : new RectangleShape
                                {
                                    Id = ShapeId.New( ),
                                    Placement = arrow.Placement,
                                    Style = arrow.Style with { Fill = new Rgba( 200, 20, 80 ) },
                                    Size = new( 100, 60 )
                                }
                        ]
                    }
                ]
            }
        };

        return Scenario.Start( new( ) { Pdf = new( ) { PageSize = PdfPageSize.A4, Fit = PdfFit.FitContentToPage, Labels = true } }, session: session,
            size: new( 1280, 800 ) );
    }
}
