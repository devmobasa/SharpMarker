using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.TestSupport;
using static SharpMarker.Interaction.Tests.OnboardingTests;

namespace SharpMarker.Interaction.Tests;

public sealed class TourImportTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void OnlyAFoundLegacyConfigurationAddsTheImportStep( bool found )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        if ( found )
        {
            s.App.ConfigureTourImport( new( 2, 3, "wayscriber --import-wayscriber", "wayscriber --import-wayscriber --dry-run" ) );
        }

        s.App.ConfigureOnboarding( new( ) { Step = 5 } );

        Assert.Equal( found ? "Bring your Wayscriber 0.9 work" : "Wayscriber is ready", Card( s )!.Title );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheImportStepCanCopyACommandOrAnAgentRequest( bool askAgent )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureTourImport( new( 2, 3, "wayscriber --import-wayscriber", "wayscriber --import-wayscriber --dry-run" ) );
        s.App.ConfigureOnboarding( new( ) { Step = 5 } );
        var panel = Card( s )!.Panel;

        Click( s, askAgent ? TourCardLayout.LaterBox( panel ) : TourCardLayout.NextBox( panel ) );

        var write = Assert.Single( s.Effects.OfType<ClipboardWrite>( ) );
        Assert.Contains( "wayscriber --import-wayscriber", write.Text );
        Assert.Equal( askAgent, write.Text.Contains( "--dry-run", StringComparison.Ordinal ) );
        Assert.Equal( "Bring your Wayscriber 0.9 work", Card( s )!.Title );

        s.Complete( write, new OperationMessage( "Copied" ) );

        Assert.Equal( "Wayscriber is ready", Card( s )!.Title );
        Assert.True( Saved( s ).ImportAnswered );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void AFaultedOrBusyClipboardLeavesTheImportCardAvailable( bool busy )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureTourImport( new( 2, 3, "wayscriber --import-wayscriber", "wayscriber --import-wayscriber --dry-run" ) );
        s.App.ConfigureOnboarding( new( ) { Step = 5 } );
        if ( busy )
        {
            s.App.State.Operations.Admit( OperationSlot.ColorCopy, s.App.UiText.Operations );
        }

        Click( s, TourCardLayout.NextBox( Card( s )!.Panel ) );
        if ( !busy )
        {
            var write = Assert.Single( s.Effects.OfType<ClipboardWrite>( ) );
            s.Complete( write, write.Fail( "Clipboard is unavailable" ) );
        }

        Assert.Equal( "Bring your Wayscriber 0.9 work", Card( s )!.Title );
        Assert.DoesNotContain( s.Effects.OfType<SaveOnboarding>( ), save => save.Document.ImportAnswered );

        Click( s, TourCardLayout.SkipImportBox( Card( s )!.Panel ) );

        Assert.Equal( "Wayscriber is ready", Card( s )!.Title );
        Assert.True( Saved( s ).ImportAnswered );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void SkippingImportReachesTheReadyCardAndRemembersTheChoice( bool click )
    {
        var s = Scenario.Start( size: new( 1000, 700 ) );
        s.App.ConfigureTourImport( new( 2, 3, "wayscriber --import-wayscriber", "wayscriber --import-wayscriber --dry-run" ) );
        s.App.ConfigureOnboarding( new( ) { Step = 5 } );

        if ( click )
        {
            Click( s, TourCardLayout.SkipImportBox( Card( s )!.Panel ) );
        }
        else
        {
            s
                .Key( TestKeys.Space )
                .Key( TestKeys.Space, pressed: false );
        }

        Assert.Empty( s.Effects.OfType<ClipboardWrite>( ) );
        Assert.Equal( "Wayscriber is ready", Card( s )!.Title );
        Assert.True( Saved( s ).ImportAnswered );
    }
}
