using System.Collections;
using System.Globalization;
using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator.Tests;

/// <summary>Guards complete keyed catalogues, translated contract members and verbatim message arguments.</summary>
public sealed class SimplifiedChineseEditorCatalogueTests
{
    [Theory]
    [InlineData( "EditorText" )]
    [InlineData( "KeybindingsText" )]
    [InlineData( "ControlsText" )]
    [InlineData( "BoardsEditorText" )]
    [InlineData( "RenderProfilesText" )]
    [InlineData( "PresetsText" )]
    [InlineData( "ToolbarLayoutsText" )]
    [InlineData( "DocumentText" )]
    [InlineData( "BackgroundText" )]
    [InlineData( "AboutText" )]
    [InlineData( "CompanionText" )]
    [InlineData( "PositionPickerText" )]
    public void EveryMemberIsTranslatedAndKeySetsMatchEnglish( string area )
    {
        var assembly = typeof( ConfiguratorText ).Assembly;
        var contract = assembly.GetType( LocalNames.Namespace + area, throwOnError: true )!;
        var staticEnglish = contract.GetProperty( LocalNames.English, BindingFlags.Public | BindingFlags.Static );
        if ( staticEnglish?.PropertyType == contract )
        {
            var staticChinese = contract.GetProperty( LocalNames.Chinese, BindingFlags.Public | BindingFlags.Static );
            Assert.NotNull( staticChinese );
            var english = staticEnglish.GetValue( null )!;
            var chinese = staticChinese.GetValue( null )!;
            var compared = CompareArea( area, contract, english, chinese, singleClass: true );
            Assert.True( compared > 0, $"{area} compared no members." );

            return;
        }

        var legacyEnglish = Create( assembly.GetType( LocalNames.Namespace + LocalNames.English + area, throwOnError: true )! );
        var legacyChinese = Create( assembly.GetType( LocalNames.Namespace + LocalNames.Chinese + area, throwOnError: true )! );
        var legacyCompared = CompareArea( area, contract, legacyEnglish, legacyChinese, singleClass: false );
        Assert.True( legacyCompared > 0, $"{area} compared no members." );
    }

    private static int CompareArea( string area, Type contract, object english, object chinese, bool singleClass )
    {
        var compared = 0;
        var properties = singleClass
            ? contract.GetProperties( BindingFlags.Public | BindingFlags.Instance )
            : contract.GetProperties( );

        foreach ( var property in properties )
        {
            // Configuration notices are a separate translator's area, injected through its abstract base.
            if ( property.PropertyType == typeof( ConfigurationNoticesText ) )
            {
                continue;
            }

            if ( singleClass && IsSingleClassSkippedProperty( property ) )
            {
                continue;
            }

            Compare( area + "." + property.Name, property.GetValue( english ), property.GetValue( chinese ) );
            compared++;
        }

        var methods = singleClass
            ? contract.GetMethods( BindingFlags.Public | BindingFlags.Instance | BindingFlags.DeclaredOnly ).Where( method => !method.IsSpecialName )
            : contract.GetMethods( ).Where( method => method.IsAbstract && !method.IsSpecialName );

        foreach ( var method in methods )
        {
            foreach ( var variant in LocalNames.Variants )
            {
                var arguments = method.GetParameters( ).Select( parameter => Argument( parameter.ParameterType, variant ) ).ToArray( );
                var result = Assert.IsType<string>( method.Invoke( chinese, arguments ) );
                Compare( area + "." + method.Name, method.Invoke( english, arguments ), result );
                foreach ( var argument in arguments.OfType<string>( ) )
                {
                    Assert.Contains( argument, result, StringComparison.Ordinal );
                }
            }

            compared++;
        }

        return compared;
    }

    private static bool IsSingleClassSkippedProperty( PropertyInfo property ) =>
        property.Name.EndsWith( "Format", StringComparison.Ordinal ) ||
        property.DeclaringType == typeof( EditorText ) && property.Name == nameof( EditorText.LowercaseDragButton ) ||
        property.DeclaringType == typeof( ControlsText ) && property.Name == nameof( ControlsText.LowercaseLabel );

    [Fact]
    public void InvariantNumbersAndSinglePluralFormFollowTheGlossary( )
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "de-DE" );
            AssertInvariantNumbers( );
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    /// <summary>The Keybindings page's Windows note says in Chinese what the English note says, sentence for sentence, and nothing more.</summary>
    [Fact]
    public void TheWindowsShortcutNoteTranslatesTheEnglishNote( )
    {
        var english = ConfiguratorText.English.Editor.WindowsShortcutScope;
        var chinese = EditorText.SimplifiedChinese.WindowsShortcutScope;

        Assert.Equal( english.Count( character => character == '.' ), chinese.Count( character => character == '。' ) );
        Assert.Equal( "画布快捷键需要画布获得焦点。请在 Wayscriber 控制面板中设置 Windows 全局快捷键。", chinese );
    }

    private static void AssertInvariantNumbers( )
    {
        var editor = EditorText.SimplifiedChinese;
        var presets = PresetsText.SimplifiedChinese;
        Assert.Equal( "1.5%", editor.Percent( 1.5 ) );
        Assert.Equal( "1.25x", editor.AdjacentUnit( 1.25, "x" ) );
        Assert.Equal( "1.5 像素", editor.Pixels( "1.5" ) );
        Assert.Equal( "宽度 1.5 像素 · 不透明度 25%", presets.SlotSummary( 1.5f, 0.25 ) );
        Assert.Equal( "重置 1000 项设置？", ControlsText.SimplifiedChinese.ResetQuestion( 1000 ) );
        Assert.Equal( "快捷颜色 · 2 种颜色", presets.OneColor( 2 ) );
        Assert.Equal( presets.OneColor( 2 ), presets.ManyColors( 2 ) );
        var bindings = KeybindingsText.SimplifiedChinese;
        Assert.Equal( bindings.ResetOne( 2 ), bindings.ResetMany( 2 ) );
        Assert.Equal( bindings.ResetOneTaking( 2, "Ctrl+K" ), bindings.ResetManyTaking( 2, "Ctrl+K" ) );
    }

    private static object Create( Type type )
    {
        if ( type == typeof( SimplifiedChineseDocumentText ) )
        {
            return new SimplifiedChineseDocumentText( new EnglishConfigurationNoticesText( ) );
        }

        var constructor = Assert.Single( type.GetConstructors( ) );

        return constructor.Invoke( constructor.GetParameters( ).Select( parameter => parameter.DefaultValue ).ToArray( ) );
    }

    private static object Argument( Type type, int variant )
    {
        if ( type == typeof( string ) )
        {
            return LocalNames.Argument;
        }

        if ( type == typeof( IEnumerable<string> ) )
        {
            return new[] { LocalNames.Argument, LocalNames.OtherArgument };
        }

        if ( type == typeof( BuildInfo ) )
        {
            return BuildInfo.Parse( "1.2.3+" + new string( 'a', BuildInfo.RevisionLength ) );
        }

        if ( type == typeof( DragShortcutBinding ) )
        {
            var button = variant switch
            {
                0 => DragSettingNames.Left,
                1 => DragSettingNames.Right,
                _ => DragSettingNames.Middle
            };

            return new DragShortcutBinding( button, DragModifier.CtrlShift, null );
        }

        if ( type == typeof( ConnectedOutput ) )
        {
            return new ConnectedOutput( 1, "DP-1", null, "Dell", "U2720Q", new( -1920, 0, 1920, 1080 ), 1.5, null, true );
        }

        if ( type == typeof( WindowsDisplayIdentityStatus ) )
        {
            return variant switch
            {
                0 => WindowsDisplayIdentityStatus.Mirrored,
                1 => WindowsDisplayIdentityStatus.Ambiguous,
                _ => WindowsDisplayIdentityStatus.Unavailable
            };
        }

        if ( type == typeof( BindingProblem ) )
        {
            var kind = variant switch
            {
                0 => BindingProblemKind.Empty,
                1 => BindingProblemKind.CannotBind,
                _ => BindingProblemKind.UnsupportedKey
            };

            return new BindingProblem( kind, LocalNames.Argument );
        }

        if ( type == typeof( BindingIssue ) )
        {
            var ids = EnglishCommandText.Instance.Entries.Keys.Take( 2 ).ToArray( );

            return variant switch
            {
                0 => new BindingIssue( BindingIssueKind.UnknownCommand, ids[0], LocalNames.Argument ),
                1 => new BindingIssue( BindingIssueKind.UnsupportedBinding, ids[0], LocalNames.Argument ),
                _ => new BindingIssue( BindingIssueKind.Collision, ids[0], "Ctrl+Shift+K", ids[1], WinnerExplicit: true )
            };
        }

        if ( type == typeof( CommandText ) )
        {
            return EnglishCommandText.Instance;
        }

        if ( type == typeof( IReadOnlyList<CommandId> ) )
        {
            return EnglishCommandText.Instance.Entries.Keys.Take( variant == 0 ? 2 : 3 ).ToArray( );
        }

        if ( type == typeof( BoardTone ) )
        {
            return variant switch
            {
                0 => BoardTone.Light,
                1 => BoardTone.Dark,
                _ => BoardTone.Both
            };
        }

        if ( type == typeof( PresetSlot ) )
        {
            var style = new Style( new Rgba( 0, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

            return variant == 0 ? null! : new PresetSlot( Tool.Pen, style, new TextStyle( "Sans", 20 ) );
        }

        if ( type == typeof( SessionArtifacts ) )
        {
            return variant switch
            {
                0 => new SessionArtifacts( Primary: false, Backup: false, Damaged: false, Images: false, Bytes: 0 ),
                1 => new SessionArtifacts( Primary: true, Backup: false, Damaged: true, Images: false, Bytes: 2048 ),
                _ => new SessionArtifacts( Primary: true, Backup: true, Damaged: true, Images: true, Bytes: 2 * 1024 * 1024 )
            };
        }

        return Type.GetTypeCode( type ) switch
        {
            TypeCode.Int32 => variant,
            TypeCode.Single => 1.5f,
            TypeCode.Double => 1.5d,
            TypeCode.Boolean => variant != 0,
            _ => throw new InvalidOperationException( $"Add explicit argument coverage for {type}." )
        };
    }

    private static void Compare( string member, object? source, object? target )
    {
        if ( source is DragShortcutText englishDrag )
        {
            var chineseDrag = Assert.IsAssignableFrom<DragShortcutText>( target );
            CompareArea( member, typeof( DragShortcutText ), englishDrag, chineseDrag, singleClass: false );

            return;
        }

        if ( source is ColorCaptionsText englishColors )
        {
            var chineseColors = Assert.IsAssignableFrom<ColorCaptionsText>( target );
            CompareArea( member, typeof( ColorCaptionsText ), englishColors, chineseColors, singleClass: false );

            return;
        }

        if ( source is string english )
        {
            var chinese = Assert.IsType<string>( target );
            Assert.False( string.IsNullOrWhiteSpace( chinese ), member );
            if ( LocalNames.Identical.Contains( member ) )
            {
                Assert.Equal( english, chinese );
            }
            else
            {
                Assert.True( english != chinese, $"{member} is still English: {english}" );
            }

            return;
        }

        CompareEntries( member, Assert.IsAssignableFrom<IEnumerable>( source ), Assert.IsAssignableFrom<IEnumerable>( target ) );
    }

    private static void CompareEntries( string member, IEnumerable source, IEnumerable target )
    {
        var english = source.Cast<object>( ).ToArray( );
        var chinese = target.Cast<object>( ).ToArray( );
        Assert.Equal( english.Length, chinese.Length );
        var key = english[0].GetType( ).GetProperty( LocalNames.Key );
        if ( key is null )
        {
            for ( var index = 0; index < english.Length; index++ )
            {
                Compare( member, english[index], chinese[index] );
            }

            return;
        }

        var translated = chinese.ToDictionary( entry => key.GetValue( entry )! );
        Assert.True( english.Select( entry => key.GetValue( entry )! ).ToHashSet( ).SetEquals( translated.Keys ), member );
        var value = english[0].GetType( ).GetProperty( LocalNames.Value )!;
        foreach ( var entry in english )
        {
            var id = key.GetValue( entry )!;
            Compare( member + "[" + id + "]", value.GetValue( entry ), value.GetValue( translated[id] ) );
        }
    }

    private static class LocalNames
    {
        internal const string Namespace = "SharpMarker.Configurator.";

        internal const string English = "English";

        internal const string Chinese = "SimplifiedChinese";

        internal const string Key = "Key";

        internal const string Value = "Value";

        internal const string Argument = "/Keep Path/Page 2 Ctrl+Shift+K 名称";

        internal const string OtherArgument = "Other Name Alt+Escape";

        internal static readonly int[] Variants = [0, 1, 2];

        internal static readonly HashSet<string> Identical = new( StringComparer.Ordinal )
        {
            // Parameter-only readouts retain supplied tokens and diagnostic boundaries (D7/D10).
            "EditorText.DocumentNote", "EditorText.AdjacentUnit", "ControlsText.NumberWithUnit",
            "BoardsEditorText.TemplateCaption", "BackgroundText.ActionStatus",

            // Colour read-outs are invariant numbers with their unit, and a chip's tooltip joins its hex and its warning.
            "ControlsText.LightnessValue", "ControlsText.ChromaValue", "ControlsText.HueValue", "PresetsText.ChipWarning",
            // Hex syntax, key chords, progress ellipsis and absence marks are preserved by the glossary.
            "ControlsText.HexPlaceholder",
            "KeybindingsText.Waiting", "KeybindingsText.TextPlaceholder", "ToolbarLayoutsText.Absent"
        };
    }
}
