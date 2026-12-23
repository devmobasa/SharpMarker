using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// Where the ranges that <see cref="SettingRanges"/> lists by hand differ from the ranges the published schema derives from normalizing, and
/// the click steps of the hand table, which the schema does not have. The Boards page and the sliders pass their own steps. A setting that is
/// not named here has the same range in both.
/// </summary>
public sealed class SettingRangeSourceTests
{
    /// <summary>Config keeps single-precision numbers, so bounds are compared to this many places.</summary>
    private const int BoundDecimals = 6;

    private static readonly string[] Differing =
    [
        // Text boxes. Normalizing leaves both bounds open, and the hand table answers with its fallback.
        "overlay.helpBorderWidth",
        "overlay.helpFontSize",
        "overlay.helpLineHeight",
        "overlay.helpPadding",
        "overlay.statusBarDotRadius",
        "overlay.statusBarFontSize",
        "overlay.statusBarPadding",

        // Text boxes too. Normalizing keeps these to a range that the hand table does not list.
        "overlay.zoomPillFontSize",
        "overlay.zoomPillPadding",

        // Sliders. Each brings its own range, so the hand table does not list them.
        "drawing.recognitionSensitivity",
        "drawing.smoothingPasses",
        "overlay.paletteRows",
        "overlay.paletteScale",
        "overlay.spotlightDimOpacity",
        "overlay.spotlightFeather",
        "overlay.spotlightMagnification",
        "toolbar.positionX",
        "toolbar.positionY",

        // The Boards page passes its own ranges to its number boxes.
        "boards.maxCount",
        "boards.peekDelayMs",

        // Normalizing leaves the maximum open, and the hand table writes it as the largest whole number.
        "session.maxShapesPerPage"
    ];

    private static readonly Dictionary<string, decimal> StepsOtherThanOne = new( StringComparer.Ordinal )
    {
        ["clickHighlight.durationMs"] = 50m,
        ["daemon.activationDebounceMs"] = 10m,
        ["drawing.defaultThickness"] = 0.5m,
        ["drawing.eraserSize"] = 0.5m,
        ["drawing.fontWeight"] = 100m,
        ["drawing.highlighterOpacity"] = 0.05m,
        ["drawing.maxThickness"] = 0.5m,
        ["drawing.minThickness"] = 0.5m,
        ["drawing.replayStepMs"] = 50m,
        ["drawing.undoLimit"] = 10m,
        ["inputHud.displayMs"] = 100m,
        ["inputHud.fadeMs"] = 50m,
        ["overlay.laserFadeMs"] = 50m,
        ["overlay.laserHoldMs"] = 100m,
        ["overlay.noticeMs"] = 100m,
        ["overlay.paletteNoticeMs"] = 100m,
        ["overlay.toastMs"] = 100m,
        ["session.autoCompressThresholdKb"] = 10m,
        ["session.autosaveFailureBackoffMs"] = 500m,
        ["session.autosaveIdleMs"] = 500m,
        ["toolbar.scale"] = 0.1m
    };

    [Fact]
    public void OnlyTheNamedSettingsHaveAHandRangeThatDiffersFromTheDerivedOne( )
    {
        var numbers = SchemaNumbers( );

        var differing = numbers
            .Where( number => !HasDerivedRange( number ) )
            .Select( number => number.Path )
            .Order( StringComparer.Ordinal );

        var others = numbers
            .Where( number => !Differing.Contains( number.Path, StringComparer.Ordinal ) )
            .ToArray( );

        Assert.Equal( 74, numbers.Count );
        Assert.Equal( 21, Differing.Length );
        Assert.Equal( Differing.Order( StringComparer.Ordinal ), differing );
        Assert.Equal( 53, others.Length );
        Assert.All( others, AssertSameBounds );
    }

    [Fact]
    public void OnlyTheNamedSettingsHaveAClickStepOtherThanOne( )
    {
        var numbers = SchemaNumbers( );

        var steps = numbers
            .Where( number => number.Hand.Step != 1 )
            .ToDictionary( number => number.Path, number => number.Hand.Step, StringComparer.Ordinal );

        Assert.Equal( 74, numbers.Count );
        Assert.Equal( StepsOtherThanOne, steps );
    }

    private static void AssertSameBounds( SchemaNumber number )
    {
        Assert.NotNull( number.Minimum );
        Assert.NotNull( number.Maximum );
        Assert.Equal( number.Minimum.Value, Rounded( number.Hand.Min ) );
        Assert.Equal( number.Maximum.Value, Rounded( number.Hand.Max ) );
    }

    /// <summary>Whether the hand range is the derived one. A bound that normalizing leaves open equals no hand bound.</summary>
    private static bool HasDerivedRange( SchemaNumber number ) =>
        number.Minimum == Rounded( number.Hand.Min ) && number.Maximum == Rounded( number.Hand.Max );

    private static List<SchemaNumber> SchemaNumbers( )
    {
        var numbers = new List<SchemaNumber>( );
        var sections = JsonNode.Parse( ConfigurationSchema.Format( ) )!["properties"]!.AsObject( );
        foreach ( var (section, schema) in sections )
        {
            if ( schema!["properties"] is not JsonObject settings )
            {
                continue;
            }

            foreach ( var (key, setting) in settings )
            {
                if ( IsNumber( setting! ) )
                {
                    numbers.Add( new( section, key, Bound( setting!, "minimum" ), Bound( setting!, "maximum" ) ) );
                }
            }
        }

        return numbers;
    }

    /// <summary>Whether the setting's type is a number, also when it may be null.</summary>
    private static bool IsNumber( JsonNode setting )
    {
        var types = setting["type"] switch
        {
            JsonArray several => several.Select( type => type!.GetValue<string>( ) ),
            JsonValue one => [one.GetValue<string>( )],
            _ => []
        };

        return types.Any( type => type is "integer" or "number" );
    }

    private static decimal? Bound( JsonNode setting, string name )
    {
        if ( setting[name] is not { } bound )
        {
            return null;
        }

        return Rounded( bound.GetValue<decimal>( ) );
    }

    private static decimal Rounded( decimal bound ) => decimal.Round( bound, BoundDecimals );

    private sealed record SchemaNumber( string Section, string Key, decimal? Minimum, decimal? Maximum )
    {
        internal string Path => $"{Section}.{Key}";

        internal (decimal Min, decimal Max, decimal Step) Hand => SettingRanges.Of( Section, Key );
    }
}
