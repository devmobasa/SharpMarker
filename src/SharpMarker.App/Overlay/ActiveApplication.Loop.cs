using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Services;

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    // The OS releases this lease on exit, after any writers that outlasted shutdown have been abandoned.
    private static DaemonInstance? _processProfile;

    internal static int Run( LaunchOptions options ) => Run( options, new AppPaths( ) );

    internal static int Run( LaunchOptions options, AppPaths paths, Func<ConfigurationStore, ConfigLoadResult, ActiveApplication>? create = null,
        Action? waiting = null, TimeSpan? stopReplyBudget = null, TextWriter? errors = null )
    {
        if ( options.Control is { } control )
        {
            return SendControl( options, paths, control, stopReplyBudget, errors ?? Console.Error );
        }

        var instance = AcquireProfile( options, paths.StateDirectory, waiting );
        if ( instance is null )
        {
            return 0;
        }

        return RunProfile( options, paths, instance, create );
    }

    private static int SendControl( LaunchOptions options, AppPaths paths, DaemonControl control, TimeSpan? stopReplyBudget, TextWriter errors )
    {
        try
        {
            if ( DaemonInstance.RequestControl( paths.StateDirectory, control, Program.Started, options.CommandName, stopReplyBudget ) )
            {
                return 0;
            }

            errors.WriteLine( "Wayscriber is not running." );
        }
        catch ( InvalidOperationException error ) when ( control == DaemonControl.Stop && error.InnerException is OperationCanceledException )
        {
            errors.WriteLine( WayscriberText.For( options.Language ).Caption( WayscriberCaption.ShutdownUnconfirmed ) );
        }

        return 1;
    }

    /// <summary>Takes ownership of the acquired profile before reading any settings.</summary>
    private static int RunProfile( LaunchOptions options, AppPaths paths, DaemonInstance instance,
        Func<ConfigurationStore, ConfigLoadResult, ActiveApplication>? create )
    {
        using var startup = new FailureGuard<DaemonInstance>( instance );
        var configStore = new ConfigurationStore( paths, options.Config );
        var loaded = configStore.Load( );
        SessionConfigPolicy.RefuseInvalidConfiguration( loaded );

        if ( options.Daemon && !loaded.Config.Daemon.Enabled )
        {
            throw new ArgumentException( "Daemon mode is disabled in config; enable it in the Configurator first." );
        }

        instance.BindActivation( options.Daemon );

        // Construction can queue profile writes before it finishes. Keep the lease even if that startup fails.
        _processProfile = instance;
        startup.Keep( );

        return RunOwned( options, paths, configStore, loaded, _processProfile, create );
    }

    private static DaemonInstance? AcquireProfile( LaunchOptions options, string stateDirectory, Action? waiting )
    {
        if ( !options.HasRuntimeOverrides && options.Language is null )
        {
            return DaemonInstance.AcquireLeaseOrActivate( stateDirectory, options.Active, waiting );
        }

        var instance = DaemonInstance.TryAcquireLease( stateDirectory );
        if ( instance is null )
        {
            throw new DaemonAlreadyRunningException( "Launch overrides cannot change a running instance; stop it before launching with overrides." );
        }

        return instance;
    }

    private static int RunOwned( LaunchOptions options, AppPaths paths, ConfigurationStore configStore, ConfigLoadResult loaded,
        DaemonInstance instance, Func<ConfigurationStore, ConfigLoadResult, ActiveApplication>? create )
    {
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
        var failed = false;
        try
        {
            var allocator = GlibcMallocTuning.FixMmapThreshold( );
            app = create is null ? new ActiveApplication( options, paths, configStore, loaded ) : create( configStore, loaded );

            app._logger.LogInformation( "Allocator tuning: {Outcome}.", allocator );

            return app.RunLoop( instance );
        }
        catch
        {
            failed = true;

            throw;
        }
        finally
        {
            try
            {
                try
                {
                    FinishOwnerCleanup( ( ) => instance.CloseActivation( ), failed, "Closing the activation endpoint" );
                }
                finally
                {
                    if ( app is not null )
                    {
                        FinishOwnerCleanup( app.Dispose, failed, "Disposing the application" );
                    }
                }
            }
            finally
            {
                AppDomain.CurrentDomain.UnhandledException -= unhandled;
                TaskScheduler.UnobservedTaskException -= unobserved;
            }
        }
    }

    private static void FinishOwnerCleanup( Action cleanup, bool preservingFailure, string operation )
    {
        try
        {
            cleanup( );
        }
        catch ( Exception error ) when ( preservingFailure )
        {
            try
            {
                Console.Error.WriteLine( $"{operation} failed: {error}" );
            }
            catch
            {
                // A failed error report must also leave the original exception intact.
            }
        }
    }

    internal void RegisterActivation( DaemonInstance instance )
    {
        instance.RegisterDispatch( RequestActivation, _time,
            diagnostics: request => _completions.Post( new CommandHistoryAsked( request ) ),
            refused: request => _completions.Post( new ActivationRequested( request, Rejected: true ) ) );
    }

    private Task<bool> RequestActivation( ControlRequest request, ControlDispatchDeadline deadline )
    {
        lock ( Showing.StopGate )
        {
            var stopped = Showing.Stopped;
            if ( request.Control == DaemonControl.Stop && !stopped )
            {
                return PostStop( request, deadline );
            }

            var queued = _completions.Post( new ActivationRequested( request ) );

            return Task.FromResult( queued && !stopped );
        }
    }

    private async Task<bool> PostStop( ControlRequest request, ControlDispatchDeadline deadline )
    {
        var decision = new ActivationDispatch( deadline );
        using var expiry = deadline.Token.Register( decision.Cancel );
        if ( !_completions.Post( new ActivationRequested( request, DispatchDecision: decision ) ) )
        {
            return false;
        }

        return await decision.Task
            .ConfigureAwait( false );
    }

    internal int RunLoop( DaemonInstance? instance = null )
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

            if ( instance is not null && !Showing.Stopped )
            {
                RegisterActivation( instance );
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
            Task? activationClosed = null;
            if ( instance is not null )
            {
                ShutdownStep( ( ) => activationClosed = instance.StopActivation( ) );
            }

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

                // A slow reply or error report must leave the final saves their full budget.
                ShutdownStep( ( ) => ShutdownWait.For( activationClosed, Remaining( ) ) );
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
