using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class ActivityTests
{
    [Fact]
    public void JobsKeepTheirOutcomeProgressAndUnreadUntilThePanelOpens( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) )
            .Press( 500, 300 ).Move( 600, 400 ).Release( )
            .Command( CommandNames.SaveAllScenesPdf );
        var request = Assert.Single( s.Effects.OfType<SavePdf>( ) );
        var history = s.App.State.Operations.History;
        Assert.Equal( ActivityState.Running, history[0].State );
        Assert.Equal( "PDF · all boards", history[0].Name );
        s.App.Handle( new OperationProgress( 0, request.Operation, 3, 12 ) );
        Assert.Equal( 3, history[0].Done );
        Assert.Equal( 12, history[0].Total );
        s.App.Handle( new Completed( 0, request.Operation, OperationCompletion<OperationMessage>.Failed( "Export failed here" ) ) );
        Assert.Equal( ActivityState.Failed, history[0].State );
        Assert.Equal( "Export failed here", history[0].Reason );
        Assert.Equal( 1, history.UnreadCount );
        s.Command( CommandNames.ShowActivity );
        Assert.Equal( 0, history.UnreadCount );
        Assert.Contains( "Export failed here", s.DisplayText( ), StringComparison.Ordinal );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Kind: WidgetKinds.Hint, Label: var label } &&
            label.Contains( "Failed · now · page 3/12 · Export failed here", StringComparison.Ordinal ) );
        s.Key( TestKeys.Escape );
        Assert.DoesNotContain( "activity", s.Surfaces );
    }

    [Fact]
    public void ExpiredJobsKeepAReadableFailureReason( )
    {
        var s = Scenario.Start( ).Command( CommandNames.SaveCanvasPng );
        s.Advance( 120_000 );
        var entry = s.App.State.Operations.History[0];
        Assert.Equal( ActivityState.Failed, entry.State );
        Assert.Equal( "Operation timed out", entry.Reason );
    }

    [Fact]
    public void HistoryIsBoundedAndStaleProgressCannotChangeAnotherJob( )
    {
        var s = Scenario.Start( );
        var operations = s.App.State.Operations;
        var first = operations.Admit( OperationSlot.ColorCopy, UiText.English.Operations );
        operations.Cancel( OperationSlot.ColorCopy );
        for ( var index = 0; index < 22; index++ )
        {
            var next = operations.Admit( OperationSlot.ColorCopy, UiText.English.Operations );
            operations.Complete( next.Id, out _ );
        }

        s.App.Handle( new OperationProgress( 0, first.Id, 9, 10 ) );
        Assert.Equal( 20, operations.History.Count );
        Assert.All( Enumerable.Range( 0, 20 ), index => Assert.Equal( 0, operations.History[index].Total ) );
        Assert.Equal( ActivityState.Done, operations.History[0].State );
    }

    [Fact]
    public void ALongRunningJobStaysFindableWhileShorterJobsWrapTheHistory( )
    {
        var s = Scenario.Start( );
        var operations = s.App.State.Operations;
        var scan = operations.Admit( OperationSlot.TextRecognition, UiText.English.Operations );
        for ( var index = 0; index < 25; index++ )
        {
            var copied = operations.Admit( OperationSlot.ColorCopy, UiText.English.Operations );
            operations.Complete( copied.Id, out _ );
        }

        s.Send( new OperationProgress( 0, scan.Id, 2, 3 ) );
        Assert.Equal( 20, operations.History.Count );
        var entry = Assert.Single( Enumerable.Range( 0, 20 ).Select( index => operations.History[index] ), item => item.Id == scan.Id );
        Assert.Equal( ActivityState.Running, entry.State );
        Assert.Equal( 2, entry.Done );
    }

    [Fact]
    public void ASessionFailurePayloadKeepsTheSameReasonAsItsNotice( )
    {
        var s = Scenario.Start( );
        var operation = s.App.State.Operations.Admit( OperationSlot.SessionFile, UiText.English.Operations );
        s.Send( new Completed( 0, operation.Id,
            OperationCompletion.Of( new SessionFileResolved( null, false, false, "Session could not be saved" ) ) ) );
        var entry = s.App.State.Operations.History[0];
        Assert.Equal( ActivityState.Failed, entry.State );
        Assert.Equal( "Session could not be saved", entry.Reason );
        Assert.Equal( s.App.State.Notices.Text, entry.Reason );
    }

    [Fact]
    public void ACancelledChooserNoticeIsNotRecordedAsSuccessfulWork( )
    {
        var s = Scenario.Start( );
        var operation = s.App.State.Operations.Admit( OperationSlot.Configurator, UiText.English.Operations );
        s.Send( new Completed( 0, operation.Id, OperationCompletion<OperationMessage>.Noted( WorkerNoticeId.SettingsCanceled ) ) );
        Assert.Equal( ActivityState.Cancelled, s.App.State.Operations.History[0].State );
    }

    [Fact]
    public void ASavedJobsCopyPathButtonSurvivesItsToastAndRunsTheSameAction( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) ).Command( CommandNames.SaveCanvasPng );
        var request = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        s.App.Handle( new Completed( 0, request.Operation, OperationCompletion.Of( new OperationMessage( "Saved", SavedPath: "/tmp/activity.png" ) ) ) );
        s.Command( CommandNames.ShowActivity );
        var copy = s.App.Build( ).Single( node => node.Key.Owner == "activity:copy" );
        s.Press( copy.Bounds.Center.X, copy.Bounds.Center.Y ).Release( );
        Assert.Contains( s.Effects, effect => effect is ClipboardWrite write && write.Text == "/tmp/activity.png" );
    }

    [Fact]
    public void KeyboardRetryUsesCommandAvailabilityAndACompletionWhileOpenIsSeen( )
    {
        var s = Scenario.Start( size: new( 1280, 900 ) ).Command( CommandNames.SaveCanvasPng );
        var first = Assert.Single( s.Effects.OfType<ExportCanvas>( ) );
        s.Send( new Completed( 0, first.Operation, OperationCompletion<OperationMessage>.Failed( "Could not save" ) ) );
        s.Command( CommandNames.ShowActivity ).Key( TestKeys.Enter );
        Assert.Equal( 2, s.Effects.OfType<ExportCanvas>( ).Count( ) );
        var second = s.Effects.OfType<ExportCanvas>( ).Last( );
        s.Send( new Completed( 0, second.Operation, OperationCompletion.Of( new OperationMessage( "Saved" ) ) ) );
        Assert.Equal( 0, s.App.State.Operations.History.UnreadCount );
    }

    [Fact]
    public void ADirectBackgroundJobsRetryUsesTheExistingUpdateCommand( )
    {
        var s = Scenario.Start( );
        var operation = s.App.State.Operations.Admit( OperationSlot.UpdateCheck, UiText.English.Operations,
            retryCommand: CommandNames.CheckUpdates );
        s.App.State.Operations.Complete( operation.Id, out _, "Feed unavailable" );
        s.Command( CommandNames.ShowActivity ).Key( TestKeys.Enter );
        Assert.Single( s.Effects.OfType<CheckForUpdates>( ) );
    }

    [Fact]
    public void HidingPreservesLongJobsButRetiresCancelledWorkAndLateResults( )
    {
        var s = Scenario.Start( );
        var operations = s.App.State.Operations;
        var pdf = operations.Admit( OperationSlot.Export, UiText.English.Operations );
        var ocr = operations.Admit( OperationSlot.TextRecognition, UiText.English.Operations );
        var color = operations.Admit( OperationSlot.ColorCopy, UiText.English.Operations );
        s.App.Suspend( );
        Assert.True( operations.IsBusy( OperationSlot.Export ) );
        Assert.True( operations.IsBusy( OperationSlot.TextRecognition ) );
        Assert.False( operations.IsBusy( OperationSlot.ColorCopy ) );
        Assert.Equal( ActivityState.Cancelled, operations.History[0].State );
        s.Send( new Completed( 0, color.Id, OperationCompletion.Of( new OperationMessage( "late" ) ) ) );
        Assert.Equal( ActivityState.Cancelled, operations.History[0].State );
        s.Send( new Completed( 0, pdf.Id, OperationCompletion.Of( new OperationMessage( "Saved PDF" ) ) ) );
        s.Send( new Completed( 0, ocr.Id, OperationCompletion.Of( new TextRecognized( 4, false ) ) ) );
        Assert.False( operations.IsBusy( OperationSlot.TextRecognition ) );
        Assert.Equal( 3, operations.History.UnreadCount );
    }

    /// <summary>
    /// A job cancelled again while its worker stops, as when its progress chip's Cancel is pressed twice, keeps the row the first cancel
    /// left: once the panel has shown it, it stays read.
    /// </summary>
    [Fact]
    public void CancellingAJobAgainLeavesItsSeenRowRead( )
    {
        var s = Scenario.Start( );
        var operations = s.App.State.Operations;
        operations.Admit( OperationSlot.Export, UiText.English.Operations );
        operations.RequestCancel( OperationSlot.Export );
        s.Command( CommandNames.ShowActivity ).Key( TestKeys.Escape );

        operations.RequestCancel( OperationSlot.Export );

        Assert.Equal( ActivityState.Cancelled, operations.History[0].State );
        Assert.Equal( 0, operations.History.UnreadCount );
    }

    /// <summary>A job the user cancelled stays cancelled when its worker has not stopped by its deadline: the timeout is not its failure.</summary>
    [Fact]
    public void ACancelledJobStaysCancelledPastItsDeadline( )
    {
        var s = Scenario.Start( );
        var operations = s.App.State.Operations;
        operations.Admit( OperationSlot.Export, UiText.English.Operations );
        operations.RequestCancel( OperationSlot.Export );

        s.Advance( 120_000 );

        Assert.False( operations.IsBusy( OperationSlot.Export ) );
        Assert.Equal( (ActivityState.Cancelled, null), (operations.History[0].State, operations.History[0].Reason) );
    }
}
