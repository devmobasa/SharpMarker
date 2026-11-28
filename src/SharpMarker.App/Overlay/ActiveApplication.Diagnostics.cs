using System.Diagnostics;
using PlatformWaylandTokens = global::SharpMarker.Platform.Wayland;

#if WAYSCRIBER_DIAGNOSTICS
using System.Runtime.InteropServices;
using System.Text.Json;
using System.Text.Json.Serialization;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Capture;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Rendering;
using SharpMarker.Services.Persistence;
#endif

namespace SharpMarker.App;

internal sealed partial class ActiveApplication
{
    [Conditional( PlatformWaylandTokens.EnvironmentNames.WAYSCRIBERDIAGNOSTICS )]
    private void StartDiagnostics( )
    {
#if WAYSCRIBER_DIAGNOSTICS
        if ( Environment.GetEnvironmentVariable( "WAYSCRIBER_OWNED_DIAGNOSTICS" ) != "1" )
        {
            return;
        }

        _ = Task.Run( ( ) =>
        {
            while ( Console.ReadLine( ) is { } line )
            {
                var split = line.IndexOf( ' ' );
                if ( split > 0 )
                {
                    _completions.Post( new DiagnosticRequest( line[..split], line[(split + 1)..] ) );
                }
            }
        } );
#endif
    }

    [Conditional( PlatformWaylandTokens.EnvironmentNames.WAYSCRIBERDIAGNOSTICS )]
    private void HandleDiagnostic( OwnerResult result )
    {
#if WAYSCRIBER_DIAGNOSTICS
        if ( result is DiagnosticRequest request )
        {
            if ( request.Command is "memory" or "barrier" )
            {
                _memoryRequests.Add( request );
            }
            else if ( request.Command is "snapshot" or "reference" )
            {
                WriteDiagnosticSnapshot( request.Path );
            }
        }
#endif
    }

    [Conditional( PlatformWaylandTokens.EnvironmentNames.WAYSCRIBERDIAGNOSTICS )]
    private void PumpDiagnostics( )
    {
#if WAYSCRIBER_DIAGNOSTICS
        if ( _memoryRequests.Count == 0 || _controller.IsViewGestureActive || _controller.HasGesture || Overlay?.IsSharp != true )
        {
            return;
        }

        foreach ( var request in _memoryRequests )
        {
            if ( request.Command == "barrier" )
            {
                var state = new DiagnosticState( [], _controller.State.Viewport, 0, false );
                File.WriteAllBytes( request.Path, JsonSerializer.SerializeToUtf8Bytes( state, DiagnosticJson.Default.DiagnosticState ) );
                continue;
            }


            GC.Collect( GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true );
            GC.WaitForPendingFinalizers( );
            GC.Collect( GC.MaxGeneration, GCCollectionMode.Forced, blocking: true, compacting: true );
            var gc = GC.GetGCMemoryInfo( );
            var before = AllocatorInfo.Read( );
            var smapsBefore = File.ReadAllText( "/proc/self/smaps_rollup" );
            AllocatorInfo.Trim( );
            var sample = new MemoryReceipt( true, gc.HeapSizeBytes, gc.FragmentedBytes, gc.TotalCommittedBytes,
            GC.CollectionCount( 0 ), GC.CollectionCount( 2 ), FrameInspection.ResourceBytes, FrameInspection.FontBytes,
                Overlay.CacheUsage, before, AllocatorInfo.Read( ), smapsBefore, File.ReadAllText( "/proc/self/smaps_rollup" ) );
            File.WriteAllBytes( request.Path, JsonSerializer.SerializeToUtf8Bytes( sample, DiagnosticJson.Default.MemoryReceipt ) );
        }
        _memoryRequests.Clear( );
#endif
    }

#if WAYSCRIBER_DIAGNOSTICS
    private readonly List<DiagnosticRequest> _memoryRequests = [];

    private void WriteDiagnosticSnapshot( string path )
    {
        var viewport = _controller.State.Viewport;
        var scale = float.Parse( Environment.GetEnvironmentVariable( "WAYSCRIBER_DIAGNOSTIC_SCALE" ) ?? "1",
            System.Globalization.CultureInfo.InvariantCulture );
        var nodes = _controller.Build( );
        var pixels = FrameInspection.Snapshot( nodes, viewport, scale, Capture.ReadRenderAsset, _controller.Colors );
        File.WriteAllBytes( path + ".session.json", SessionCodec.Encode( _controller.PersistenceSnapshot, 0, "diagnostic.assets", _time.GetUtcNow( ) ) );
        var state = new DiagnosticState( _controller.State.Selection.Select( id => id.Value ).ToArray( ), viewport,
            _controller.State.Session.Histories.Values.Sum( history => history.Undo.Length ), _controller.IsViewGestureActive, Capture.DesktopCaptures,
            _controller.State.ChromeMode.ToString( ), _controller.Pointer.X, _controller.Pointer.Y, _controller.State.Drawing.Requested.ToString( ),
            _controller.PassingThrough, _controller.State.KeyboardFocused, _controller.State.ActiveOutputName, _controller.State.ViewCount,
            Overlay?.HasActivated == true, _controller.Router.TextInput?.Text );
        File.WriteAllBytes( path + ".state.json", JsonSerializer.SerializeToUtf8Bytes( state, DiagnosticJson.Default.DiagnosticState ) );
        // Chrome that dodges a stroke is reported where it shows, so a proof clicks it there.
        var ui = nodes.SelectMany( node => DiagnosticNodes( node ).Select( item => item with
        {
            Left = item.Left + node.Offset.X,
            Top = item.Top + node.Offset.Y,
            Right = item.Right + node.Offset.X,
            Bottom = item.Bottom + node.Offset.Y
        } ) ).ToArray( );
        File.WriteAllBytes( path + ".ui.json", JsonSerializer.SerializeToUtf8Bytes( ui, DiagnosticJson.Default.DiagnosticNodeArray ) );
        File.WriteAllBytes( path, pixels );
    }

    /// <summary>A node, then for the status line each segment that acts, keyed by its action, so that proofs can click it.</summary>
    private static IEnumerable<DiagnosticNode> DiagnosticNodes( DisplayNode node )
    {
        var label = node.Payload switch
        {
            WidgetVisual widget => widget.Label,
            ChipVisual chip => chip.Label,
            ScreenRegionVisual region => region.Size,
            SizeBadgeVisual badge => badge.Text,
            TourCardVisual tour => tour.Title,
            StatusVisual statusLine => string.Join( " ", statusLine.Parts.Select( part => part.Segment.Label ) ),
            _ => null
        };
        yield return new( node.Key.Owner, node.Payload.GetType( ).Name, label, node.Bounds.Left, node.Bounds.Top, node.Bounds.Right, node.Bounds.Bottom,
            (node.Payload as WidgetVisual)?.Value );
        if ( node.Payload is RadialMenuVisual radial )
        {
            foreach ( var choice in RadialChoices( radial ) )
            {
                yield return choice;
            }

            yield break;
        }

        if ( node.Payload is TourCardVisual card )
        {
            foreach ( var part in TourParts( card ) )
            {
                yield return part;
            }

            yield break;
        }

        if ( node.Payload is not StatusVisual status )
        {
            yield break;
        }

        foreach ( var part in status.Parts.Where( part => part.Segment.Action != StatusAction.None ) )
        {
            yield return new( "status-part:" + part.Segment.Action, nameof( StatusPart ), part.Segment.Label, part.Hit.Left, part.Hit.Top,
                part.Hit.Right, part.Hit.Bottom, null );
        }
    }

    /// <summary>Where the tour stands, its tasks with 1 for done, and its buttons, so that proofs can read the card and click it.</summary>
    private static IEnumerable<DiagnosticNode> TourParts( TourCardVisual card )
    {
        DiagnosticNode Part( string key, string label, SharpMarker.Domain.Rect2 box, float? value = null ) =>
            new( key, nameof( TourCardVisual ), label, box.Left, box.Top, box.Right, box.Bottom, value );

        yield return Part( "tour:eyebrow", card.Eyebrow, TourCardLayout.EyebrowBox( card.Panel ) );
        for ( var index = 0; index < card.Tasks.Length; index++ )
        {
            var task = card.Tasks[index];
            yield return Part( "tour:task:" + index, task.Label, TourCardLayout.TaskBox( card.Panel, card.Body.Length, index ), task.Done ? 1 : 0 );
        }

        yield return Part( "tour:skip", card.SkipLabel, TourCardLayout.SkipBox( card.Panel ) );
        yield return Part( "tour:next", card.NextLabel, TourCardLayout.NextBox( card.Panel ) );
    }

    /// <summary>
    /// Where each choice of the radial menu is, as a point: its tools by label, the open group's tools, the colours by their hex, the
    /// size gauge's top and its centre, so that proofs can click and flick them.
    /// </summary>
    private static IEnumerable<DiagnosticNode> RadialChoices( RadialMenuVisual radial )
    {
        DiagnosticNode Point( string key, string? label, float angle, float radius, float? value = null )
        {
            var at = RadialMenuLayout.At( radial.Center, angle, radius * radial.Scale );
            return new( key, nameof( RadialMenuVisual ), label, at.X, at.Y, at.X, at.Y, value );
        }

        for ( var index = 0; index < radial.Tools.Length; index++ )
        {
            var (start, sweep) = RadialMenuLayout.ToolArc( index );
            yield return Point( "radial:" + radial.Tools[index].Label, radial.Tools[index].Key, start + sweep / 2,
                (RadialMenuLayout.ToolRingInnerRadius + RadialMenuLayout.ToolRingOuterRadius) / 2, radial.Tools[index].Active ? 1 : 0 );
        }

        for ( var index = 0; index < radial.Children.Length && radial.Expanded is { } parent; index++ )
        {
            var (start, sweep) = RadialMenuLayout.ChildArc( parent, index, radial.Children.Length );
            yield return Point( "radial:" + radial.Children[index].Label, null, start + sweep / 2,
                (RadialMenuLayout.ToolRingOuterRadius + RadialMenuLayout.ChildBandOuterRadius) / 2, radial.Children[index].Active ? 1 : 0 );
        }

        for ( var index = 0; index < radial.Colors.Length; index++ )
        {
            var (start, sweep) = RadialMenuLayout.ColorArc( index, radial.Colors.Length );
            yield return Point( "radial-color:" + index, radial.Colors[index].Label, start + sweep / 2,
                (RadialMenuLayout.ChildBandOuterRadius + RadialMenuLayout.ColorRingOuterRadius) / 2, radial.Colors[index].Active ? 1 : 0 );
        }

        if ( radial.Size is { } size )
        {
            var gaugeMiddle = (RadialMenuLayout.ColorRingOuterRadius + RadialMenuLayout.SizeGaugeOuterRadius) / 2;
            yield return Point( "radial:size", size.Value, 0, gaugeMiddle, size.Fraction );
        }

        yield return Point( "radial:center", null, 0, 0 );
    }
#endif
}

#if WAYSCRIBER_DIAGNOSTICS
internal sealed record DiagnosticRequest( string Command, string Path ) : OwnerResult;

internal sealed record DiagnosticNode( string Key, string Kind, string? Label, float Left, float Top, float Right, float Bottom, float? Value );

/// <param name="DesktopCaptures">Direct captures started so far, so proofs can count them without wrapping a tool.</param>
/// <param name="ChromeMode">Presenter or Focus mode hiding the chrome, or None.</param>
/// <param name="PointerX">Where the overlay last saw the pointer, so proofs know a move has arrived before they judge what it shows.</param>
/// <param name="Drawing">Passthrough's drawing request: Off, Held or Sticky.</param>
/// <param name="PassingThrough">Passthrough with input reaching the desktop now.</param>
/// <param name="KeyboardFocused">Whether the overlay has the keyboard focus.</param>
internal sealed record DiagnosticState( Guid[] Selection, Viewport Viewport, int UndoSteps, bool Transient, int DesktopCaptures = 0,
    string ChromeMode = "None", float PointerX = 0, float PointerY = 0, string Drawing = "Off", bool PassingThrough = false,
    bool KeyboardFocused = false, string? ActiveOutput = null, int Monitors = 1, bool OverlayMapped = false, string? TextInput = null );

internal sealed record MemoryReceipt( bool SharpBarrier, long ManagedHeapBytes, long FragmentedBytes, long CommittedBytes, int Gen0, int Gen2,
    long SkiaResourceBytes, long SkiaFontBytes, (CacheUsage Paths, CacheUsage Images, CacheUsage Text, CacheUsage Fonts, CacheUsage PressureRasters) AppCaches,
    AllocatorInfo BeforeTrim, AllocatorInfo AfterTrim, string SmapsBefore, string SmapsAfter );

[StructLayout( LayoutKind.Sequential )]
internal readonly record struct AllocatorInfo( ulong Arena, ulong Ordblks, ulong Smblks, ulong Hblks, ulong Hblkhd, ulong Usmblks,
    ulong Fsmblks, ulong Uordblks, ulong Fordblks, ulong Keepcost )
{
    [DllImport( "libc.so.6", EntryPoint = "mallinfo2" )]
    internal static extern AllocatorInfo Read( );

    [DllImport( "libc.so.6", EntryPoint = "malloc_trim" )]
    private static extern int MallocTrim( nuint padding );

    internal static void Trim( ) => MallocTrim( 0 );
}

[JsonSourceGenerationOptions( IncludeFields = true, WriteIndented = true )]
[JsonSerializable( typeof( DiagnosticState ) )]
[JsonSerializable( typeof( DiagnosticNode[] ) )]
[JsonSerializable( typeof( MemoryReceipt ) )]
internal partial class DiagnosticJson : JsonSerializerContext;
#endif
