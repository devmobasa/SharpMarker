using Avalonia;
using Avalonia.Controls;
using Avalonia.Headless;
using Wayscriber.Config.Storage;

namespace Wayscriber.Desktop.Tests;

internal sealed class DisplayTestHost : IDisposable
{
    internal PreviewTemporaryDirectory Profile { get; } = new( );

    internal DisplayTestHost( bool windowed = false, IPreviewDialogs? dialogs = null, FileOperations? files = null )
    {
        Panel = new( new PreviewPanelOptions( windowed ) { SettingsPath = Profile.File( "settings.json" ) }, ( ) => { }, Session,
            new PreviewPanelServices
            {
                Dialogs = dialogs,
                Displays = Displays,
                Composition = Composition,
                Time = Time,
                Files = files
            } );

        Panel.Show( );
    }

    internal PreviewSession Session { get; } = new( );

    internal string ProfileDirectory => Profile.Root;

    internal PreviewPanel Panel { get; }

    internal FakeDisplays Displays { get; } = new( );

    internal DeferredComposition Composition { get; } = new( );

    internal ReadinessTestTime Time { get; } = new( );

    internal void Draw( )
    {
        Panel.ToggleDrawing( );
        EditingTestHost.Pump( );
        Complete( );
    }

    internal void Complete( )
    {
        Assert.NotEmpty( Composition.Pending );
        while ( Composition.Pending.TryDequeue( out var frame ) )
        {
            frame.SetResult( );
            EditingTestHost.Pump( );
        }
    }

    public void Dispose( )
    {
        Panel.Dispose( );
        Panel.Close( );
        Profile.Dispose( );
    }

    internal static readonly PreviewDisplay BuiltIn = new( 10, "Built in", new( 0, 0, 960, 640 ), 1, 2, true, true );

    internal static readonly PreviewDisplay External = new( 20, "External", new( -800, -200, 800, 600 ), 1, 1 );
}

internal sealed class FakeDisplays : IPreviewDisplays
{
    public bool SupportsPreferredOutput { get; set; }

    public bool RequiresForegroundForReturn { get; set; }

    internal bool ForegroundGranted { get; set; } = true;

    internal bool ForegroundOwned { get; set; }

    internal int ForegroundRequests { get; private set; }

    internal bool NativePassthroughAvailable { get; set; } = true;

    internal Action<bool>? InputChanged { get; set; }

    internal IReadOnlyList<PreviewDisplay> Items { get; set; } = [DisplayTestHost.BuiltIn, DisplayTestHost.External];

    internal Window? Window { get; private set; }

    internal bool HasInput { get; private set; }

    internal int InputChanges { get; private set; }

    internal bool ApplyGeometry { get; set; } = true;

    internal nint? NativeId { get; set; }

    internal Action? Placed { get; set; }

    internal Action? Reading { get; set; }

    internal int Reads { get; private set; }

    internal int Placements { get; private set; }

    internal bool ValidationAllowed { get; set; } = true;

    public IReadOnlyList<PreviewDisplay> Read( )
    {
        Reads++;
        Reading?.Invoke( );

        return Items;
    }

    public void ConfigurePanel( Window window )
    {
    }

    /// <summary>Each dialog mode the panel asked for, in order.</summary>
    internal List<bool> DialogModes { get; } = [];

    public void SetPanelDialogMode( Window panel, bool active ) => DialogModes.Add( active );

    public void Place( Window window, PreviewDisplay display, bool windowed )
    {
        Window = window;
        Placements++;

        if ( ApplyGeometry )
        {
            window.Position = display.Bounds.Position;
            window.Width = display.LogicalSize.Width;
            window.Height = display.LogicalSize.Height;
            window.SetRenderScaling( display.BackingScale );
        }

        Placed?.Invoke( );
    }

    public bool IsValid( Window window, PreviewDisplay display, bool windowed ) =>
        ValidationAllowed && (NativeId ?? display.Id) == display.Id && window.Position == display.Bounds.Position &&
        window.ClientSize == display.LogicalSize && window.RenderScaling == display.BackingScale;

    public bool TryTakeForeground( Window window )
    {
        ForegroundRequests++;
        ForegroundOwned = ForegroundGranted;

        return ForegroundOwned;
    }

    public bool OwnsForeground( Window window ) => ForegroundOwned;

    public bool IsClickThrough( Window window ) => NativePassthroughAvailable && !HasInput;

    public void SetInput( Window window, bool drawing, bool windowed )
    {
        HasInput = drawing;
        InputChanges++;
        InputChanged?.Invoke( drawing );
    }
}

internal sealed class DeferredComposition : IPreviewComposition
{
    internal Queue<TaskCompletionSource> Pending { get; } = new( );

    public Task RenderedAsync( PreviewCanvas canvas )
    {
        var frame = new TaskCompletionSource( );
        Pending.Enqueue( frame );

        return frame.Task;
    }
}

internal sealed class ImmediateComposition : IPreviewComposition
{
    public Task RenderedAsync( PreviewCanvas canvas ) => Task.CompletedTask;
}
