using Avalonia.Controls;
using Avalonia.Rendering.Composition;
using SharpMarker.Config;
using SharpMarker.Diagnostics;
using SharpMarker.Interaction;

namespace SharpMarker.DesktopPreview;

/// <summary>A short-lived ordinary window for smtool's native startup checks. It owns no preferences, recovery files or hotkey.</summary>
internal sealed class PreviewStartupProbe : IDisposable
{
    private readonly PreviewSession _session = new( ) { PdfImporter = new( MacPdfDocument.Open ) };

    private readonly PreviewCanvas _canvas;

    private readonly Action<int> _stop;

    private bool _finishing;

    private bool _initialized;

    private readonly PreviewSmokeScenario? _smoke;

    internal PreviewStartupProbe( Action<int> stop, PreviewSmokeOptions? smoke = null )
    {
        _stop = stop;
        if ( smoke is not null )
        {
            _smoke = new( smoke, item => Console.WriteLine( MacSmokeProtocol.Encode( item ) ), _session );
        }

        _canvas = new( _session );
        Window = new Window
        {
            Title = $"{BuildInfo.ProductName} startup check",
            Width = PreviewSizes.Width,
            Height = PreviewSizes.Height,
            Content = _canvas,
            ShowActivated = false,
            ShowInTaskbar = false
        };
        Window.Opened += ( _, _ ) => Initialize( );
        Window.Resized += ( _, _ ) => _canvas.RequestFrame( );
        _canvas.FramePresented += async _ => await FinishAsync( );
    }

    internal Window Window { get; }

    public void Dispose( )
    {
        _canvas.Pause( );
        _canvas.Dispose( );
    }

    private void Initialize( )
    {
        if ( _initialized )
        {
            return;
        }

        _initialized = true;
        if ( _smoke is null )
        {
            _session.AddTestScene( );
            AddText( );
        }

        _canvas.Resume( );
    }

    private async Task FinishAsync( )
    {
        if ( _finishing )
        {
            return;
        }

        _finishing = true;
        try
        {
            await WaitForCompositionAsync( );
            await _canvas.BackendRendered.WaitAsync( TimeSpan.FromSeconds( RenderTimeoutSeconds ) );
            if ( _smoke is not null )
            {
                Console.WriteLine( MacPreviewProtocol.StartupReady );
                await _smoke.RunAsync( );
                if ( _smoke.Passed && _smoke.Phase == MacSmokeProtocol.Checkpoint )
                {
                    // The tool kills this exact child after the durable checkpoint event, without orderly shutdown.
                    await new TaskCompletionSource( ).Task;
                }

                await _smoke.DisposeAsync( );
                _stop( _smoke.Passed ? 0 : 1 );
            }
            else
            {
                await ExerciseWindowLifecycleAsync( );
                Console.WriteLine( MacPreviewProtocol.StartupReady );
                _stop( 0 );
            }
        }
        catch ( Exception error ) when ( error is not OutOfMemoryException )
        {
            Console.Error.WriteLine( error );
            _stop( 1 );
        }
    }

    private void AddText( )
    {
        _session.Execute( CommandNames.EnterTextMode );
        _session.Handle( new PointerButton( _session.Now, new( 160, 400 ), MouseButton.Left, true, Modifiers.None ) );
        _session.Handle( new PointerButton( _session.Now, new( 160, 400 ), MouseButton.Left, false, Modifiers.None ) );
        _session.Handle( new TextCommit( _session.Now, "Text annotation · é", 0, 0 ) );
        _session.Handle( new KeyEvent( _session.Now, KeyCode.Enter, "", true, false, Modifiers.None ) );
    }

    private async Task ExerciseWindowLifecycleAsync( )
    {
        var document = _session.Snapshot.Document;
        var history = _session.Snapshot.Histories;
        for ( var cycle = 1; cycle <= LifecycleCycles; cycle++ )
        {
            _canvas.Pause( );
            Window.Hide( );
            Window.Width = PreviewSizes.Width + cycle * ResizeStep;
            Window.Height = PreviewSizes.Height + cycle * ResizeStep;
            await RenderReopenedWindowAsync( );
            await WaitForCompositionAsync( );
            if ( !ReferenceEquals( document, _session.Snapshot.Document ) || !ReferenceEquals( history, _session.Snapshot.Histories ) )
            {
                throw new InvalidOperationException( "Window lifecycle changed the drawing or its history." );
            }
        }

        Console.WriteLine( $"Native lifecycle: {LifecycleCycles} hide/show/resize cycles rendered; text and history retained." );
    }

    private async Task RenderReopenedWindowAsync( )
    {
        var presented = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        _canvas.FramePresented += Presented;
        try
        {
            Window.Show( );
            _canvas.Resume( );
            await presented.Task.WaitAsync( TimeSpan.FromSeconds( RenderTimeoutSeconds ) );
        }
        finally
        {
            _canvas.FramePresented -= Presented;
        }

        void Presented( PreviewFrameMetrics metrics ) => presented.TrySetResult( );
    }

    private async Task WaitForCompositionAsync( )
    {
        var visual = ElementComposition.GetElementVisual( _canvas );
        if ( visual is null )
        {
            throw new InvalidOperationException( "The startup canvas has no composition visual." );
        }

        var frame = visual.Compositor.RequestCompositionBatchCommitAsync( );
        await frame.Rendered.WaitAsync( TimeSpan.FromSeconds( RenderTimeoutSeconds ) );
    }

    private const int RenderTimeoutSeconds = 10;

    private const int LifecycleCycles = 3;

    private const int ResizeStep = 20;
}
