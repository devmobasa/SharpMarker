using System.Collections.Immutable;
using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using SharpMarker.App.Logging;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Platform.Wayland;
using SharpMarker.Rendering;
using SharpMarker.Services;
using SharpMarker.Services.Portals;
using LoggingLevel = Microsoft.Extensions.Logging.LogLevel;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    internal static int Run( LaunchOptions options )
    {
        var paths = new AppPaths( );
        if ( options.Control is { } control )
        {
            if ( DaemonInstance.RequestControl( paths.StateDirectory, control, Program.Started, options.CommandName ) )
            {
                return 0;
            }

            Console.Error.WriteLine( "Wayscriber is not running." );

            return 1;
        }

        var configStore = new ConfigurationStore( paths, options.Config );
        var loaded = configStore.Load( );
        SessionConfigPolicy.RefuseInvalidConfiguration( loaded );

        if ( options.Daemon && !loaded.Config.Daemon.Enabled )
        {
            throw new ArgumentException( "Daemon mode is disabled in config; enable it in the Configurator first." );
        }

        var allocator = GlibcMallocTuning.FixMmapThreshold( );
        ActiveApplication? app = null;
        UnhandledExceptionEventHandler unhandled = ( _, args ) =>
        {
            if ( app is null )
            {
                Console.Error.WriteLine( "Unhandled startup exception: " + args.ExceptionObject );
            }
            else
            {
                app._logger.LogCritical( args.ExceptionObject as Exception, "Unhandled application exception." );
            }
        };

        EventHandler<UnobservedTaskExceptionEventArgs> unobserved = ( _, args ) =>
        {
            if ( app is null )
            {
                Console.Error.WriteLine( "Unobserved startup worker exception: " + args.Exception );
            }
            else
            {
                app._logger.LogError( args.Exception, "Unobserved worker exception." );
            }
        };

        AppDomain.CurrentDomain.UnhandledException += unhandled;
        TaskScheduler.UnobservedTaskException += unobserved;
        try
        {
            using var instance = options.HasRuntimeOverrides || options.Language is not null
                ? DaemonInstance.TryAcquire( paths.StateDirectory, options.Daemon ) ??
                  throw new DaemonAlreadyRunningException( "Launch overrides cannot change a running instance; stop it before launching with overrides." )
                : DaemonInstance.AcquireOrActivate( paths.StateDirectory, options.Daemon, options.Active );

            if ( instance is null )
            {
                return 0;
            }

            app = new ActiveApplication( options, paths, configStore, loaded );
            instance.RegisterRequests( request => app._completions.Post( new ActivationRequested( request ) ),
                error => app._logger.LogWarning( error, "Activation request failed; listener retained." ),
                request => app._completions.Post( new CommandHistoryAsked( request ) ),
                request => app._completions.Post( new ActivationRequested( request, Rejected: true ) ) );

            app._logger.LogInformation( "Allocator tuning: {Outcome}.", allocator );

            return app.RunLoop( );
        }
        finally
        {
            try
            {
                app?.Dispose( );
            }
            finally
            {
                AppDomain.CurrentDomain.UnhandledException -= unhandled;
                TaskScheduler.UnobservedTaskException -= unobserved;
            }
        }
    }

    private int RunLoop( )
    {
        _performance.Ready( SharpMarker.Services.Diagnostics.DoctorReadings.ProcessAgeMs( ) );
        StartDiagnostics( );
        _ = Settings.ReadAppearanceAsync( );
        using var watcherStop = new CancellationTokenSource( );
        var watcher = new ConfigurationWatcher( _configStore );
        Settings.Watcher = watcher;
        var styleWatcher = new SharpMarker.Services.Styles.StyleLibraryWatcher( _paths.Styles, Settings.StyleStore.Load,
            read => _completions.Post( new StyleLibraryChanged( read ) ), Settings.StyleVersion );
        var watchTask = Task.Run( async ( ) =>
        {
            try
            {
                await foreach ( var changed in watcher.Reloads.ReadAllAsync( watcherStop.Token ) )
                {
                    _completions.Post( new ConfigChanged( changed ) );
                }
            }
            catch ( OperationCanceledException ) when ( watcherStop.IsCancellationRequested )
            {
            }
            catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
            {
                _logger.LogError( error, "Configuration watcher stopped." );
                _completions.Post( new StopRequested( Failed: true ) );
            }
        } );

        using var interrupt = PosixSignalRegistration.Create( PosixSignal.SIGINT, context =>
        {
            context.Cancel = true;
            _completions.Post( new StopRequested( ) );
        } );

        using var terminate = PosixSignalRegistration.Create( PosixSignal.SIGTERM, context =>
        {
            context.Cancel = true;
            _completions.Post( new StopRequested( ) );
        } );

        IDisposable? activation = null;
        Showing.Start( );
        try
        {
            Desktop.Start( );
            activation = _daemonMode
                ? DaemonSignals.RegisterActivation( Config.Daemon.ActivationSignal,
                    ( ) => _completions.Post( new ToggleRequested( _time.GetTimestamp( ) ) ) )
                : null;

            Showing.ShowAtStart( );

            foreach ( var issue in Loaded.Issues )
            {
                _logger.LogWarning( "Configuration issue: {Error} at {Key}.", issue.Error, issue.Key );
            }

            while ( !Showing.Stopped )
            {
                if ( watchTask.IsFaulted )
                {
                    watchTask
                        .GetAwaiter( )
                        .GetResult( );
                }

                if ( Settings.Work.IsFaulted )
                {
                    Settings.Work
                        .GetAwaiter( )
                        .GetResult( );
                }

                try
                {
                    StepOwner( );
                }
                catch ( Exception error ) when ( _daemonMode && error is (IOException or InvalidOperationException) )
                {
                    _logger.LogWarning( error, "Overlay transport failed; hiding the daemon." );
                    Showing.Hide( );
                }

                AfterOwnerStep( );
            }
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            _logger.LogError( error, "Overlay failed." );
            _finalFailed = true;
        }
        finally
        {
            var shutdownStarted = System.Diagnostics.Stopwatch.GetTimestamp( );

            TimeSpan Remaining( bool reserveSave = false ) => TimeSpan.FromTicks( Math.Max( 0,
                (TimeSpan.FromSeconds( reserveSave ? 10 : 30 ) - System.Diagnostics.Stopwatch.GetElapsedTime( shutdownStarted )).Ticks ) );

            // A loop that ended with an exception never stopped the showing: results its drains take must not show or open anything.
            ShutdownStep( Showing.Stop );
            ShutdownStep( Showing.UnmapForShutdown );
            ShutdownStep( Desktop.EndForShutdown );
            ShutdownStep( ( ) => activation?.Dispose( ) );
            try
            {
                ShutdownStep( ( ) =>
                {
                    Settings.Watcher = null;
                    watcherStop.Cancel( );
                    ShutdownWait.For( styleWatcher
                        .DisposeAsync( )
                        .AsTask( ), Remaining( reserveSave: true ) );

                    Sessions.Recoveries.Close( );
                    ShutdownWait.For( Sessions.Recoveries.Work, Remaining( reserveSave: true ) );
                    ShutdownWait.For( _onboardingWork, Remaining( reserveSave: true ) );
                    ShutdownWait.For( Capture.WindowWork, Remaining( reserveSave: true ) );
                    ShutdownWait.For( watcher
                        .DisposeAsync( )
                        .AsTask( ), Remaining( reserveSave: true ) );

                    ShutdownWait.For( watchTask, Remaining( reserveSave: true ) );
                } );

                ShutdownStep( ( ) => _workers.Finish( Remaining( reserveSave: true ) ) );
                ShutdownStep( ( ) => ShutdownWait.For( Capture.EndRecordingForShutdownAsync( ), Remaining( reserveSave: true ) ) );
                ShutdownStep( ( ) => Capture.FinishFrozenPngs( Remaining( reserveSave: true ) ) );
                ShutdownStep( ( ) => _completions.Drain( Handle ) );
                ShutdownStep( ( ) =>
                {
                    foreach ( var effect in _controller.PrepareShutdown( )
                                 .Effects )
                    {
                        Effects( effect );
                    }

                    if ( Showing.HasActivated )
                    {
                        Sessions.Observe( );
                    }
                } );

                ShutdownStep( ( ) =>
                {
                    if ( Sessions.Finish( Remaining( ) ) )
                    {
                        _finalFailed = true;
                    }
                } );

                ShutdownStep( ( ) => ShutdownWait.For( Settings.Work, Remaining( ) ) );
                ShutdownStep( ( ) => _completions.Drain( Handle ) );
            }
            finally
            {
                Showing.DisposeOverlay( );
            }
        }

        return _finalFailed || Showing.Failed || Sessions.SaveFailed || Showing.Overlay?.Failed == true ? 1 : 0;
    }

    /// <summary>The earliest time a participant has work again; null when none has any.</summary>
    private TimeSpan? NextParticipantDelay( )
    {
        TimeSpan? delay = null;
        foreach ( var participant in _participants )
        {
            delay = Earlier( delay, participant.NextDelay( ) );
        }

        return delay;
    }

    /// <summary>The earlier of two waits, where null waits for nothing.</summary>
    private static TimeSpan? Earlier( TimeSpan? delay, TimeSpan? other )
    {
        if ( other is not { } due )
        {
            return delay;
        }

        return delay is { } earlier && earlier < due ? earlier : due;
    }

    /// <summary>The owner's result handler, made once rather than for every step that hands it to the loop.</summary>
    private Action<OwnerResult> OwnerHandler => _ownerHandler ??= Handle;

    private Action<OwnerResult>? _ownerHandler;

    private void StepOwner( )
    {
        var saveDelay = NextParticipantDelay( );
        if ( Overlay is not { } overlay )
        {
            _completions.Wait( saveDelay );
            DrainHidden( );

            return;
        }

        if ( Content.Decodes.RetryAt is { } due )
        {
            var now = _time.GetTimestamp( );
            var retryDelay = due <= now ? TimeSpan.Zero : _time.GetElapsedTime( now, due );
            saveDelay = saveDelay is { } save && save < retryDelay ? save : retryDelay;
        }

        overlay.Step( _completions, OwnerHandler, saveDelay );
        Showing.OverlayStepped( );
    }

    /// <summary>
    /// Takes the results that arrived while no overlay shows. A handler that fails is logged and its result dropped, as the overlay's step
    /// does while it shows, so one failure does not end a hidden daemon.
    /// </summary>
    private void DrainHidden( )
    {
        try
        {
            _completions.Drain( OwnerHandler );
        }
        catch ( AggregateException error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            _logger.LogError( error, "Owner handler failed while hidden; its result was dropped." );
        }
    }

    /// <summary>
    /// After each step: the image decodes are scheduled, an overlay that has activated owns the session, and the participants follow, the showing
    /// lifecycle first with the pending show or hide.
    /// </summary>
    private void AfterOwnerStep( )
    {
        Content.Decodes.ScheduleObjects( );
        Content.Decodes.ScheduleBackground( );
        PumpDiagnostics( );
        if ( Showing.TryApplyActivation( ) )
        {
            Sessions.Observe( );
        }
        else
        {
            Sessions.CheckPendingAssets( );
        }

        foreach ( var participant in _participants )
        {
            participant.AfterStep( );
        }
    }

    private void ShutdownStep( Action step )
    {
        try
        {
            step( );
        }
        catch ( Exception error ) when ( !FailurePolicy.IsOutOfMemory( error ) )
        {
            _finalFailed = true;
            _logger.LogError( error, "Shutdown operation failed; remaining cleanup and final save will still be attempted." );
        }
    }
}
