using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Rendering.Painters;
using SharpMarker.TestSupport;
using Tessera.Tokens;

namespace SharpMarker.Rendering.Tests;

public sealed class ChromeTokenTests
{
    private const double MinimumPlateContrast = 1.06;

    private const double MinimumTrackStateContrast = 2;

    private const double MinimumComponentBoundaryContrast = 3;

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void StatesAndBoundariesContrastWithTheRolesTheyAreDrawnOn( bool light )
    {
        var palette = light ? ChromePalette.Light : ChromePalette.Dark;
        (string Role, SkiaSharp.SKColor Foreground, SkiaSharp.SKColor Background, double Minimum)[] pairs =
        [
            (nameof( palette.ScrollThumb ), palette.ScrollThumb, palette.ScrollTrack, MinimumTrackStateContrast),
            (nameof( palette.HoveredBar ), palette.HoveredBar, palette.UnlitBar, MinimumTrackStateContrast),
            (nameof( palette.CheckEdge ), palette.CheckEdge, palette.Raised, MinimumComponentBoundaryContrast)
        ];

        var failures = new List<string>( );
        foreach ( var (role, foreground, background, minimum) in pairs )
        {
            var backing = ColorMath.Over( TokenColor( background ), TokenColor( palette.Panel ) );
            var shown = ColorMath.Over( TokenColor( foreground ), backing );
            var contrast = ColorMath.ContrastRatio( shown, backing );
            var result = $"light={light}; {role}: {contrast:F4}, minimum {minimum:F1}";
            TestContext.Current.TestOutputHelper!.WriteLine( result );
            if ( contrast < minimum )
            {
                failures.Add( result );
            }
        }

        Assert.True( failures.Count == 0, string.Join( "; ", failures ) );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void PanelPlatesAndTracksRemainVisiblyDistinctInBothThemes( bool light )
    {
        var palette = light ? ChromePalette.Light : ChromePalette.Dark;
        var panel = TokenColor( palette.Panel );
        (string Role, SkiaSharp.SKColor Color)[] plates =
        [
            (nameof( palette.Hover ), palette.Hover),
            (nameof( palette.Raised ), palette.Raised),
            (nameof( palette.RaisedHover ), palette.RaisedHover),
            (nameof( palette.Badge ), palette.Badge),
            (nameof( palette.KeyChip ), palette.KeyChip),
            (nameof( palette.Keycap ), palette.Keycap),
            (nameof( palette.ScrollTrack ), palette.ScrollTrack),
            (nameof( palette.ScrollThumb ), palette.ScrollThumb),
            (nameof( palette.SliderTrack ), palette.SliderTrack),
            (nameof( palette.FieldTrack ), palette.FieldTrack),
            (nameof( palette.UnlitBar ), palette.UnlitBar),
            (nameof( palette.HoveredBar ), palette.HoveredBar),
            (nameof( palette.PreviewWell ), palette.PreviewWell),
            (nameof( palette.TrackInk ), palette.TrackInk),
            (nameof( palette.DangerPlate ), palette.DangerPlate),
            (nameof( palette.DangerHover ), palette.DangerHover)
        ];

        var failures = new List<string>( );
        foreach ( var (role, color) in plates )
        {
            var contrast = ColorMath.ContrastRatio( TokenColor( color ), panel );
            if ( contrast < MinimumPlateContrast )
            {
                failures.Add( $"{role}: {contrast:F4}" );
            }
        }

        Assert.True( failures.Count == 0, $"light={light}; plate contrast must be at least {MinimumPlateContrast}: {string.Join( ", ", failures )}" );
    }

    private static ArgbColor TokenColor( SkiaSharp.SKColor color ) => new( color.Alpha, color.Red, color.Green, color.Blue );

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void TheDefaultTracksTheThemeAndAnExplicitHistoricalBlueRemainsAnOverride( bool light )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        using var context = new ChromeContext( text ) { Light = light };
        var tokens = light ? NeutralTokens.Light : NeutralTokens.Dark;

        Assert.Equal( tokens.Accent.R, context.Accent.Red );
        Assert.Equal( tokens.Accent.G, context.Accent.Green );
        Assert.Equal( tokens.Accent.B, context.Accent.Blue );
        Assert.Equal( tokens.Surface.R, context.Panel.Red );
        Assert.Equal( tokens.Surface.G, context.Panel.Green );
        Assert.Equal( tokens.Surface.B, context.Panel.Blue );

        var custom = new Rgba( 53, 132, 228 );
        Assert.True( context.SetAccent( custom ) );
        Assert.Equal( new SkiaSharp.SKColor( 53, 132, 228 ), context.Accent );
        Assert.False( context.SetAccent( custom ) );
        context.Light = !light;
        Assert.Equal( new SkiaSharp.SKColor( 53, 132, 228 ), context.Accent );
        Assert.True( context.SetAccent( null ) );
        context.Light = light;
        Assert.Equal( tokens.Accent.R, context.Accent.Red );
        Assert.Equal( tokens.Accent.G, context.Accent.Green );
        Assert.Equal( tokens.Accent.B, context.Accent.Blue );
    }

    [Theory]
    [InlineData( "default", null )]
    [InlineData( "desktop", null )]
    [InlineData( "desktop", "#ff9900" )]
    [InlineData( "#3584E4", "#ff9900" )]
    public void AccentSelectionPreservesDefaultDesktopAndCustomPrecedence( string choice, string? desktop )
    {
        using var text = new SkiaTextLayoutEngine( ComposerTests.Font( ) );
        var config = new AppConfig { Ui = new( ) { Accent = choice } };
        var app = new InteractionController( config, new ManualTimeProvider( ), text, new( 800, 600 ), Session.Create( ) );
        app.ApplyDesktopAppearance( false, desktop, false );
        Rgba? expected = choice switch
        {
            "#3584E4" => new( 53, 132, 228 ),
            "desktop" when desktop is not null => new( 255, 153, 0 ),
            _ => null
        };

        Assert.Equal( expected, app.ChromeAccent );
    }
}
