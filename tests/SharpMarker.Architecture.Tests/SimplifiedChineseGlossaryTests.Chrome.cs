using System.Collections;
using System.Reflection;
using SharpMarker.Domain;

namespace SharpMarker.Architecture.Tests;

public sealed partial class SimplifiedChineseGlossaryTests
{
    public static IEnumerable<object[]> ChromeAreas( )
    {
        Type[] areas =
        [
            typeof( SimplifiedChineseToolbarStylesText ), typeof( SimplifiedChinesePropertiesText ), typeof( SimplifiedChinesePopupText ),
            typeof( SimplifiedChineseCaptionsText ), typeof( SimplifiedChineseColorCaptionsText ), typeof( SimplifiedChineseStatusText ),
            typeof( SimplifiedChineseCaptureText ), typeof( SimplifiedChineseBoardsText ), typeof( SimplifiedChineseShortcutsText ),
            typeof( SimplifiedChineseMenuText ), typeof( SimplifiedChineseBoardEditorText ), typeof( SimplifiedChineseToolbarText ),
            typeof( SimplifiedChineseFontPickerText ), typeof( SimplifiedChineseCommandPanelText ), typeof( SimplifiedChineseCanvasText ),
            typeof( SimplifiedChineseRadialText ), typeof( SimplifiedChinesePickerText ), typeof( SimplifiedChinesePenFeelText ),
            typeof( SimplifiedChinesePaintText ), typeof( SimplifiedChineseHudText ), typeof( SimplifiedChineseTourText ),
            typeof( SimplifiedChineseLabelText ), typeof( SimplifiedChineseZoomText ), typeof( SimplifiedChinesePassthroughText ),
            typeof( SimplifiedChineseContextMenuText ), typeof( SimplifiedChineseDragText ), typeof( SimplifiedChineseRulerText ),
            typeof( SimplifiedChinesePromptText ), typeof( SimplifiedChineseEyedropperText ), typeof( SimplifiedChinesePanelText )
        ];
        foreach ( var area in areas )
        {
            yield return [area.Assembly.GetName( ).Name!, area.FullName!];
        }
    }

    [Theory]
    [MemberData( nameof( ChromeAreas ) )]
    public void ChromeCataloguesCoverExactlyTheEnglishKeysAndTranslateEveryValue( string assemblyName, string typeName )
    {
        var chinese = Assembly.Load( assemblyName ).GetType( typeName, throwOnError: true )!;
        var english = chinese.Assembly.GetType( typeName.Replace( LocalNames.ChinesePrefix, LocalNames.EnglishPrefix, StringComparison.Ordinal ), true )!;
        var contract = chinese.BaseType!;
        var source = AreaValues( contract, Create( english ) ).ToArray( );
        var target = AreaValues( contract, Create( chinese ) ).ToArray( );
        Assert.NotEmpty( source );
        Assert.Equal( source.Length, target.Length );
        for ( var index = 0; index < source.Length; index++ )
        {
            Assert.Equal( source[index].Member, target[index].Member );
            CompareChromeValue( source[index].Member, source[index].Value, target[index].Value );
        }
    }

    private static void CompareChromeValue( string member, object? english, object? chinese )
    {
        if ( english is string source )
        {
            var target = Assert.IsType<string>( chinese );
            Assert.False( string.IsNullOrWhiteSpace( target ) );
            Assert.True( source != target || IsInvariantChromeValue( member, source ), $"Untranslated {member}: {source}" );

            return;
        }

        if ( english is IEnumerable entries )
        {
            CompareChromeEntries( member, entries, Assert.IsAssignableFrom<IEnumerable>( chinese ) );

            return;
        }

        if ( english is null || english.GetType( ).IsPrimitive || english.GetType( ).IsEnum )
        {
            Assert.Equal( english, chinese );

            return;
        }

        Assert.NotNull( chinese );
        foreach ( var property in english.GetType( ).GetProperties( LocalNames.InstanceMembers ) )
        {
            if ( LocalNames.PreservedMembers.Contains( (property.DeclaringType!.Name, property.Name) ) )
            {
                Assert.Equal( property.GetValue( english ), property.GetValue( chinese ) );
            }
        }

        foreach ( var property in english.GetType( ).GetProperties( LocalNames.InstanceMembers ).Where( IsDisplayProperty ) )
        {
            CompareChromeValue( member + "." + property.Name, property.GetValue( english ), property.GetValue( chinese ) );
        }

        CompareChromeFields( member, english, chinese );
    }

    private static void CompareChromeFields( string member, object english, object chinese )
    {
        foreach ( var field in english.GetType( ).GetFields( BindingFlags.Instance | BindingFlags.Public ) )
        {
            if ( field.FieldType != typeof( string ) )
            {
                continue;
            }

            if ( field.Name == LocalNames.TupleFirst && member.StartsWith( LocalNames.LayoutSections, StringComparison.Ordinal ) )
            {
                Assert.Equal( field.GetValue( english ), field.GetValue( chinese ) );

                continue;
            }

            CompareChromeValue( member + "." + field.Name, field.GetValue( english ), field.GetValue( chinese ) );
        }
    }

    private static void CompareChromeEntries( string member, IEnumerable english, IEnumerable chinese )
    {
        var source = english.Cast<object>( ).ToArray( );
        var target = chinese.Cast<object>( ).ToArray( );
        Assert.Equal( source.Length, target.Length );
        if ( source.Length > 0 && source[0].GetType( ).GetProperty( LocalNames.KeyProperty ) is not null )
        {
            var values = target.ToDictionary( EntryKey, EntryValue );
            Assert.Equal( source.Select( EntryKey ).ToHashSet( ), values.Keys.ToHashSet( ) );
            foreach ( var entry in source )
            {
                CompareChromeValue( member + "[" + EntryKey( entry ) + "]", EntryValue( entry ), values[EntryKey( entry )] );
            }

            return;
        }

        for ( var index = 0; index < source.Length; index++ )
        {
            CompareChromeValue( member + "[" + index + "]", source[index], target[index] );
        }
    }

    private static bool IsInvariantChromeValue( string member, string value ) => (member, value) switch
    {
        // Paint: dimensions are numeric; the font preview sample and supplied colour hex/unit tokens stay verbatim.
        ("SharpMarker.Interaction.Localization.PaintText.BoxSize", "1 × 1" or "2 × 1" or "1 × 2" ) => true,
        ("SharpMarker.Interaction.Localization.PaintText.SliderValue", "1__glossary_argument__" or "2__glossary_argument__" ) => true,
        ("SharpMarker.Interaction.Localization.PaintText.ColorValue", "#000000" or "#00000000" ) => true,
        ("SharpMarker.Interaction.Localization.PaintText.UnitCaption", LocalNames.Argument ) => true,
        // Status and Zoom: pure numeric magnification/percent readouts have no language-bearing text.
        ("SharpMarker.Interaction.Localization.StatusText.Magnification", "1×" or "2×" ) => true,
        ("SharpMarker.Interaction.Localization.ZoomText.Percentage", "100%" or "200%" ) => true,
        // Picker: colour read-outs are invariant numbers with their unit.
        ("SharpMarker.Interaction.Localization.PickerText.LightnessValue" or "SharpMarker.Interaction.Localization.PickerText.AlphaValue", "100%" ) => true,
        ("SharpMarker.Interaction.Localization.PickerText.ChromaValue", "1.000" or "2.000" ) => true,
        ("SharpMarker.Interaction.Localization.PickerText.HueValue", "1°" or "2°" ) => true,
        // Context menu: PNG is an external file-format token.
        ("SharpMarker.Interaction.Localization.ContextMenuText.PNG", "PNG" ) => true,
        // Drag: the default binding returns its supplied label without adding a sentence.
        ("SharpMarker.Interaction.Localization.DragText.Right", LocalNames.Argument ) => true,
        ("SharpMarker.Interaction.Localization.DragText.Middle", LocalNames.Argument ) => true,
        // HUD repeat adds only a multiplier to the supplied key chord.
        ("SharpMarker.Interaction.Localization.HudText.Repeat", "__glossary_argument__ ×1" or "__glossary_argument__ ×2" ) => true,
        // Palette labels preserve supplied names and hex values; only their punctuation is shared.
        ("SharpMarker.Interaction.Localization.CommandPanelText.ContinueLabel", "__glossary_argument__ ›" ) => true,
        ("SharpMarker.Interaction.Localization.CommandPanelText.PageOnBoard", "__glossary_argument__ › __glossary_argument__" ) => true,
        ("SharpMarker.Interaction.Localization.CommandPanelText.ColourLabel", "__glossary_argument__ · __glossary_argument__" ) => true,
        // Domain's extension-property fallback preserves an unknown caller-supplied caption.
        ("SharpMarker.Domain.CaptionsText.Property.Label", LocalNames.Argument ) => true,
        _ => false
    };
}
