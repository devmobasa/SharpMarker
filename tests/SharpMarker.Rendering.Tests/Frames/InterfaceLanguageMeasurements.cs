using System.Diagnostics;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.TestSupport;
using SkiaSharp;

namespace SharpMarker.Rendering.Tests;

/// <summary>Real command panels, input, frame construction and Skia painting; no compositor or desktop connection.</summary>
public sealed class InterfaceLanguageMeasurements( ITestOutputHelper output )
{
    [Fact]
    [Trait( "Category", "Measurement" )]
    public void ColdSystemHelp( ) => Measure( false, true );

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void ColdSystemPalette( ) => Measure( false, false );

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void ColdFixtureHelp( ) => Measure( true, true );

    [Fact]
    [Trait( "Category", "Measurement" )]
    public void ColdFixturePalette( ) => Measure( true, false );

    [Theory]
    [InlineData( false, false )]
    [InlineData( true, false )]
    [InlineData( false, true )]
    [InlineData( true, true )]
    [Trait( "Category", "WindowsKnownFailure" )]
    public void TenFurtherLanguagePairsRetainTheSameCacheEntriesAndAccountedBytes( bool fixture, bool help )
    {
        // The panel slides in, so on the real clock a row can leave the place that the pointer goes to.
        using var panel = new LanguagePanelWorkload( fixture, help, new ManualTimeProvider( ) );
        panel.SwitchPair( );
        panel.SwitchPair( );
        var layouts = panel.Text.Usage;
        var faces = panel.Text.FaceUsage;
        for ( var index = 0; index < LocalNames.SwitchPairs; index++ )
        {
            panel.SwitchPair( );
        }

        Assert.Equal( layouts, panel.Text.Usage );
        Assert.Equal( faces, panel.Text.FaceUsage );
        Assert.InRange( layouts.Bytes, 1, LocalNames.LayoutBudgetBytes );
        Assert.InRange( faces.Bytes, 1, LocalNames.FaceBudgetBytes );
        output.WriteLine( $"fixture={fixture}, help={help}: layouts={layouts}; faces={faces}" );
    }

    private void Measure( bool fixture, bool help )
    {
        using var panel = new LanguagePanelWorkload( fixture, help );
        Report( "cold", panel.Open, ColdCeiling( fixture, help ) );
        Assert.Contains( panel.App.Build( ), node => node.Payload is WidgetVisual widget && widget.Label.Any( character => character >= '\u3400' ) );
        panel.Close( );
        WarmInteractions( panel, help, UiLanguageNames.SimplifiedChinese );
        panel.App.ApplyConfiguration( new AppConfig( ), UiText.English );
        WarmInteractions( panel, help, UiLanguageNames.English );
    }

    private void WarmInteractions( LanguagePanelWorkload panel, bool help, string language )
    {
        panel.Open( );
        panel.Hover( );
        panel.AssertHovered( );
        if ( help )
        {
            panel.Scroll( );
        }

        panel.ReplaceQuery( "画笔" );
        panel.ReplaceQuery( "pen 画" );
        panel.Close( );
        Report( language + " warm-open", panel.Open, LocalNames.WarmFrameCeilingMs );
        Report( language + " hover", panel.Hover, LocalNames.WarmFrameCeilingMs );
        panel.AssertHovered( );
        if ( help )
        {
            Report( language + " scroll", panel.Scroll, LocalNames.WarmFrameCeilingMs );
        }

        ReportQuery( panel, language + " type-Chinese", "画笔" );
        ReportQuery( panel, language + " type-mixed", "pen 画" );
        panel.Close( );
    }

    private void ReportQuery( LanguagePanelWorkload panel, string name, string query )
    {
        panel.Close( );
        panel.Open( );
        Report( name, ( ) => panel.TypeQuery( query ), LocalNames.QueryCeilingMs );
    }

    private void Report( string name, Action action, double ceiling )
    {
        var before = GC.GetAllocatedBytesForCurrentThread( );
        var start = Stopwatch.GetTimestamp( );
        action( );
        var milliseconds = Stopwatch.GetElapsedTime( start ).TotalMilliseconds;
        var bytes = GC.GetAllocatedBytesForCurrentThread( ) - before;
        output.WriteLine( $"{name}: {milliseconds:F3} ms; {bytes} managed bytes; advisory ceiling {ceiling} ms; within={milliseconds <= ceiling}" );
    }

    private static double ColdCeiling( bool fixture, bool help )
    {
        if ( fixture )
        {
            return help ? LocalNames.FixtureHelpCeilingMs : LocalNames.FixturePaletteCeilingMs;
        }

        return help ? LocalNames.SystemHelpCeilingMs : LocalNames.SystemPaletteCeilingMs;
    }
}

internal sealed class LanguagePanelWorkload : IDisposable
{
    private readonly bool _help;

    private bool _secondHover;

    private readonly FrameComposer _composer;

    private readonly SKBitmap _target = new( LocalNames.Width, LocalNames.Height );

    internal SkiaTextLayoutEngine Text { get; }

    internal InteractionController App { get; }

    internal LanguagePanelWorkload( bool fixture, bool help, TimeProvider? time = null )
    {
        _help = help;
        Text = fixture ? new( ComposerTests.Font( ), fallbackFont: ChineseChromeFixture.Font( ) ) : new( );
        _composer = new( Text );
        App = new( new AppConfig( ), time ?? TimeProvider.System, Text, new( LocalNames.Width, LocalNames.Height ), uiText: UiText.SimplifiedChinese );
    }

    internal void Open( )
    {
        App.Execute( _help ? CommandNames.ToggleHelp : CommandNames.OpenCommandPalette );
        Paint( );
    }

    internal void Close( )
    {
        App.Handle( new KeyEvent( 0, KeyCode.Escape, "", true, false, Modifiers.None ) );
        Paint( );
    }

    internal void Paint( ) => _composer.Render( _target, App.Build( ), App.State.Viewport );

    internal void Hover( )
    {
        var row = NextHoverRow( );
        App.Handle( new PointerMoved( 0, row.Bounds.Center, PointerButtons.None, Modifiers.None ) );
        Paint( );
    }

    internal void AssertHovered( )
    {
        var index = _secondHover ? 0 : 1;

        var row = App
            .Build( )
            .Where( IsCommandRow )
            .Skip( index )
            .First( );

        Assert.True( Assert.IsType<WidgetVisual>( row.Payload ).Hovered );
    }

    private DisplayNode NextHoverRow( )
    {
        var index = _secondHover ? 1 : 0;
        _secondHover = !_secondHover;

        var row = App
            .Build( )
            .Where( IsCommandRow )
            .Skip( index )
            .First( );

        return row;
    }

    internal void Scroll( )
    {
        var row = FirstRow( );
        App.Handle( new Scrolled( 0, row.Bounds.Center, ScrollAxis.Vertical, -3, ScrollSource.Wheel, Modifiers.None ) );
        Paint( );
        App.Handle( new Scrolled( 0, row.Bounds.Center, ScrollAxis.Vertical, 3, ScrollSource.Wheel, Modifiers.None ) );
        Paint( );
    }

    internal void ReplaceQuery( string query )
    {
        Close( );
        Open( );
        TypeQuery( query );
    }

    internal void TypeQuery( string query )
    {
        foreach ( var rune in query.EnumerateRunes( ) )
        {
            App.Handle( new TextCommit( 0, rune.ToString( ), 0, 0 ) );
            Paint( );
        }

        Assert.Equal( query, App.Router.TextInput!.Text );
    }

    internal void SwitchPair( )
    {
        Exercise( UiText.English );
        Exercise( UiText.SimplifiedChinese );
    }

    private void Exercise( UiText text )
    {
        // Every pair ends closed, so rebuilding a catalogue cannot preserve a previous query or scroll position.
        App.ApplyConfiguration( new AppConfig( ), text );
        Open( );
        Hover( );
        AssertHovered( );
        if ( _help )
        {
            Scroll( );
        }

        ReplaceQuery( "画笔" );
        ReplaceQuery( "pen 画" );
        Close( );
    }

    private DisplayNode FirstRow( ) => App
        .Build( )
        .First( IsCommandRow );

    private bool IsCommandRow( DisplayNode node ) =>
        node.Key.Owner == (_help ? TestNodeNames.HelpRow : TestNodeNames.PaletteRow)
            && node.Payload is WidgetVisual { Kind: WidgetKinds.Command, Enabled: true };

    public void Dispose( )
    {
        _target.Dispose( );
        _composer.Dispose( );
        Text.Dispose( );
    }
}

file static class LocalNames
{
    internal const int Width = 1024;

    internal const int Height = 768;

    internal const int SwitchPairs = 10;

    internal const long LayoutBudgetBytes = 8 * 1024 * 1024;

    internal const long FaceBudgetBytes = 256 * 1024;

    internal const double SystemHelpCeilingMs = 500;

    internal const double SystemPaletteCeilingMs = 650;

    internal const double FixtureHelpCeilingMs = 450;

    internal const double FixturePaletteCeilingMs = 450;

    internal const double WarmFrameCeilingMs = 25;

    internal const double QueryCeilingMs = 100;
}
