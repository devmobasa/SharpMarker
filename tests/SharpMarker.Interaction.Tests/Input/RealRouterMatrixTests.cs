using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Tests;

public sealed partial class RealRouterMatrixTests
{
    public static TheoryData<string, string, string> Routes
    {
        get
        {
            var rows = new TheoryData<string, string, string>( );
            string[] names =
            [
                "canvas", TokenNames.Text, "properties", "toolbar", "toolbar-popup", TokenNames.Boards, "palette", "menu", "help",
                "picker", "eyedropper", "prompt", "import", "review", "review-ready", "export"
            ];

            foreach ( var name in names )
            {
                var owner = name == "review-ready" ? "review" : name;
                var pointer = name == "export" ? "canvas" : owner;
                rows.Add( name, "press", pointer );
                rows.Add( name, "release", pointer );
                rows.Add( name, "scroll", name == TokenNames.Text ? "canvas" : pointer );
                rows.Add( name, "motion", name is TokenNames.Text or "properties" or "toolbar" ? name + ",canvas" : pointer );
                rows.Add( name, "key", owner );
                rows.Add( name, "text", name is TokenNames.Text or TokenNames.Boards or "palette" or "help" or "picker" or "prompt" ? name : "" );
                var view = name is "canvas" or TokenNames.Text or "properties" or "toolbar" or "export" ? "canvas" : "";
                rows.Add( name, "view-start", view );
                rows.Add( name, "view-update", view );
                rows.Add( name, "view-end", view );
                rows.Add( name, "touch-tap", view );
            }

            return rows;
        }
    }

    [Theory]
    [MemberData( nameof( Routes ) )]
    public void RealSurfacesRouteEachInputFamily( string name, string family, string expected )
    {
        var s = Setup( name );
        var point = Point( s, name );
        var delivered = Observe( s );
        var before = s.Session;
        InputEvent input = family switch
        {
            "press" => new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ),
            "release" => new PointerButton( 0, point, MouseButton.Left, false, Modifiers.None ),
            "motion" => new PointerMoved( 0, point, PointerButtons.None, Modifiers.None ),
            "scroll" => new Scrolled( 0, point, ScrollAxis.Vertical, 1, ScrollSource.Wheel, Modifiers.None ),
            "key" => new KeyEvent( 0, name == "export" ? KeyCode.Escape : name is "palette" or "menu" ? KeyCode.Delete : KeyCode.ArrowDown, "", true, false,
                Modifiers.None ),
            "text" => new TextCommit( 0, "x", 0, 0 ),
            "view-start" => new ViewGestureStarted( 0, 1, new( "canvas" ), point, point, 1 ),
            "view-update" => new ViewGestureUpdated( 0, 1, new( "canvas" ), point, point, 1 ),
            "view-end" => new ViewGestureEnded( 0, 1, new( "canvas" ), ViewGestureEndReason.Lifted ),
            "touch-tap" => new TouchTap( 0, 2, 1, new( "canvas" ), point ),
            _ => throw new ArgumentOutOfRangeException( nameof( family ) )
        };

        if ( family == "release" && name != TokenNames.Text )
        {
            s.Send( new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None ) );
            delivered.Clear( );
        }

        var visibleBefore = s.App.Build( );
        var outcome = s.App.Handle( input );
        var visibleAfter = s.App.Build( );
        if ( !visibleBefore.SequenceEqual( visibleAfter ) )
        {
            Assert.True( outcome.Handled, $"{name}: {family} changed visible state without requesting a repaint." );
        }

        Assert.Equal( expected, string.Join( ",", delivered
            .Where( item => ReferenceEquals( item.Input, input ) )
            .Select( item => item.Name ) ) );

        if ( family == "key" && name is "palette" or "menu" )
        {
            Assert.Same( before, s.Session );
        }

        if ( family == "release" )
        {
            Assert.Null( s.App.Router.Captured );
        }
    }

    [Fact]
    public void TheBoardsPanelOverTextTakesItsTypingAndPresses( )
    {
        var s = Scenario
            .Start( )
            .Command( CommandNames.NewScene )
            .Command( CommandNames.PreviousScene )
            .Command( CommandNames.EnterTextMode )
            .Press( 500, 400 )
            .Release( )
            .Text( "draft" )
            .Command( CommandNames.ToggleSceneList );

        s.App.SettleVisualTransitions( );
        var point = Point( s, TokenNames.Boards );
        var delivered = Observe( s );
        var press = new PointerButton( 0, point, MouseButton.Left, true, Modifiers.None );
        s.Text( " more" );
        Assert.Contains( delivered, item => item is { Input: TextCommit, Name: TokenNames.Boards } );
        Assert.DoesNotContain( delivered, item => item is { Input: TextCommit, Name: TokenNames.Text } );
        s
            .Send( press )
            .Release( );

        Assert.Contains( delivered, item => ReferenceEquals( item.Input, press ) && item.Name == TokenNames.Boards );
        Assert.DoesNotContain( delivered, item => ReferenceEquals( item.Input, press ) && item.Name == TokenNames.Text );
    }

    [Fact]
    public void EscapeUnwindsRealLayersWithoutDeletingDrawings( )
    {
        // Properties and the boards panel are context surfaces, so opening Properties closes the panel first.
        var s = PanelScenario
            .Selected( )
            .Command( CommandNames.ZoomIn )
            .Command( CommandNames.ToggleSceneList )
            .Command( CommandNames.OpenSelectionProperties );

        Assert.DoesNotContain( TokenNames.Boards, s.Surfaces );
        s.App.OpenColorPicker( );
        s.App.BeginEyedropper( );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Eyedropper, s.Surfaces );
        Assert.Contains( TestSurfaceNames.Picker, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Picker, s.Surfaces );
        Assert.Contains( TestSurfaceNames.Properties, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( TestSurfaceNames.Properties, s.Surfaces );
        s.Key( TestKeys.Escape );
        Assert.Equal( 1, s.App.State.Viewport.Zoom );
        s.Key( TestKeys.Escape );
        Assert.Empty( s.App.State.Selection );
        s.Key( TestKeys.Escape );
        Assert.Equal( Tool.Pen, s.Session.Tools.CurrentTool );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
        s
            .Advance( 400 )
            .Key( TestKeys.Escape );

        Assert.Contains( s.Effects, effect => effect is Exit );
        Assert.Single( s.Scene.Shapes );
    }

    private static Scenario Setup( string name )
    {
        var s = PanelScenario.Selected( );
        switch ( name )
        {
            case "canvas":
            case "export":
                if ( name == "export" )
                {
                    s.Command( CommandNames.SaveCanvasPng );
                }

                break;
            case TokenNames.Text:
                s
                    .Command( CommandNames.EnterTextMode )
                    .Press( 500, 400 )
                    .Release( )
                    .Text( "draft" );

                break;
            case "toolbar-popup":
                s.App.OpenToolbarMenu( "overflow", new( 20, 20, 60, 60 ) );

                break;
            case "picker":
            case "eyedropper":
                s.App.OpenColorPicker( );
                if ( name == "eyedropper" )
                {
                    s.App.BeginEyedropper( );
                }

                break;
            case "prompt":
                s.Command( CommandNames.SaveStylePreset );

                break;
            case "import":
                s.Command( CommandNames.ImportImageScene );

                break;
            case "review":
            case "review-ready":
                s.Command( CommandNames.ReviewCanvasPng );
                if ( name == "review-ready" )
                {
                    var preparation = s
                        .Effects.OfType<StartReviewPreparation>( )
                        .Single( );

                    s.Send( new Completed( 0, preparation.Operation,
                        OperationCompletion.Of( new ReviewImage( new byte[] { 1 }, new byte[] { 2 }, 400, 300, new DiagnosticWorkerNotice( "Canvas" ) ) ) ) );
                }

                break;
            default:
                PanelScenario.Open( s, name );

                break;
        }

        s.App.SettleVisualTransitions( );

        return s;
    }

    private static Point2 Point( Scenario s, string name ) => name switch
    {
        "canvas" or TokenNames.Text or "export" => new( 500, 400 ),
        "import" or "review" or "review-ready" or "eyedropper" => new( 400, 300 ),
        "prompt" => s
            .App.Build( )
            .Single( node => node.Key.Owner == "preset-name" )
            .Bounds.Center,
        TokenNames.Boards => s
            .App.Build( )
            .Single( node => node.Key.Owner == "boards:header" )
            .Bounds.Center,
        "picker" => s
            .App.Build( )
            .Single( node => node.Key.Owner == "picker" )
            .Bounds.Center,
        "properties" => s
            .App.Build( )
            .Single( node => node.Key.Owner == "properties:width" )
            .Bounds.Center,
        _ => s
            .App.Build( )
            .First( node => node.Key.Owner.StartsWith( name + ":", StringComparison.Ordinal ) )
            .Bounds.Center
    };

    private static List<(string Name, InputEvent Input)> Observe( Scenario s )
    {
        var received = new List<(string, InputEvent)>( );
        var surfaces = s.App.State.Surfaces.Items.ToArray( );
        foreach ( var surface in surfaces )
        {
            s.App.State.Surfaces.Remove( surface.Id );
        }

        foreach ( var surface in surfaces )
        {
            s.App.State.Surfaces.Push( new ObservedSurface( surface, received ) );
        }

        return received;
    }

    // Delegates every policy and action to the actual production surface; only delivery is observed.
    private sealed class ObservedSurface( ISurface real, List<(string Name, InputEvent Input)> received ) : ISurface
    {
        public float CoordinateScale => real.CoordinateScale;

        public Vector2 Shift => real.Shift;

        public bool IsTransitioning => real.IsTransitioning;

        public void SettleMotion( ) => real.SettleMotion( );

        public SurfaceId Id => real.Id;

        public SurfaceTraits Traits => real.Traits;

        public int StackOrder => real.StackOrder;

        public int PointerOrder => real.PointerOrder;

        public long KeyboardFocusVersion => real.KeyboardFocusVersion;

        public bool WantsKeys => real.WantsKeys;

        public bool WantsKey( KeyEvent key ) => real.WantsKey( key );

        public bool AllowsShortcuts( KeyEvent key ) => real.AllowsShortcuts( key );

        public bool Contains( Point2 point ) => real.Contains( point );

        public Claim ClaimPointer( Point2 point, MouseButton? button ) => real.ClaimPointer( point, button );

        public Outcome Handle( InputEvent input )
        {
            received.Add( (Id.Value == "preset-name" ? "prompt" : Id.Value, input) );

            return real.Handle( input );
        }

        public void Build( DisplayListBuilder builder, LayoutContext layout ) => real.Build( builder, layout );

        public long? NextDeadline( long now ) => real.NextDeadline( now );
    }
}
