using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Media;
using Avalonia.Threading;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Services;
using SharpMarker.Services.Diagnostics;

namespace SharpMarker.Configurator;

internal sealed partial class DiagnosticsPage
{
    private readonly DispatcherTimer _performanceTimer = new( ) { Interval = TimeSpan.FromSeconds( 1 ) };

    private CancellationTokenSource? _performanceStop;

    private StackPanel? _performanceCard;

    private int _performanceRowCount;

    private bool _readingPerformance;

    private Control PerformanceCard( DoctorSection section, FramePerformance performance )
    {
        var card = new StackPanel { Spacing = CompanionTheme.Unit };
        card.Children.Add( Section( section ) );
        card.Children.Add( Graph( performance ) );
        _performanceCard = card;
        _performanceRowCount = section.Rows.Length;

        return card;
    }

    /// <summary>
    /// The frame-time graph, hidden while there are no readings: the card's row then says performance diagnostics are unavailable, and
    /// an empty graph would only leave a gap below it.
    /// </summary>
    private static PerformanceGraph Graph( FramePerformance performance ) => new( performance )
    {
        Name = DiagnosticsNames.PerformanceGraph,
        IsVisible = !performance.Buckets.IsDefaultOrEmpty
    };

    private void StartPerformance( )
    {
        StopPerformance( );
        _performanceStop = new( );
        _performanceTimer.Tick += PollPerformance;
        _performanceTimer.Start( );
    }

    private void StopPerformance( )
    {
        _performanceTimer.Stop( );
        _performanceTimer.Tick -= PollPerformance;
        _performanceStop?.Cancel( );
        _performanceStop?.Dispose( );
        _performanceStop = null;
    }

    private bool IsPerformanceVisible( )
    {
        var card = _performanceCard;
        var window = TopLevel.GetTopLevel( View );
        if ( card is null || window is null || !card.IsEffectivelyVisible )
        {
            return false;
        }

        var position = card.TranslatePoint( default, window );

        return position is { } point && new Rect( point, card.Bounds.Size ).Intersects( window.Bounds );
    }

    private async void PollPerformance( object? sender, EventArgs args )
    {
        if ( _readingPerformance || !IsPerformanceVisible( ) || _performanceStop is not { } stop )
        {
            return;
        }

        _readingPerformance = true;
        try
        {
            var performance = await _readPerformance( stop.Token );
            if ( stop.IsCancellationRequested || _state.ShownReport is null || _performanceCard is not { } card )
            {
                return;
            }

            Go( new DiagnosticsReportEvent.PerformanceRead( performance ) );

            UpdatePerformanceRows( card, DoctorRows.PerformanceRows( performance, _text.Report ) );
            (( PerformanceGraph ) card.Children[^1]).Update( performance );
        }
        catch ( OperationCanceledException ) when ( stop.IsCancellationRequested )
        {
            return;
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            // A reading that fails every second writes its detail once, while its line shows.
            if ( _failure != _text.PerformanceFailed )
            {
                await Console.Error.WriteLineAsync( error.ToString( ) );
            }

            _failure = _text.PerformanceFailed;
            ShowStatus( );
        }
        finally
        {
            _readingPerformance = false;
        }
    }

    private void UpdatePerformanceRows( StackPanel card, ImmutableArray<DoctorRow> rows )
    {
        // DoctorRows shows either the fixed metric rows or a single unavailable row.
        var section = DoctorSectionId.Performance;
        if ( _performanceRowCount != rows.Length )
        {
            for ( var index = rows.Length; index < _performanceRowCount; index++ )
            {
                _rows.Remove( (section, index) );
            }

            card.Children[0] = Section( new( section, _text.Report.Sections[section], rows ) );
            _performanceRowCount = rows.Length;

            return;
        }

        for ( var index = 0; index < rows.Length; index++ )
        {
            var control = _rows[(section, index)].Value;
            control.Text = rows[index].Value;
        }
    }

    /// <summary>One point per second, p95 in blue, with the output's frame budget across the full two-minute width.</summary>
    private sealed class PerformanceGraph( FramePerformance performance ) : Control
    {
        private const double GraphHeight = 80;

        private const double MinimumRangeMs = 1;

        private static readonly Pen Trace = new( Brushes.DodgerBlue, 2 );

        private static readonly Pen Budget = new( Brushes.Gray, 1 );

        protected override Size MeasureOverride( Size availableSize ) => new( availableSize.Width, GraphHeight );

        internal void Update( FramePerformance newest )
        {
            performance = newest;
            IsVisible = !newest.Buckets.IsDefaultOrEmpty;
            InvalidateVisual( );
        }

        public override void Render( DrawingContext context )
        {
            base.Render( context );
            if ( performance.Buckets.IsDefaultOrEmpty )
            {
                return;
            }

            var maximum = Math.Max( MinimumRangeMs, Math.Max( performance.BudgetMs, performance.Buckets.Max( bucket => bucket.P95Ms ) ) );
            var budget = Bounds.Height * (1 - performance.BudgetMs / maximum);
            context.DrawLine( Budget, new( 0, budget ), new( Bounds.Width, budget ) );
            var previous = PointAt( 0, maximum );
            for ( var index = 1; index < performance.Buckets.Length; index++ )
            {
                var next = PointAt( index, maximum );
                context.DrawLine( Trace, previous, next );
                previous = next;
            }
        }

        private Point PointAt( int index, double maximum )
        {
            var slot = FramePerformanceRing.Capacity - performance.Buckets.Length + index;

            return new( slot * Bounds.Width / (FramePerformanceRing.Capacity - 1), Bounds.Height * (1 - performance.Buckets[index].P95Ms / maximum) );
        }
    }
}
