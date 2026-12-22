using System.Text.Json.Nodes;
using SharpMarker.Config;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Model;

/// <summary>
/// How many changes a discard would lose, as the user counts them: each setting, each command's shortcuts, and each palette, slot and preset
/// that differs from what the files hold.
/// </summary>
internal static class UnsavedChanges
{
    /// <summary>The unsaved changes of both documents. A document with an edit that no part of it shows, such as a new order, counts one.</summary>
    internal static int Count( SettingsSession session )
    {
        var count = 0;
        if ( session.Document.Dirty )
        {
            count += Math.Max( 1, Settings( session.Document.SavedConfig, session.Document.Config ) );
        }

        if ( session.Styles.Dirty )
        {
            count += Math.Max( 1, Styles( session.Styles.SavedLibrary, session.Styles.Library ) );
        }

        return count;
    }

    private static int Settings( AppConfig saved, AppConfig edited )
    {
        var count = 0;
        foreach ( var section in SettingsJson.Sections )
        {
            if ( !ReferenceEquals( SettingsJson.Value( saved, section ), SettingsJson.Value( edited, section ) ) )
            {
                count += DifferentKeys( SettingsJson.Serialize( saved, section ), SettingsJson.Serialize( edited, section ) ).Count( );
            }
        }

        return count;
    }

    private static int Styles( StyleLibrary saved, StyleLibrary edited )
    {
        var before = Json( saved );
        var after = Json( edited );

        return DifferentKeys( before, after ).Sum( key => DifferentItems( before[key], after[key] ) );
    }

    private static JsonObject Json( StyleLibrary library ) => JsonNode.Parse( StyleLibraryFingerprint.Canonical( library ) )!.AsObject( );

    private static IEnumerable<string> DifferentKeys( JsonObject before, JsonObject after ) => before
        .Concat( after )
        .Select( pair => pair.Key )
        .Distinct( StringComparer.Ordinal )
        .Where( key => !JsonNode.DeepEquals( before[key], after[key] ) );

    /// <summary>
    /// The items of a list that were changed, added or removed. An item changed in place is gone from one side and new on the other, which is
    /// one change; items that only moved are none.
    /// </summary>
    private static int DifferentItems( JsonNode? before, JsonNode? after )
    {
        if ( before is not JsonArray || after is not JsonArray )
        {
            return 1;
        }

        var saved = Texts( before.AsArray( ) );
        var edited = Texts( after.AsArray( ) );
        var kept = saved.Sum( item => Math.Min( item.Value, edited.GetValueOrDefault( item.Key ) ) );

        return Math.Max( saved.Values.Sum( ), edited.Values.Sum( ) ) - kept;
    }

    /// <summary>How many times each item is in the list; an empty slot is an item too.</summary>
    private static Dictionary<string, int> Texts( JsonArray items ) => items
        .GroupBy( item => item?.ToJsonString( ) ?? "", StringComparer.Ordinal )
        .ToDictionary( group => group.Key, group => group.Count( ), StringComparer.Ordinal );
}
