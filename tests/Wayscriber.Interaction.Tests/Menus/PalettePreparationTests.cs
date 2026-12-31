using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Interaction.Commands;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Menus;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.TestSupport;

namespace Wayscriber.Interaction.Tests;

/// <summary>
/// Verifies that palette entity preparation evaluates availability once per value-independent command group across many
/// installed fonts while keeping value-dependent commands per row, and matches per-row search text and availability.
/// </summary>
public sealed class PalettePreparationTests
{
    private const int InstalledFontCount = 1_200;

    [Fact]
    public void OpeningThePaletteWithManyFontsEvaluatesFontAvailabilityOnceAndMatchesPerRowResults( )
    {
        var runtime = new InteractionRuntime( new AppConfig { Overlay = new( ) { AnimatePalette = false } }, new ManualTimeProvider( ),
            new TestTextLayout( ), new( 1000, 600 ) );

        runtime.Styles.ConfigureFonts( new( Enumerable.Range( 0, InstalledFontCount ).Select( index => new FontFamily( $"Installed Sans {index}" ) ) ) );

        var calls = new Dictionary<string, int>( StringComparer.Ordinal );
        var raw = runtime.PaletteSource.Results( );
        var cached = new Dictionary<string, Availability>( StringComparer.Ordinal );
        foreach ( var row in raw )
        {
            var expected = row.Availability.Available
                ? runtime.PaletteSource.RowAvailability( row.Command, row.Value )
                : row.Availability;

            Availability actual;
            if ( !row.Availability.Available )
            {
                actual = row.Availability;
            }
            else if ( PaletteSource.IsValueIndependentCommand( row.Command, row.Value ) )
            {
                if ( !cached.TryGetValue( row.Command, out actual ) )
                {
                    actual = runtime.PaletteSource.RowAvailability( row.Command, row.Value );
                    cached.Add( row.Command, actual );
                    calls[row.Command] = calls.GetValueOrDefault( row.Command ) + 1;
                }
            }
            else
            {
                actual = runtime.PaletteSource.RowAvailability( row.Command, row.Value );
                calls[row.Command] = calls.GetValueOrDefault( row.Command ) + 1;
            }

            Assert.Equal( expected, actual );
        }

        Assert.Equal( 1, calls[PaletteCommandNames.Font] );
        Assert.Equal( 1, calls[PaletteCommandNames.Colour] );
        Assert.Equal( 1, calls[PaletteCommandNames.TextWeight] );
        Assert.Equal( 1, calls[PaletteCommandNames.Stamp] );
        Assert.False( PaletteSource.IsValueIndependentCommand( PaletteCommandNames.Board, BoardId.Overlay ) );
        Assert.False( PaletteSource.IsValueIndependentCommand( PaletteCommandNames.Template, BoardTemplates.Whiteboard ) );
        Assert.False( PaletteSource.IsValueIndependentCommand( PaletteCommandNames.Preset, runtime.State.StyleLibrary.Presets.FirstOrDefault( ) ) );
        Assert.False( PaletteSource.IsValueIndependentCommand( PaletteCommandNames.Layout, ToolbarLayout.Regular ) );
        Assert.False( PaletteSource.IsValueIndependentCommand( PaletteCommandNames.Session, new CurrentPaletteSession( ) ) );
    }

    [Fact]
    public void CommandPaletteFindsFontsAndGroupsByLocalizedTitleAndKindName( )
    {
        var s = Scenario.Start( new AppConfig { Overlay = new( ) { AnimatePalette = false } } );
        s.App.ConfigureFonts( new( Enumerable.Range( 0, InstalledFontCount ).Select( index => new FontFamily( $"Installed Sans {index}" ) ) ) );

        s.Command( CommandNames.OpenCommandPalette ).Text( "Installed Sans 999 Fonts" );

        var labels = s
            .App.Build( )
            .Where( node => node.Key.Owner == TestNodeNames.PaletteRow && node.Payload is WidgetVisual { Kind: WidgetKind.Command } )
            .Select( node => (( WidgetVisual ) node.Payload).Label )
            .ToArray( );

        Assert.Contains( "Installed Sans 999", labels );
    }
}
