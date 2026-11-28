using System.Runtime.CompilerServices;
using Avalonia;
using Avalonia.Controls;

namespace SharpMarker.Configurator;

/// <summary>
/// The spotlight on the row a reveal opened: a search result, a "Show" link, a deep link with a field target or a keybinding reveal.
/// Every reveal path uses this one helper, so every reveal looks and times the same. Each window has its own <see cref="Spotlight"/>,
/// made on first use with the real clock; a window that has to choose the clock, as tests do, attaches its own first.
/// </summary>
internal static class RowSpotlight
{
    private static readonly ConditionalWeakTable<TopLevel, Spotlight> Spotlights = [];

    /// <summary>Spotlights <paramref name="row"/> in its window; a row outside a window shows nothing.</summary>
    internal static void Show( Control row )
    {
        if ( TopLevel.GetTopLevel( row ) is { } top )
        {
            Of( top ).Show( row );
        }
    }

    /// <summary>Whether the spotlight shows <paramref name="row"/>.</summary>
    internal static bool IsShown( Visual row )
    {
        if ( TopLevel.GetTopLevel( row ) is not { } top || !Spotlights.TryGetValue( top, out var spotlight ) )
        {
            return false;
        }

        return ReferenceEquals( spotlight.Target, row );
    }

    /// <summary>The window's spotlight, made with the real clock on first use.</summary>
    internal static Spotlight Of( TopLevel top ) => Spotlights.GetValue( top, static owner => new Spotlight( owner, new FrameSpotlightClock( ) ) );

    /// <summary>Gives the window a spotlight that runs on <paramref name="clock"/>, ending the one it had.</summary>
    internal static Spotlight Attach( TopLevel top, ISpotlightClock clock )
    {
        if ( Spotlights.TryGetValue( top, out var previous ) )
        {
            previous.End( );
        }

        var spotlight = new Spotlight( top, clock );
        Spotlights.AddOrUpdate( top, spotlight );

        return spotlight;
    }
}
