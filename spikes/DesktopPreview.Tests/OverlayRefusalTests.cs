using System.Runtime.ExceptionServices;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;

namespace SharpMarker.DesktopPreview.Tests;

public sealed class OverlayRefusalTests
{
    [AvaloniaTheory]
    [InlineData( Quitting, "Quit is in progress; ink stays hidden." )]
    [InlineData( Busy, "Finish the open file action or dialog first, then try again." )]
    [InlineData( Restoring, "Restoring the last drawing; try again in a moment." )]
    [InlineData( Capturing, "A capture or chooser is using the screen; try again when it ends." )]
    [InlineData( Asleep, "Ink stays hidden while the computer or its displays sleep or this session is inactive; try again after waking." )]
    public async Task DrawOrPassThroughThatMayNotShowInkTellsWhyInTheStatusLine( string reason, string expected )
    {
        foreach ( var drawing in new[] { true, false } )
        {
            var dialogs = new PendingDialogs( );
            using var host = new LifecycleTestHost( dialogs );
            var observations = 0;
            Exception? failure = null;

            // Profile application is inside recovery, even when every worker completes before its caller reaches await.
            if ( reason == Restoring )
            {
                host.Session.DrawingChanged += ObserveRefusal;
            }

            var pending = Refuse( host, reason );
            if ( reason != Restoring )
            {
                ObserveRefusal( );
            }

            dialogs.Decision.SetResult( UnsavedDecision.Cancel );
            dialogs.Saved.SetResult( null );
            await pending;
            Assert.Equal( 1, observations );
            if ( failure is not null )
            {
                ExceptionDispatchInfo.Throw( failure );
            }

            await host.Panel.CloseRecoveryAsync( );

            void ObserveRefusal( )
            {
                host.Session.DrawingChanged -= ObserveRefusal;
                observations++;

                // Recovery catches listener exceptions, so report the original assertion after it has finished and cleaned up.
                failure = Record.Exception( ( ) =>
                {
                    Choose( host.Panel, drawing );

                    Assert.Equal( expected, host.Panel.DisplayStatus );
                    Assert.False( host.Panel.IsInkVisible );
                } );
            }
        }
    }

    private static Task Refuse( LifecycleTestHost host, string reason )
    {
        switch ( reason )
        {
            case Quitting:
                host.Session.AddTestScene( );

                return host.Panel.RequestQuitAsync( );
            case Busy:
                return host.Panel.SaveDrawingAsync( );
            case Restoring:
                return host.Panel.InitializeRecoveryAsync( );
            case Capturing:
                host.Panel.SuppressAcquisition( );

                return Task.CompletedTask;
            default:
                host.Source.Send( PreviewLifecycleSignal.DisplaysSleep );
                EditingTestHost.Pump( );

                return Task.CompletedTask;
        }
    }

    private static void Choose( PreviewPanel panel, bool drawing )
    {
        if ( drawing )
        {
            panel.ToggleDrawing( );
        }
        else
        {
            panel.PassThrough( );
        }
    }

    private sealed class PendingDialogs : IPreviewDialogs
    {
        internal TaskCompletionSource<string?> Saved { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        internal TaskCompletionSource<UnsavedDecision> Decision { get; } = new( TaskCreationOptions.RunContinuationsAsynchronously );

        public Task<string?> OpenDrawingAsync( Window owner ) => Task.FromResult<string?>( null );

        public Task<string?> SaveFileAsync( Window owner, string title, string extension, string suggestedPath ) => Saved.Task;

        public Task<UnsavedDecision> ConfirmUnsavedAsync( Window owner ) => Decision.Task;
    }

    private const string Quitting = "quitting";

    private const string Busy = "busy";

    private const string Restoring = "restoring";

    private const string Capturing = "capturing";

    private const string Asleep = "asleep";
}
