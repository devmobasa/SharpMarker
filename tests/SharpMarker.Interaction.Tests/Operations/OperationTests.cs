using SharpMarker.Domain;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class OperationTests
{
    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void BackgroundDecodeCannotInstallAReplacedOrSuspendedGeneration( bool suspend )
    {
        var scenario = Scenario.Start( );
        var first = new AssetId( new string( 'a', 64 ) );
        var second = new AssetId( new string( 'b', 64 ) );
        var original = Assert.Single( scenario
            .App.DecodeBackground( first )
            .Effects.OfType<DecodeBackgroundImage>( ) );

        var next = scenario.App.DecodeBackground( second );
        Assert.Contains( next.Effects, effect => effect is CancelOperation cancel && cancel.Operation == original.Operation );
        var current = Assert.Single( next.Effects.OfType<DecodeBackgroundImage>( ) );
        var late = scenario.App.Handle( new Completed( 0, original.Operation,
            OperationCompletion.Of<BackgroundDecodeResult>( new BackgroundDecoded( first, new( 1, 1, new byte[4] ) ) ) ) );

        Assert.DoesNotContain( late.Effects, effect => effect is InstallBackgroundPixels );
        Assert.Single( late.Effects.OfType<ReleaseOperationResult>( ) );
        if ( suspend )
        {
            scenario.App.Suspend( );
        }

        var result = scenario.App.Handle( new Completed( 0, current.Operation,
            OperationCompletion.Of<BackgroundDecodeResult>( new BackgroundDecoded( second, new( 1, 1, new byte[4] ) ) ) ) );

        Assert.Equal( suspend ? 0 : 1, result
            .Effects.OfType<InstallBackgroundPixels>( )
            .Count( ) );
    }

    [Fact]
    public void RefuseSlotDoesNotCancelLiveWorkAndCompletionRetiresExactlyOnce( )
    {
        var operations = new OperationPolicy( new InteractionClock( new ManualTimeProvider( ) ) );
        var first = operations.Admit( OperationSlot.Export, UiText.English.Operations );
        var refused = operations.Admit( OperationSlot.Export, UiText.English.Operations );
        Assert.True( first.Accepted );
        Assert.False( refused.Accepted );
        Assert.Empty( refused.Canceled );
        Assert.Equal( "Finish the current operation first", refused.Refusal );
        Assert.True( operations.Complete( first.Id, out var slot ) );
        Assert.Equal( OperationSlot.Export, slot );
        Assert.False( operations.Complete( first.Id, out _ ) );
        Assert.True( operations.Admit( OperationSlot.Export, UiText.English.Operations )
            .Accepted );
    }

    [Fact]
    public void ReplacingSlotRejectsStaleCompletionsAndDeadlinesComeFromTheTable( )
    {
        var time = new ManualTimeProvider( );
        var operations = new OperationPolicy( new InteractionClock( time ) );
        var old = operations.Admit( OperationSlot.ZoomFreeze, UiText.English.Operations );
        var current = operations.Admit( OperationSlot.ZoomFreeze, UiText.English.Operations );
        Assert.Equal( new[] { old.Id }, current.Canceled );
        Assert.False( operations.Complete( old.Id, out _ ) );

        var decode = operations.Admit( OperationSlot.ObjectDecode, UiText.English.Operations );
        var start = time.GetTimestamp( );
        Assert.Equal( start + time.TimestampFrequency * 4, operations.NextDeadline );
        Assert.Empty( operations.Expire( start + time.TimestampFrequency * 4 - 1 ) );
        Assert.Equal( new[] { current.Id }, operations.Expire( start + time.TimestampFrequency * 4 ) );
        Assert.Equal( new[] { decode.Id }, operations.Expire( start + time.TimestampFrequency * 12 ) );
        Assert.False( operations.Complete( decode.Id, out _ ) );
        Assert.False( operations.Complete( current.Id, out _ ) );
    }

    [Fact]
    public void AChoosingRequestWaitsWithoutADeadlineOnlyWhereTheTableSaysSo( )
    {
        var time = new ManualTimeProvider( );
        var operations = new OperationPolicy( new InteractionClock( time ) );
        operations.Admit( OperationSlot.Import, UiText.English.Operations, true );
        Assert.Equal( long.MaxValue, operations.NextDeadline );

        operations.CancelAll( );
        operations.Admit( OperationSlot.Capture, UiText.English.Operations, true );
        Assert.Equal( time.GetTimestamp( ) + time.TimestampFrequency * 30, operations.NextDeadline );
    }

    /// <summary>
    /// Hiding keeps a session-file operation until its worker answers, without a deadline: one the user cancelled stays cancelled, so its late
    /// result is rejected, and one that was not still completes.
    /// </summary>
    [Theory]
    [InlineData( true )]
    [InlineData( false )]
    public void HidingKeepsACancelledOperationCancelled( bool cancelled )
    {
        var operations = new OperationPolicy( new InteractionClock( new ManualTimeProvider( ) ) );
        var file = operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        if ( cancelled )
        {
            operations.RequestCancel( OperationSlot.SessionFile );
        }

        operations.CancelAll( OperationSlot.SessionFile, background: true );

        Assert.Equal( long.MaxValue, operations.NextDeadline );
        Assert.Equal( !cancelled, operations.Complete( file.Id, out _ ) );
    }

    /// <summary>
    /// An export a hide keeps still owns its outcome, so nothing expires it, but past its own time limit it holds nothing: a hung export
    /// cannot keep the overlay from showing again. Until then it holds the overlay, and its worker's answer is taken whenever it comes.
    /// </summary>
    [Fact]
    public void AnOperationKeptToFinishHiddenHoldsNothingPastItsOwnTimeLimit( )
    {
        var time = new ManualTimeProvider( );
        var operations = new OperationPolicy( new InteractionClock( time ) );
        var export = operations.Admit( OperationSlot.Export, UiText.English.Operations );
        operations.CancelAll( background: true );

        Assert.True( operations.IsHeld( OperationHold.Overlay ) );

        time.Advance( TimeSpan.FromSeconds( 30 ) );

        Assert.False( operations.IsHeld( OperationHold.Overlay ) );
        Assert.False( operations.IsBlocked( OperationSlot.Capture ) );
        Assert.Empty( operations.Expire( time.GetTimestamp( ) ) );
        Assert.True( operations.Complete( export.Id, out _ ) );
    }

    /// <summary>A session-file operation a hide keeps holds the overlay until its worker answers, however long that takes.</summary>
    [Fact]
    public void ASessionFileOperationKeptByAHideHoldsTheOverlayUntilItAnswers( )
    {
        var time = new ManualTimeProvider( );
        var operations = new OperationPolicy( new InteractionClock( time ) );
        operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        operations.CancelAll( OperationSlot.SessionFile, background: true );

        time.Advance( TimeSpan.FromSeconds( 40 ) );

        Assert.True( operations.IsHeld( OperationHold.Overlay ) );
    }

    /// <summary>A hide that lets operations finish hidden keeps the exports, the recording's save, text recognition and the update check.</summary>
    [Theory]
    [MemberData( nameof( Slots ) )]
    public void AHideKeepsOnlyTheSlotsThatFinishHidden( OperationSlot slot )
    {
        var operations = new OperationPolicy( new InteractionClock( new ManualTimeProvider( ) ) );
        operations.Admit( slot, UiText.English.Operations );

        operations.CancelAll( background: true );

        Assert.Equal( FinishesHidden( slot ), operations.IsBusy( slot ) );
    }

    public static TheoryData<OperationSlot> Slots => [.. Enum.GetValues<OperationSlot>( )];

    private static bool FinishesHidden( OperationSlot slot ) => slot is OperationSlot.Export or OperationSlot.ReplayExport or OperationSlot.RecordingFinish
        or OperationSlot.TextRecognition or OperationSlot.UpdateCheck;

    [Fact]
    public void TheTableHasOneRowPerSlotInSlotOrderWithUniqueNames( )
    {
        Assert.Equal( Enum.GetValues<OperationSlot>( ), OperationSpecs.All.Select( spec => spec.Slot ) );
        Assert.Equal( OperationSpecs.All.Length, OperationSpecs
            .All.Select( spec => spec.Name )
            .Distinct( )
            .Count( ) );
    }

    [Fact]
    public void ExclusionsFollowFromWhatEachSlotHoldsAndNeeds( )
    {
        OperationSlot[] document = [OperationSlot.Capture, OperationSlot.Export, OperationSlot.Review, OperationSlot.Import, OperationSlot.PdfImport];
        OperationSlot[] overlay =
            [.. document, OperationSlot.SessionFile, OperationSlot.Configurator, OperationSlot.About, OperationSlot.TrayLink, OperationSlot.RecordingStart];

        foreach ( var slot in Enum.GetValues<OperationSlot>( ) )
        {
            OperationSlot[] expected = slot switch
            {
                OperationSlot.Capture or OperationSlot.Export or OperationSlot.Review or OperationSlot.Import or OperationSlot.PdfImport
                    or OperationSlot.ShapeClipboard => document,
                OperationSlot.SessionFile or OperationSlot.Configurator or OperationSlot.About or OperationSlot.TrayLink
                    or OperationSlot.RecordingStart => overlay,
                _ => []
            };

            Assert.Equal( expected.Order( ), OperationSpecs
                .Excludes( slot )
                .Order( ) );
        }
    }

    [Theory]
    [InlineData( OperationSlot.Capture, false, false )]
    [InlineData( OperationSlot.Capture, true, true )]
    [InlineData( OperationSlot.Import, true, true )]
    [InlineData( OperationSlot.ShapeClipboard, true, true )]
    [InlineData( OperationSlot.SessionFile, false, false )]
    [InlineData( OperationSlot.Configurator, false, true )]
    [InlineData( OperationSlot.About, false, true )]
    [InlineData( OperationSlot.TrayLink, false, true )]
    [InlineData( OperationSlot.Export, true, false )]
    [InlineData( OperationSlot.ColorSample, true, false )]
    public void TheTableDecidesWhetherAnAcquisitionUnmapsTheOverlay( OperationSlot slot, bool choosing, bool unmaps )
    {
        var operations = new OperationPolicy( new InteractionClock( new ManualTimeProvider( ) ) );
        var admission = operations.Admit( slot, UiText.English.Operations, choosing );

        Assert.Equal( unmaps, operations.Unmaps( admission.Id, choosing ) );
        Assert.False( operations.Unmaps( new OperationId( 999 ), choosing: true ) );
    }
}
