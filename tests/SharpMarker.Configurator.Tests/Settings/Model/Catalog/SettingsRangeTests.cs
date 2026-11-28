using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Every number box Settings shows offers exactly the range the configuration keeps the setting to: below its minimum or above its
/// maximum, normalizing lands on that bound, so a value the box accepts is never changed behind it and a value Config accepts can be typed.
/// The widths that keep to the other widths are checked with those at their widest, the range Settings offers for them.
/// </summary>
public sealed class SettingsRangeTests( ITestOutputHelper output )
{
    /// <summary>A box whose minimum means something of its own, so a value below it lands elsewhere.</summary>
    private static readonly HashSet<string> SpecialMinimum = new( StringComparer.Ordinal )
    {
        // Zero has the eraser follow the pen's width; a value below it keeps to the thinnest width.
        SettingsCatalogNames.Drawing + ".eraserSize"
    };

    /// <summary>A configuration whose widths are at their widest, so the widths that keep to them show their own bounds.</summary>
    private static readonly AppConfig Widest = new( )
    {
        Drawing = new( ) { MinThickness = DrawingDefaultLimits.MinimumThickness, MaxThickness = DrawingDefaultLimits.MaximumThickness }
    };

    [AvaloniaFact]
    public async Task EveryNumberBoxOffersTheRangeTheConfigurationKeeps( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            var mismatches = new List<string>( );
            var checkedBoxes = 0;
            foreach ( var section in SettingsJson.Sections )
            {
                EditorTests.SelectSection( window, section );
                var keys = SettingsJson.Serialize( new AppConfig( ), section );
                foreach ( var box in NumberBoxes( window, section, keys ) )
                {
                    checkedBoxes++;
                    var key = box.Name![(section.Length + 1)..];
                    mismatches.AddRange( Mismatches( section, key, box ) );
                }
            }

            output.WriteLine( $"checked {checkedBoxes} number boxes" );
            Assert.True( checkedBoxes > 0 );
            Assert.True( mismatches.Count == 0, string.Join( Environment.NewLine, mismatches ) );
            await Task.CompletedTask;
        } );
    }

    /// <summary>The number boxes of a section's own rows, named for the section and one of its keys.</summary>
    private static IEnumerable<NumericUpDown> NumberBoxes( Window window, string section, JsonObject keys ) => window
        .GetLogicalDescendants( )
        .OfType<NumericUpDown>( )
        .Where( box => box.Name is { } name && name.StartsWith( section + "_", StringComparison.Ordinal ) &&
                       keys.ContainsKey( name[(section.Length + 1)..] ) )
        .DistinctBy( box => box.Name );

    private static IEnumerable<string> Mismatches( string section, string key, NumericUpDown box )
    {
        var step = box.Increment;
        (decimal Offered, decimal Expected)[] probes =
        [
            (box.Minimum - step, box.Minimum), (box.Maximum + step, box.Maximum), (box.Minimum, box.Minimum), (box.Maximum, box.Maximum)
        ];

        foreach ( var (offered, expected) in probes )
        {
            if ( offered < box.Minimum && SpecialMinimum.Contains( section + "." + key ) )
            {
                continue;
            }

            // A box that already offers the whole int range has nothing beyond it to normalize.
            if ( offered is > int.MaxValue or < int.MinValue )
            {
                continue;
            }

            var kept = Normalized( section, key, offered );
            if ( Rounded( kept ) != Rounded( expected ) )
            {
                yield return $"{section}.{key}: Settings offers {box.Minimum}–{box.Maximum}; {offered} normalizes to {kept}";
            }
        }
    }

    /// <summary>What a new configuration keeps of <paramref name="value"/> written into one setting.</summary>
    private static decimal? Normalized( string section, string key, decimal value )
    {
        var settings = SettingsJson.Serialize( Widest, section );
        // A whole value is written as an integer, which an int setting takes; a float setting takes either.
        settings[key] = value == decimal.Truncate( value ) ? JsonValue.Create( ( long ) value ) : JsonValue.Create( value );

        var normalized = SettingsJson.With( Widest, section, settings ).Normalize( );
        var kept = SettingsJson.Serialize( normalized, section )[key];

        return kept is null ? null : decimal.Parse( kept.ToJsonString( ), NumberStyles.Float, CultureInfo.InvariantCulture );
    }

    /// <summary>A value at float precision: Config keeps floats, which a box shows as the decimal nearest to the binary value.</summary>
    private static decimal? Rounded( decimal? value ) => value is { } number ? Math.Round( number, 6 ) : null;
}
