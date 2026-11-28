using System.Collections.Frozen;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>One key list and one construction for Touch; each language supplies only a flat string table.</summary>
public abstract class TouchSettingsText
{
    public enum Key
    {
        Title, Description, Gestures, GesturesDescription, Experimental, Undo, UndoDescription, Redo, RedoDescription,
        FingerDrawing, FingerDrawingDescription, NextOpen, Always, UnlessPenNearby, Never, TouchpadPinch, TouchpadPinchDescription
    }

    protected TouchSettingsText( IReadOnlyDictionary<Key, string> strings, Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Entries = ReadWords( strings, transform );

        Captions = BuildCaptions( Entries );
        Sections = BuildSections( Entries );
        Settings = BuildSettings( Entries );
        Choices = BuildChoices( Entries );
    }

    internal IReadOnlyDictionary<Key, string> Entries { get; }

    internal IReadOnlyDictionary<string, string> Captions { get; }

    internal IReadOnlyDictionary<string, SectionText> Sections { get; }

    internal IReadOnlyDictionary<string, SettingText> Settings { get; }

    internal IReadOnlyDictionary<string, string> Choices { get; }

    private static FrozenDictionary<Key, string> ReadWords( IReadOnlyDictionary<Key, string> strings, Func<string, string> transform ) =>
        Enum.GetValues<Key>( )
            .ToFrozenDictionary( key => key, key => transform( strings[key] ) );

    private static FrozenDictionary<string, string> BuildCaptions( IReadOnlyDictionary<Key, string> words )
    {
        var captions = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [TouchNames.Section] = words[Key.Title],
            [TouchNames.TouchpadPinch] = words[Key.TouchpadPinch],
            [TouchNames.Gestures] = words[Key.Gestures],
            [TouchNames.TwoFingerTapUndo] = words[Key.Undo],
            [TouchNames.ThreeFingerTapRedo] = words[Key.Redo],
            [TouchNames.FingerDrawing] = words[Key.FingerDrawing]
        };

        return captions.ToFrozenDictionary( StringComparer.Ordinal );
    }

    private static FrozenDictionary<string, SectionText> BuildSections( IReadOnlyDictionary<Key, string> words )
    {
        var sections = new Dictionary<string, SectionText>( StringComparer.Ordinal )
        {
            [TouchNames.Section] = new( words[Key.Title], words[Key.Description] )
        };

        return sections.ToFrozenDictionary( StringComparer.Ordinal );
    }

    private static FrozenDictionary<string, SettingText> BuildSettings( IReadOnlyDictionary<Key, string> words )
    {
        var settings = new Dictionary<string, SettingText>( StringComparer.Ordinal )
        {
            [TouchNames.TouchpadPinchPath] = new( words[Key.TouchpadPinchDescription] ),
            [TouchNames.GesturesPath] = new( words[Key.GesturesDescription], Note: words[Key.Experimental] ),
            [TouchNames.TwoFingerTapUndoPath] = new( words[Key.UndoDescription] ),
            [TouchNames.ThreeFingerTapRedoPath] = new( words[Key.RedoDescription] ),
            [TouchNames.FingerDrawingPath] = new( words[Key.FingerDrawingDescription], Note: words[Key.NextOpen] )
        };

        return settings.ToFrozenDictionary( StringComparer.Ordinal );
    }

    private static FrozenDictionary<string, string> BuildChoices( IReadOnlyDictionary<Key, string> words )
    {
        var choices = new Dictionary<string, string>( StringComparer.Ordinal )
        {
            [TouchNames.Always] = words[Key.Always],
            [TouchNames.UnlessPenNearby] = words[Key.UnlessPenNearby],
            [TouchNames.Never] = words[Key.Never]
        };

        return choices.ToFrozenDictionary( StringComparer.Ordinal );
    }
}
