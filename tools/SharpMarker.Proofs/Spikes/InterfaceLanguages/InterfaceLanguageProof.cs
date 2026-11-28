using System.Diagnostics;
using System.Globalization;
using System.Security.Cryptography;
using System.Text;
using System.Text.Json;
using System.Text.Json.Nodes;
using HarfBuzzSharp;
using SharpMarker.Domain;
using SharpMarker.Rendering;
using SharpMarker.Tooling;
using SkiaSharp;
using SkiaSharp.HarfBuzz;

namespace SharpMarker.Proofs.Spikes.InterfaceLanguages;

/// <summary>Headless Phase 0: real engine layouts, explicit language hints and offline font subsetting.</summary>
internal static class InterfaceLanguageProof
{
    internal static readonly Proof Proof = new( "spike", "interface-languages", "Offline font subsets and Chinese text layouts.",
        [LocalNames.Reference, I18nOptions.Font, LocalNames.PrimaryFont, LocalNames.SurfaceOption, LocalNames.ModeOption],
        [I18nOptions.FaceIndex], [], Run );

    private static Task<JsonObject> Run( ProofOptions options, CancellationToken cancellation )
    {
        cancellation.ThrowIfCancellationRequested( );
        var sample = Sample( File.ReadAllText( options.Arguments.Require( LocalNames.Reference ) ) );
        var text = string.Join( '\n', sample ) + "\n" + LocalNames.GlyphProbe;
        File.WriteAllText( Path.Combine( options.Output, LocalNames.SampleText ), text );
        var index = uint.Parse( options.Arguments.Optional( I18nOptions.FaceIndex ) ?? "0", CultureInfo.InvariantCulture );
        var source = options.Arguments.Require( I18nOptions.Font );
        var subset = FontSubset.Create( source, index, text );
        File.WriteAllBytes( Path.Combine( options.Output, LocalNames.SubsetFile ), subset );
        var primary = File.ReadAllBytes( options.Arguments.Require( LocalNames.PrimaryFont ) );
        var measured = Measure( sample, primary, subset, options );
        var forms = GlyphForms( subset );

        return Task.FromResult( new JsonObject
        {
            [LocalNames.OwnedCompositor] = false,
            [LocalNames.PhysicalDesktop] = false,
            [LocalNames.Labels] = sample.Length,
            [LocalNames.SubsetBytes] = subset.Length,
            [LocalNames.SourceSha256] = Hash( File.ReadAllBytes( source ) ),
            [LocalNames.SubsetSha256] = Hash( subset ),
            [LocalNames.ReferenceSha256] = Hash( File.ReadAllBytes( options.Arguments.Require( LocalNames.Reference ) ) ),
            [LocalNames.Measurements] = measured,
            [LocalNames.GlyphForms] = forms
        } );
    }

    private static string[] Sample( string toml ) => toml
        .Split( '\n' )
        .Where( line => line.StartsWith( '"' ) && line.Contains( LocalNames.Separator, StringComparison.Ordinal ) )
        .Select( line => line[(line.IndexOf( LocalNames.Separator, StringComparison.Ordinal ) + LocalNames.Separator.Length)..] )
        .Select( value => JsonSerializer.Deserialize<string>( value )! )
        .Where( value => value.Length <= LocalNames.MaximumLabelCharacters && value.EnumerateRunes( ).Any( IsHan ) )
        .Take( LocalNames.HelpLabels )
        .ToArray( );

    private static bool IsHan( Rune rune ) => rune.Value is >= LocalNames.FirstHan and <= LocalNames.LastHan;

    private static JsonArray Measure( string[] sample, byte[] primary, byte[] subset, ProofOptions options )
    {
        Proof.Require( sample.Length == LocalNames.HelpLabels, "The Help workload must contain 215 real translated labels." );
        var surface = options.Arguments.Require( LocalNames.SurfaceOption );
        var mode = options.Arguments.Require( LocalNames.ModeOption );
        Proof.Require( surface is LocalNames.Help or LocalNames.Palette, "Surface must be help or palette." );
        Proof.Require( mode is LocalNames.System or LocalNames.Fixture, "Mode must be system or fixture." );
        var labels = surface == LocalNames.Help ? sample : sample.Take( LocalNames.PaletteLabels ).ToArray( );
        ReadOnlyMemory<byte>? fallback = null;
        if ( mode == LocalNames.Fixture )
        {
            fallback = subset;
        }

        using var engine = new SkiaTextLayoutEngine( primary, fallbackFont: fallback );
        var results = new JsonArray
        {
            Layouts( engine, labels, mode, surface )
        };

        using var hanPrimary = new SkiaTextLayoutEngine( subset, fallbackFont: subset );
        var first = hanPrimary.Layout( LocalNames.GlyphProbe, LocalNames.Style, null, LocalNames.Chinese );
        var other = hanPrimary.Layout( LocalNames.GlyphProbe, LocalNames.Style, null, LocalNames.Japanese );
        Proof.Require( !ReferenceEquals( first, other ), "Language belongs to the layout cache key even when the primary covers Han." );
        Proof.Require( hanPrimary.FallbackMatches == 0, "Primary Han probe must not use fallback." );

        return results;
    }

    private static JsonObject Layouts( SkiaTextLayoutEngine engine, string[] sample, string mode, string surface )
    {
        var cold = Timed( engine, sample );
        var coldMatches = engine.FallbackMatches;
        var warm = Timed( engine, sample );
        Proof.Require( engine.FallbackMatches == coldMatches, "Warm cached labels perform no additional matches." );
        var beforeSwitch = engine.FallbackMatches;
        Timed( engine, sample, LocalNames.Japanese );
        var switchMatches = engine.FallbackMatches - beforeSwitch;
        var switched = Timed( engine, sample );
        var retained = engine.Usage;
        var faces = engine.FaceUsage;
        for ( var index = 0; index < LocalNames.RepeatedSwitches; index++ )
        {
            Timed( engine, sample, LocalNames.Japanese );
            Timed( engine, sample );
        }

        Proof.Require( retained == engine.Usage && faces == engine.FaceUsage, "Repeated switches retain a bounded pair of cache populations." );

        return new JsonObject
        {
            [LocalNames.Mode] = mode,
            [LocalNames.Surface] = surface,
            [LocalNames.ColdMs] = cold.Milliseconds,
            [LocalNames.WarmMs] = warm.Milliseconds,
            [LocalNames.ColdAllocatedBytes] = cold.Bytes,
            [LocalNames.WarmAllocatedBytes] = warm.Bytes,
            [LocalNames.ColdMatches] = coldMatches,
            [LocalNames.WarmMatches] = 0,
            [LocalNames.SwitchMatches] = switchMatches,
            [LocalNames.SwitchBackMs] = switched.Milliseconds,
            [LocalNames.LayoutCacheEntries] = engine.Usage.Entries,
            [LocalNames.LayoutCacheBytes] = engine.Usage.Bytes,
            [LocalNames.FaceCacheEntries] = engine.FaceUsage.Entries
        };
    }

    private static (double Milliseconds, long Bytes) Timed( SkiaTextLayoutEngine engine, string[] labels, string language = LocalNames.Chinese )
    {
        var bytes = GC.GetAllocatedBytesForCurrentThread( );
        var start = Stopwatch.GetTimestamp( );
        foreach ( var label in labels )
        {
            var layout = engine.Layout( label, LocalNames.Style, null, language );
            Proof.Require( layout.Size.Width > 0, "Every sample label must lay out." );
        }

        return (Stopwatch.GetElapsedTime( start ).TotalMilliseconds, GC.GetAllocatedBytesForCurrentThread( ) - bytes);
    }

    private static JsonObject GlyphForms( byte[] subset )
    {
        using var data = SKData.CreateCopy( subset );
        using var face = SKTypeface.FromData( data );
        using var font = new SKFont( face, LocalNames.FontSize );
        using var shaper = new SKShaper( face );
        var chinese = Glyphs( shaper, font, LocalNames.Chinese );
        var japanese = Glyphs( shaper, font, LocalNames.Japanese );
        Proof.Require( chinese.All( glyph => glyph != 0 ) && japanese.All( glyph => glyph != 0 ), "Probe has no missing glyphs." );
        Proof.Require( !chinese.SequenceEqual( japanese ), "Retained locl data must select different Han forms." );

        return new JsonObject
        {
            [LocalNames.Chinese] = JsonSerializer.SerializeToNode( chinese ),
            [LocalNames.Japanese] = JsonSerializer.SerializeToNode( japanese )
        };
    }

    private static uint[] Glyphs( SKShaper shaper, SKFont font, string language )
    {
        using var buffer = new HarfBuzzSharp.Buffer( );
        buffer.AddUtf16( LocalNames.GlyphProbe );
        buffer.GuessSegmentProperties( );
        buffer.Language = new Language( language );
        buffer.Direction = Direction.LeftToRight;

        return shaper.Shape( buffer, font ).Codepoints;
    }

    private static string Hash( byte[] bytes ) => Convert.ToHexStringLower( SHA256.HashData( bytes ) );
}

file static class LocalNames
{
    internal const string Reference = "--reference";

    internal const string PrimaryFont = "--primary-font";

    internal const string SampleText = "sample.txt";

    internal const string SubsetFile = "sample.otf";

    internal const string Separator = " = ";

    internal const string GlyphProbe = "骨直令";

    internal const int HelpLabels = 215;

    internal const int PaletteLabels = 20;

    internal const int MaximumLabelCharacters = 80;

    internal const int FirstHan = 0x3400;

    internal const int LastHan = 0x9fff;

    internal const string SurfaceOption = "--surface";

    internal const string ModeOption = "--mode";

    internal const string Chinese = "zh-CN";

    internal const string Japanese = "ja";

    internal const int FontSize = 14;

    internal static readonly TextStyle Style = new( "sans-serif", FontSize );

    internal const string System = "system";

    internal const string Fixture = "fixture";

    internal const string Mode = "mode";

    internal const string ColdMs = "cold_ms";

    internal const string WarmMs = "warm_ms";

    internal const string ColdAllocatedBytes = "cold_allocated_bytes";

    internal const string WarmAllocatedBytes = "warm_allocated_bytes";

    internal const string ColdMatches = "cold_matches";

    internal const string WarmMatches = "warm_matches";

    internal const string Surface = "surface";

    internal const string Help = "help";

    internal const string Palette = "palette";

    internal const int RepeatedSwitches = 10;

    internal const string LayoutCacheBytes = "layout_cache_bytes";

    internal const string SwitchMatches = "switch_matches";

    internal const string SwitchBackMs = "switch_back_ms";

    internal const string LayoutCacheEntries = "layout_cache_entries";

    internal const string FaceCacheEntries = "face_cache_entries";

    internal const string OwnedCompositor = "owned_compositor";

    internal const string PhysicalDesktop = "physical_desktop";

    internal const string Labels = "labels";

    internal const string SubsetBytes = "subset_bytes";

    internal const string SourceSha256 = "source_sha256";

    internal const string SubsetSha256 = "subset_sha256";

    internal const string ReferenceSha256 = "reference_sha256";

    internal const string Measurements = "measurements";

    internal const string GlyphForms = "glyph_forms";
}
