namespace SharpMarker.Config.Tests;

/// <summary>
/// <c>onboarding.json</c>: a new profile starts the tour, a profile used before the tour existed counts as toured, an unreadable file shows
/// neither the tour nor tips and stays in place, and what is saved reads back.
/// </summary>
public sealed class OnboardingStoreTests : IDisposable
{
    private readonly string _root = Directory.CreateTempSubdirectory( "sm-onboarding-" ).FullName;

    private string File => Path.Combine( _root, "state", "onboarding.json" );

    [Fact]
    public void ANewProfileStartsTheTourAndSavesThat( )
    {
        var loaded = new OnboardingStore( File ).Load( existingProfile: false );

        Assert.Equal( (TourProgress.Pending, 0, false), (loaded.Tour, loaded.Step, loaded.TipsAcknowledged) );

        // Saved at once, so a first run that leaves only a session behind still gets its tour next time.
        Assert.Equal( TourProgress.Pending, new OnboardingStore( File ).Load( existingProfile: true )
            .Tour );
    }

    /// <summary>A profile used before the tour existed is marked toured, and that is saved; tips still apply to it.</summary>
    [Fact]
    public void AnExistingProfileCountsAsTouredAndKeepsTips( )
    {
        var loaded = new OnboardingStore( File ).Load( existingProfile: true );

        Assert.Equal( (TourProgress.Completed, false), (loaded.Tour, loaded.TipsAcknowledged) );
        Assert.Equal( TourProgress.Completed, new OnboardingStore( File ).Load( existingProfile: false )
            .Tour );
    }

    [Fact]
    public void AnUnreadableFileShowsNeitherTheTourNorTipsAndStaysInPlace( )
    {
        Directory.CreateDirectory( Path.GetDirectoryName( File )! );
        System.IO.File.WriteAllText( File, """{"schemaVersion":1,"tour":"Pending","surprise":true}""" );

        var loaded = new OnboardingStore( File ).Load( existingProfile: false );

        Assert.Equal( OnboardingDocument.Seen, loaded );
        Assert.Contains( "surprise", System.IO.File.ReadAllText( File ), StringComparison.Ordinal );
    }

    [Fact]
    public void WhatIsSavedReadsBack( )
    {
        var store = new OnboardingStore( File );
        Assert.Equal( TourProgress.Pending, store.Load( existingProfile: false )
            .Tour );

        var saved = new OnboardingDocument
        {
            Step = 2,
            Goals = ["Draw", "Undo"],
            TipsShown = 1,
            BackgroundAnswered = true,
            BackgroundEnabled = true,
            Discovery = new( )
            {
                Sessions = 7,
                Learned = [DiscoveryTip.CanvasPopover],
                Counts = System.Collections.Immutable.ImmutableDictionary<DiscoveryTip, int>.Empty.Add( DiscoveryTip.Help, 2 )
            }
        };


        Assert.True( store.Save( saved )
            .Success );

        var loaded = new OnboardingStore( File ).Load( existingProfile: true );

        Assert.Equal( (TourProgress.Pending, 2, 1), (loaded.Tour, loaded.Step, loaded.TipsShown) );
        Assert.Equal( ["Draw", "Undo"], loaded.Goals );
        Assert.True( loaded.BackgroundAnswered );
        Assert.True( loaded.BackgroundEnabled );
        Assert.Equal( 7, loaded.Discovery.Sessions );
        Assert.Equal( 2, loaded.Discovery.Counts[DiscoveryTip.Help] );
        Assert.Equal( [DiscoveryTip.CanvasPopover], loaded.Discovery.Learned );
    }

    public void Dispose( ) => Directory.Delete( _root, recursive: true );
}
