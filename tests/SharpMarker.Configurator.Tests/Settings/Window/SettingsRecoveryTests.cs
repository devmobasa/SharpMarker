using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Domain;
using static SharpMarker.Configurator.Tests.SettingsProfile;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Settings that must close without asking, because the overlay that opened it ended or the session did, keeps what was unsaved in a draft and
/// offers it the next time it opens.
/// </summary>
public sealed class SettingsRecoveryTests
{
    [AvaloniaFact]
    public async Task UnsavedEditsComeBackAfterTheOwnerEndsAndTheDraftGoesWithTheSave( )
    {
        using var profile = new SettingsProfile( );
        var first = await profile.OpenAsync( );
        profile.EditThickness( 17 );
        profile.Styles.Update( library => library with { Palettes = library.Palettes.Add( new( "Drafted", [new Rgba( 1, 2, 3 )] ) ) } );
        var owner = new PickerOwner( );
        EditorApplication.KeepEditsOnExit( owner, first );

        await owner.BeforeExit!( );
        first.Close( );

        Assert.False( first.IsVisible );
        Assert.True( File.Exists( profile.DraftPath ) );
        Assert.NotEqual( 17, profile.SavedThickness );

        var second = await profile.OpenAsync( );
        Assert.NotEqual( 17, profile.Document.Config.Drawing.DefaultThickness );
        Assert.Equal( "Settings closed with unsaved changes last time. Restore them?", Text( second, EditorNames.SaveNotice ) );
        await PressAsync( second, EditorNames.RestoreDraft );

        Assert.Equal( 17, profile.Document.Config.Drawing.DefaultThickness );
        Assert.Equal( "Drafted", profile.Styles.Library.Palettes[^1].Name );
        Assert.Equal( "Unsaved changes", Text( second, EditorNames.SaveState ) );
        Assert.False( Shows( second, EditorNames.RestoreDraft ) );
        Assert.True( File.Exists( profile.DraftPath ), "A second interruption must still find the draft" );

        await PressAsync( second, EditorNames.Save );

        Assert.Equal( 17, profile.SavedThickness );
        Assert.False( File.Exists( profile.DraftPath ) );
    }

    [AvaloniaFact]
    public async Task ADraftOverAFileThatChangedSinceIsAConflictAndNotAnOrdinarySave( )
    {
        using var profile = new SettingsProfile( );
        var first = await profile.OpenAsync( );
        profile.EditThickness( 17 );
        await first.DrainSaveForOwnerExitAsync( );
        first.Close( );
        profile.WriteOutside( config => WithThickness( config, 9 ) );

        var second = await profile.OpenAsync( );
        await PressAsync( second, EditorNames.RestoreDraft );

        Assert.True( Shows( second, EditorNames.Conflict + EditorNames.ReplaceSuffix ) );
        Assert.Contains( "changed on disk", Text( second, EditorNames.SaveNotice )!, StringComparison.Ordinal );
        await PressAsync( second, EditorNames.Save );
        Assert.Equal( 9, profile.SavedThickness );

        await PressAsync( second, EditorNames.Conflict + EditorNames.ReplaceSuffix );
        Assert.Equal( 17, profile.SavedThickness );
        Assert.False( File.Exists( profile.DraftPath ) );
    }

    [AvaloniaFact]
    public async Task DiscardingTheOfferRemovesTheDraftAndLeavesTheSettings( )
    {
        using var profile = new SettingsProfile( );
        var first = await profile.OpenAsync( );
        profile.EditThickness( 17 );
        await first.DrainSaveForOwnerExitAsync( );
        first.Close( );

        var second = await profile.OpenAsync( );
        await PressAsync( second, EditorNames.DiscardDraft );

        Assert.False( File.Exists( profile.DraftPath ) );
        Assert.False( Shows( second, EditorNames.SaveNotice ) );
        Assert.False( profile.Document.Dirty );
    }

    [AvaloniaFact]
    public async Task ARestoredDraftGoesWhenItsEditsAreDiscarded( )
    {
        using var profile = new SettingsProfile( );
        var first = await profile.OpenAsync( );
        profile.EditThickness( 17 );
        await first.DrainSaveForOwnerExitAsync( );
        first.Close( );

        var second = await profile.OpenAsync( );
        await PressAsync( second, EditorNames.RestoreDraft );
        second.Close( );
        AboutWindowTests.Click( AboutWindowTests.Find<Button>( second, EditorNames.DiscardAndClose ) );

        Assert.False( second.IsVisible );
        Assert.False( File.Exists( profile.DraftPath ) );
    }

    [AvaloniaFact]
    public async Task AnOfferNobodyAnsweredWaitsForTheNextTimeAndNeverGoesOverOtherEdits( )
    {
        using var profile = new SettingsProfile( );
        var first = await profile.OpenAsync( );
        profile.EditThickness( 17 );
        await first.DrainSaveForOwnerExitAsync( );
        first.Close( );

        var second = await profile.OpenAsync( );
        profile.EditThickness( 5 );
        second.Rebuild( );
        Assert.False( AboutWindowTests.Find<Button>( second, EditorNames.RestoreDraft ).IsEnabled );
        await PressAsync( second, EditorNames.Save );
        second.Close( );

        Assert.False( second.IsVisible );
        Assert.Equal( 5, profile.SavedThickness );
        var third = await profile.OpenAsync( );
        Assert.True( Shows( third, EditorNames.RestoreDraft ) );
    }

    /// <summary>An exception from an async handler reaches the dispatcher; it must not end the window or lose what is unsaved.</summary>
    [AvaloniaFact]
    public async Task AFailureNoHandlerExpectedKeepsTheWindowAndADraftAndSaysSo( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( );
        EditorApplication.StayOpenOnFailure( window );
        profile.EditThickness( 17 );
        var failing = new Button( );
        failing.Click += async ( _, _ ) =>
        {
            await Task.Yield( );

            throw new InvalidOperationException( "The test fails this handler." );
        };

        AboutWindowTests.Click( failing );
        await Until( ( ) => File.Exists( profile.DraftPath ) );

        Assert.True( window.IsVisible );
        Assert.Equal( "Something went wrong. Save your changes, then open Settings again.", Text( window, EditorNames.SaveDetail ) );
        await PressAsync( window, EditorNames.Save );
        Assert.Equal( 17, profile.SavedThickness );
        Assert.False( Shows( window, EditorNames.SaveDetail ) );
        Assert.False( File.Exists( profile.DraftPath ) );
    }

    [AvaloniaFact]
    public async Task FailuresThatKeepComingEndTheWindowWithTheDraftWritten( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( );
        profile.EditThickness( 17 );
        var error = new InvalidOperationException( "The test repeats this failure." );

        var survived = 0;
        while ( window.Saving.SurviveFailure( error ) )
        {
            survived++;
        }

        Assert.Equal( 20, survived );
        Assert.True( File.Exists( profile.DraftPath ) );
        Assert.False( window.Saving.SurviveFailure( new OutOfMemoryException( ) ) );
    }

    [AvaloniaFact]
    public async Task ClosingWithNothingUnsavedLeavesNoDraft( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( );

        await window.DrainSaveForOwnerExitAsync( );
        window.Close( );

        Assert.False( File.Exists( profile.DraftPath ) );
    }

    [AvaloniaFact]
    public async Task ASignalWaitsForTheDraftThatTheUiThreadWrites( )
    {
        using var profile = new SettingsProfile( );
        var window = await profile.OpenAsync( );
        profile.EditThickness( 17 );

        await Task.Run( ( ) => ExitSignals.Finish( window.DrainSaveForOwnerExitAsync ), TestContext.Current.CancellationToken );

        Assert.True( File.Exists( profile.DraftPath ) );
    }
}
