namespace SharpMarker.Configurator.Tests;

/// <summary>A spotlight clock that moves only when a test advances it, ticking each running spotlight once per step.</summary>
internal sealed class ManualSpotlightClock : ISpotlightClock
{
    private readonly List<Action> _ticks = [];

    public TimeSpan Now { get; private set; }

    /// <summary>How many spotlights are moving, waiting for ticks.</summary>
    public int Running => _ticks.Count;

    public IDisposable Ticks( Action tick )
    {
        _ticks.Add( tick );

        return new StopTicks( _ticks, tick );
    }

    /// <summary>Moves the time on by <paramref name="step"/> and ticks every running spotlight.</summary>
    public void Advance( TimeSpan step )
    {
        Now += step;
        foreach ( var tick in _ticks.ToArray( ) )
        {
            tick( );
        }
    }

    /// <summary>Gives <paramref name="window"/> a spotlight on a new manual clock, and returns the clock.</summary>
    public static ManualSpotlightClock Attach( Avalonia.Controls.TopLevel window, bool reducedMotion = false )
    {
        var clock = new ManualSpotlightClock( );
        RowSpotlight.Attach( window, clock ).ReducedMotion = reducedMotion;

        return clock;
    }

    private sealed class StopTicks( List<Action> ticks, Action tick ) : IDisposable
    {
        public void Dispose( ) => ticks.Remove( tick );
    }
}
