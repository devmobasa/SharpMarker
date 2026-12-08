using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed partial class OnboardingTests
{
    /// <summary>A redaction's size is its strength: changing it for the tool or for a selected redaction is a size change.</summary>
    [Fact]
    public void ARedactionsStrengthIsItsSize( )
    {
        var s = Toured( );
        Draw( s );
        s
            .Key( TestKeys.CtrlZ )
            .Command( CommandNames.SetColorBlue )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.IncreaseThickness );

        Assert.Equal( "Menus where you point", Card( s )!.Title );

        var selected = Toured( );
        selected
            .Command( CommandNames.EnterRedactionMode )
            .Press( 300, 400 )
            .Move( 400, 480 )
            .Release( )
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.CtrlY )
            .Command( CommandNames.SetColorBlue )
            .Command( CommandNames.EnterSelectMode )
            .Press( 350, 440 )
            .Release( );

        Assert.Equal( "Colour and size", Card( selected )!.Title );
        var edit = selected.App.BeginStyleEdit( )!;
        edit.Preview( "strength", new PropertyValue.Number( 30 ) );
        edit.Commit( );
        Assert.Equal( 12, selected.App.State.Session.Tools.Redaction.Strength );
        Assert.Equal( "Menus where you point", Card( selected )!.Title );
    }

    /// <summary>A style preset applied to an object changes its colour and size, which the tour counts as it does any other.</summary>
    [Fact]
    public void AStylePresetAppliedToAnObjectIsAColourAndSizeChange( )
    {
        var s = Toured( );
        s
            .Command( CommandNames.EnterRectangleMode )
            .Press( 300, 400 )
            .Move( 400, 480 )
            .Release( )
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.CtrlY )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Assert.Equal( "Colour and size", Card( s )!.Title );
        var style = s.Scene.Shapes[0].Style;
        var preset = s.App.State.StyleLibrary.Presets.First( preset => preset.Style.Stroke != style.Stroke && preset.Style.Width != style.Width );

        s.Command( CommandNames.ApplyStylePreset, preset );

        Assert.Equal( "Menus where you point", Card( s )!.Title );
    }

    /// <summary>A redaction's strength changed by an edit that waits for a freeze counts once the freeze lands and the edit with it.</summary>
    [Fact]
    public void AStrengthEditThatWaitsForAFreezeIsASizeChange( )
    {
        // A blur drawn on the desktop freezes it; once the freeze ends, the blur waits for the next one.
        var s = Toured( );
        s
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.EnterRedactionMode )
            .Command( CommandNames.RedactionBlur )
            .Press( 200, 200 )
            .Move( 300, 260 )
            .Release( );

        s.Complete( s
            .Effects.OfType<CaptureBackground>( )
            .Last( ), new FrozenCaptured( s.Scene.Id, new( new( new string( 'b', 64 ) ), true ), new byte[] { 1 } ) );

        s
            .Key( TestKeys.CtrlZ )
            .Key( TestKeys.CtrlY )
            .Command( CommandNames.SetColorBlue )
            .Command( CommandNames.ReturnToTransparent )
            .Command( CommandNames.EnterSelectMode )
            .Press( 250, 230 )
            .Release( );

        var edit = s.App.BeginStyleEdit( )!;
        edit.Preview( "strength", new PropertyValue.Number( 30 ) );
        var capture = Assert.Single( edit
            .Commit( )
            .Effects.OfType<CaptureBackground>( ) );

        Assert.Equal( "Colour and size", Card( s )!.Title );

        s.Complete( capture, new FrozenCaptured( s.Scene.Id, new( new( new string( 'c', 64 ) ), true ), new byte[] { 1 } ) );

        Assert.Equal( 30, s
            .App.State.Kinds.For( s.Scene.Shapes[0] )
            .Properties( s.Scene.Shapes[0] )
            .Fields.Single( field => field.Id.Value == "strength" )
            .Value is PropertyValue.Number { Value: var strength }
            ? strength
            : 0 );

        Assert.Equal( "Menus where you point", Card( s )!.Title );
    }

    /// <summary>
    /// The text being typed given the colour and size it has, or a size previewed and then put back, is no change: neither goal is met.
    /// </summary>
    [Fact]
    public void AnUnchangedStyleOnTheTextBeingTypedMeetsNoGoal( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo"] } );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 500 )
            .Release( )
            .Text( "note" );

        var tools = s.App.State.Session.Tools;

        var colour = s.App.BeginStyleEdit( )!;
        colour.Preview( "stroke", new PropertyValue.Color( tools.StyleFor( Tool.Text )
            .Stroke ) );

        colour.Commit( );
        var size = s.App.BeginStyleEdit( )!;
        size.Preview( "fontSize", new PropertyValue.Number( 40 ) );
        size.Preview( "fontSize", new PropertyValue.Number( tools.Text.Size ) );
        size.Commit( );

        Assert.Equal( [false, false], Card( s )!.Tasks.Select( task => task.Done ) );
    }

    /// <summary>A callout's radius is its size.</summary>
    [Fact]
    public void ACalloutsRadiusIsItsSize( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo"] } );
        s
            .Command( CommandNames.EnterCalloutMode )
            .Press( 300, 500 )
            .Release( )
            .Key( TestKeys.Escape )
            .Command( CommandNames.EnterSelectMode )
            .Command( CommandNames.SelectAllObjects );

        Assert.Equal( [false, false], Card( s )!.Tasks.Select( task => task.Done ) );

        var edit = s.App.BeginStyleEdit( )!;
        Assert.True( edit.Preview( "radius", new PropertyValue.Number( 64 ) ) );
        edit.Commit( );

        Assert.Equal( [false, true], Card( s )!.Tasks.Select( task => task.Done ) );
    }

    /// <summary>
    /// A font-size key that brings the text being typed to the size the text tool has already changes the text, not the tool: it is a size
    /// change all the same.
    /// </summary>
    [Fact]
    public void AFontSizeKeyOnTheTextBeingTypedIsASizeChange( )
    {
        var s = Scenario.Start( size: Screen );
        var tools = s.App.State.Session.Tools;
        var step = MathF.Max( 0.5f, (tools.MaxThickness - tools.MinThickness) / 20 );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 500 )
            .Release( )
            .Text( "note" );

        var larger = s.App.BeginStyleEdit( )!;
        larger.Preview( "fontSize", new PropertyValue.Number( tools.Text.Size + step ) );
        larger.Commit( );
        s.App.ConfigureOnboarding( new( ) { Step = 1, Goals = ["Draw", "Undo"] } );

        s.Command( CommandNames.DecreaseFontSize );

        Assert.Equal( tools.Text.Size, s.App.State.Session.Tools.Text.Size );
        Assert.True( Card( s )!.Tasks[1].Done );
    }

    /// <summary>Progress made as the overlay stops, as the text being typed kept, is saved with it.</summary>
    [Fact]
    public void ProgressMadeAsTheOverlayStopsIsSaved( )
    {
        var s = Toured( );
        s
            .Command( CommandNames.EnterTextMode )
            .Press( 300, 500 )
            .Release( )
            .Text( "note" );

        var stopped = s.App.PrepareShutdown( );

        Assert.Contains( "Draw", stopped
            .Effects.OfType<SaveOnboarding>( )
            .Last( )
            .Document.Goals );
    }

    /// <summary>The palette's own key closing it is the key used: a tip waiting for that key is dropped.</summary>
    [Fact]
    public void ThePalettesOwnKeyClosingItDropsItsTip( )
    {
        var s = Coached( );
        for ( var run = 0; run < 3; run++ )
        {
            ContextSurfaceTests.RightClick( s, new( 300, 500 ) );
            var row = s
                .App.Build( )
                .First( node => node.Key.Owner == TestNodeNames.MenuRow && node.Payload is WidgetVisual { Label: "Open command palette…" } );

            s
                .Press( row.Bounds.Center.X, row.Bounds.Center.Y )
                .Release( );

            s.Key( run < 2 ? TestKeys.Escape : TestKeys.CtrlK );
        }

        Assert.DoesNotContain( TestSurfaceNames.Palette, s.Surfaces );
        Assert.Null( Tip( s ) );
    }

    private static Rect2 StatusPart( Scenario s, StatusAction action ) => (( StatusVisual ) s
            .App.Build( )
            .Single( node => node.Key.Owner == TestNodeNames.Status )
            .Payload).Parts.Single( part => part.Segment.Action == action ).Hit;

    internal static Scenario Toured( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) );

        return s;
    }

    private static Scenario Coached( )
    {
        var s = Scenario.Start( size: Screen );
        s.App.ConfigureOnboarding( new( ) { Tour = TourProgress.Completed } );

        return s;
    }

    /// <summary>Three runs of Undo from the toolbar, each with a stroke to undo.</summary>
    private static void Streak( Scenario s )
    {
        for ( var run = 0; run < 3; run++ )
        {
            Draw( s );
            Click( s, "toolbar:edit.undo" );
        }
    }

    internal static void Draw( Scenario s ) => s
        .Press( 300, 500 )
        .Move( 360, 540 )
        .Move( 420, 560 )
        .Release( );

    internal static TourCardVisual? Card( Scenario s ) => s
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<TourCardVisual>( )
        .SingleOrDefault( );

    private static string? Tip( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner == "shortcut-tip:label" )
        .Select( node => (( WidgetVisual ) node.Payload).Label )
        .SingleOrDefault( );

    internal static OnboardingDocument Saved( Scenario s ) => s
        .Effects.OfType<SaveOnboarding>( )
        .Last( ).Document;

    internal static void Click( Scenario s, Rect2 bounds ) => s
        .Press( bounds.Center.X, bounds.Center.Y )
        .Release( );

    internal static void Click( Scenario s, string owner )
    {
        var bounds = s
            .App.Build( )
            .Single( node => node.Key.Owner == owner ).Bounds;

        s
            .Press( bounds.Center.X, bounds.Center.Y )
            .Release( );
    }
}
