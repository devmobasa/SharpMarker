using System.Reflection;

namespace SharpMarker.Architecture.Tests;

public sealed partial class SimplifiedChineseGlossaryTests
{
    [Fact]
    public void EveryAreaUsesOneTranslationForEachEnglishValueUnlessItsContextsDiffer( )
    {
        var pairs = new List<(string Member, string English, string Chinese)>( );
        foreach ( var assemblyName in LocalNames.Assemblies )
        {
            var assembly = Assembly.Load( assemblyName );
            var areas = assembly
                .GetTypes( )
                .Where( type => IsTextArea( type, LocalNames.EnglishPrefix ) );
            foreach ( var english in areas )
            {
                if ( english == typeof( SharpMarker.Config.EnglishInterfaceFontNoticeText ) )
                {
                    // Missing CJK glyphs require English-only recovery guidance; no Chinese counterpart exists.
                    continue;
                }

                var chineseName = english.FullName!.Replace( LocalNames.EnglishPrefix, LocalNames.ChinesePrefix, StringComparison.Ordinal );
                var area = assembly.GetType( chineseName, throwOnError: true )!;
                CompareArea( area.BaseType!, Create( english ), Create( area ), ( member, source, target ) => pairs.Add( (member, source, target) ) );
            }
        }

        var conflicts = InconsistentTranslations( pairs ).ToArray( );
        Assert.True( conflicts.Length == 0, string.Join( '\n', conflicts ) );
    }

    [Fact]
    public void ConsistencyGuardRejectsTwoTranslationsOfTheSameAction( )
    {
        var conflicts = InconsistentTranslations( [("Menu", "Copy", "复制"), ("Toolbar", "Copy", "拷贝")] );
        Assert.Contains( conflicts, conflict => conflict.Contains( "Copy", StringComparison.Ordinal ) );
        Assert.Empty( InconsistentTranslations( [("Arrow", "Both", "两端"), ("Capture", "Both", "两者")] ) );
    }

    private static IEnumerable<string> InconsistentTranslations( IEnumerable<(string Member, string English, string Chinese)> pairs )
    {
        var groups = pairs
            .Where( pair => pair.English.Length > 0 )
            .GroupBy( pair => pair.English, StringComparer.Ordinal );
        foreach ( var group in groups )
        {
            if ( !HasConflictingTranslations( group ) )
            {
                continue;
            }

            var examples = group
                .Distinct( )
                .Select( pair => pair.Chinese + " @ " + pair.Member );

            yield return group.Key + ": " + string.Join( "; ", examples );
        }
    }

    private static bool HasConflictingTranslations( IGrouping<string, (string Member, string English, string Chinese)> group )
    {
        if ( ContextualHomonyms.Contains( group.Key ) )
        {
            return false;
        }

        return group
            .Select( pair => pair.Chinese )
            .Distinct( StringComparer.Ordinal )
            .Skip( 1 )
            .Any( );
    }

    // Each exception is an English word with several meanings, never a wording preference.
    private static readonly HashSet<string> ContextualHomonyms = new( StringComparer.Ordinal )
    {
        "Fill", // Compact toolbar toggle versus full caption/colour control.
        "Go live", // Compact Frozen-chip action versus full notice/tray caption.
        "Blueprint", // Board template versus RGB colour name.
        "Start", // Arrow endpoint, initial board choice and service startup.
        "Background", // Drawing background versus background service.
        "Both", // Arrow endpoints versus capture destinations.
        "Cut", // Remove image rows versus move selection to clipboard.
        "Clear", // Remove a page's drawings versus remove one preset, label, shortcut or filter.
        "Reset", // Restore settings/zoom versus reset the capture image.
        "Left", // Mouse button versus the input HUD's place column.
        "Black", // Font weight versus colour.
        "Medium", // Font weight versus smoothing level.
        "Light", // The chrome's light theme versus a pen smoothing level.
        "Right", // Mouse button versus the input HUD's place column.
        "Colours", // A palette result group versus the number of colours a balanced palette makes.
        "unavailable" // A command version that could not be read versus an absent process ID or commit.
    };
}
