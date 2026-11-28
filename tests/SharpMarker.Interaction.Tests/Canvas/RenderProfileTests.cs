using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class RenderProfileTests
{
    private const int AllocationIterations = 10_000;

    private static AppConfig Configured( ) => new( )
    {
        RenderProfiles = new( )
        {
            Profiles =
            [
                new( ) { Id = "ocean", Name = "Ocean", Mappings = [new( ) { From = "#FF0000", To = "#0000FF" }] },
                new( ) { Id = "night", Name = "Night" }
            ]
        }
    };

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CachedViewsAndMappingAllocateNothingEvenWhenCustomIsOff( bool normal )
    {
        var config = Configured( );
        var scenario = Scenario.Start( config with { RenderProfiles = config.RenderProfiles with { Active = "ocean" } } );
        var mapping = scenario.App.Colors.Mapping!;
        if ( normal )
        {
            scenario.Command( CommandNames.RenderProfileOff );
        }

        // Warm the same measurement bodies, including their loop transitions, before counting steady-state allocations.
        var cached = ReadViews( scenario.App );
        RemapPixels( mapping );
        var before = GC.GetAllocatedBytesForCurrentThread( );
        var view = ReadViews( scenario.App );
        var lookupBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        before = GC.GetAllocatedBytesForCurrentThread( );
        var mapped = RemapPixels( mapping );
        var mappingBytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        Assert.Same( cached, view );
        Assert.Equal( normal, view.Mapping is null );
        Assert.Equal( 0xff0000ffu, mapped );
        Assert.Equal( (0L, 0L), (lookupBytes, mappingBytes) );
    }

    [Fact]
    public void CommandsCycleBuiltInsThenCustomProfilesAndOffWithoutEditingTheSession( )
    {
        var scenario = Scenario.Start( Configured( ), size: new( 1280, 800 ) );
        var session = scenario.Session;
        foreach ( var expected in new[] { "print", "high-contrast", "ocean", "night", "normal" } )
        {
            scenario.Command( CommandNames.RenderProfileNext );
            Assert.Equal( expected, scenario.App.State.RenderProfileId );
        }

        foreach ( var expected in new[] { "night", "ocean", "high-contrast", "print", "normal" } )
        {
            scenario.Command( CommandNames.RenderProfilePrevious );
            Assert.Equal( expected, scenario.App.State.RenderProfileId );
        }

        scenario.Command( CommandNames.RenderProfilePrevious ).Command( CommandNames.RenderProfileOff );
        Assert.Equal( "normal", scenario.App.State.RenderProfileId );
        Assert.Same( session, scenario.Session );
    }

    [Fact]
    public void TheStatusNamesTheCustomProfileAndClickingItReturnsToNormal( )
    {
        var config = Configured( );
        var scenario = Scenario.Start( config with { RenderProfiles = config.RenderProfiles with { Active = "ocean" } }, size: new( 1280, 800 ) );
        var status = StatusLine( scenario );
        var part = status.Parts.Single( part => part.Segment.Action == StatusAction.Colors );
        Assert.Equal( "Ocean", part.Segment.Label );
        Assert.False( scenario.App.Widgets.IsChecked( CommandNames.ColorProfileNormal ) );

        scenario.Press( part.Hit.Center.X, part.Hit.Center.Y ).Release( );
        Assert.Equal( "normal", scenario.App.State.RenderProfileId );
    }

    [Theory]
    [InlineData( RenderProfileExport.Off, false, ColorProfile.Normal )]
    [InlineData( RenderProfileExport.Active, true, ColorProfile.Normal )]
    [InlineData( RenderProfileExport.Profile, false, ColorProfile.Print )]
    public void ExportsChooseIndependentlyOfTheCanvasSwitch( RenderProfileExport mode, bool custom, ColorProfile builtIn )
    {
        var config = Configured( );
        config = config with
        {
            RenderProfiles = config.RenderProfiles with { Active = "ocean", ApplyToCanvas = false, Export = mode, ExportProfile = "print" }
        };
        var scenario = Scenario.Start( config );
        Assert.False( scenario.App.Colors.ApplyToCanvas );
        Assert.Equal( custom, scenario.App.ExportColors.Mapping is not null );
        Assert.Equal( builtIn, scenario.App.ExportColors.Profile );
    }

    [Fact]
    public void ReloadKeepsRuntimeChoiceButAppliesMappingsAndRemovesMissingProfiles( )
    {
        var config = Configured( );
        var scenario = Scenario.Start( config );
        scenario.Command( CommandNames.RenderProfilePrevious );
        scenario.App.ApplyConfiguration( config with { Overlay = config.Overlay with { ShowStatusBar = false } } );
        Assert.Equal( "night", scenario.App.State.RenderProfileId );

        var active = config with { RenderProfiles = config.RenderProfiles with { Active = "ocean" } };
        scenario.App.ApplyConfiguration( active );
        var before = scenario.App.Colors;
        Assert.Equal( 0xff0000ffu, before.Mapping!.Remap( 0xffff0000u ) );

        var changed = active.RenderProfiles.Profiles[0] with { Mappings = [new( ) { From = "#FF0000", To = "#00FF00" }] };
        scenario.App.ApplyConfiguration( active with { RenderProfiles = active.RenderProfiles with { Profiles = [changed] } } );
        Assert.Equal( "ocean", scenario.App.State.RenderProfileId );
        Assert.Equal( 0xff00ff00u, scenario.App.Colors.Mapping!.Remap( 0xffff0000u ) );
        Assert.Equal( 0xff0000ffu, before.Mapping.Remap( 0xffff0000u ) );
        scenario.App.ApplyConfiguration( config with { RenderProfiles = new( ) } );
        Assert.Equal( "normal", scenario.App.State.RenderProfileId );
    }

    private static StatusVisual StatusLine( Scenario scenario ) => scenario
        .App.Build( )
        .Select( node => node.Payload )
        .OfType<StatusVisual>( )
        .Single( );

    private static InkColors ReadViews( InteractionController app )
    {
        var view = app.Colors;
        for ( var index = 1; index < AllocationIterations; index++ )
        {
            view = app.Colors;
        }

        return view;
    }

    private static uint RemapPixels( RenderColorProfile mapping )
    {
        uint mapped = 0;
        for ( var index = 0; index < AllocationIterations; index++ )
        {
            mapped = mapping.Remap( 0xffff0000u );
        }

        return mapped;
    }
}
