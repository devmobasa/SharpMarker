using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>What the toolbar grid tests share: opening a pane, clicking a widget of the popup and reading what it paints and focuses.</summary>
internal static class ToolbarGridSupport
{
    private const string PopupOwner = "toolbar-popup:";

    private const string ToolbarOwner = "toolbar:";

    private const int MaximumTabs = 80;

    private const int TooltipDelayMilliseconds = 1500;

    internal static Scenario Open( string pane, ToolbarLayout layout = ToolbarLayout.Simple, ToolbarConfig? toolbar = null )
    {
        var s = ToolbarLayoutOverrideTests.Start( layout, toolbar ?? new ToolbarConfig( ) );
        s.App.OpenToolbarMenu( pane, new( 1000, 50, 1040, 84 ) );

        return s;
    }

    internal static void Click( Scenario s, string id )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == PopupOwner + id ).Bounds.Center;

        s
            .Press( center.X, center.Y )
            .Release( );
    }

    internal static WidgetVisual Visual( Scenario s, string id ) =>
        Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == PopupOwner + id )
            .Payload );

    internal static WidgetVisual ToolbarVisual( Scenario s, string id ) =>
        Assert.IsType<WidgetVisual>( s
            .App.Build( )
            .Single( node => node.Key.Owner == ToolbarOwner + id )
            .Payload );

    internal static bool Has( Scenario s, string id ) => s.App.Build( )
        .Any( node => node.Key.Owner == PopupOwner + id );

    /// <summary>The tooltip the popup shows after the pointer rests on the widget, which is the widget's hint.</summary>
    internal static string? HintOf( Scenario s, string id )
    {
        var center = s
            .App.Build( )
            .Single( node => node.Key.Owner == PopupOwner + id ).Bounds.Center;

        s
            .Move( 0, 0 )
            .Move( center.X, center.Y )
            .Advance( TooltipDelayMilliseconds );

        return s
            .App.Build( )
            .Where( node => node.Key.Owner == PopupOwner + "tooltip" )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
            .SingleOrDefault( );
    }

    /// <summary>The popup widget that has the keyboard focus, as the id the popup gave it.</summary>
    internal static string? Focused( Scenario s ) => s
        .App.Build( )
        .Where( node => node.Key.Owner.StartsWith( PopupOwner, StringComparison.Ordinal ) && node.Payload is WidgetVisual { Focused: true } )
        .Select( node => node.Key.Owner[PopupOwner.Length..] )
        .SingleOrDefault( );

    /// <summary>Tabs until the widget has the focus, as a keyboard user would.</summary>
    internal static void FocusByTab( Scenario s, string id )
    {
        for ( var tab = 0; tab < MaximumTabs && Focused( s ) != id; tab++ )
        {
            s.Key( TestKeys.Tab );
        }

        Assert.Equal( id, Focused( s ) );
    }
}
