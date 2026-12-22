using System.Text;
using System.Text.RegularExpressions;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>Walks the complete Settings shell and companion windows with the English golden's six-channel traversal.</summary>
public partial class SettingsPseudoLocaleTests
{
    protected virtual bool IsChinese => false;

    private ConfiguratorText SelectedText => SelectText( );

    private ConfiguratorText SelectText( )
    {
        if ( IsChinese )
        {
            return ConfiguratorLanguages.Shipped.Resolve( UiLanguageNames.SimplifiedChinese, new( ) );
        }

        return ConfiguratorTestText.Pseudo( );
    }

    private ConfiguratorLanguages SelectedLanguages => IsChinese ? ConfiguratorLanguages.Shipped : ConfiguratorTestText.SwitchLanguages( SelectedText );

    private static bool ContainsHan( string value ) => value.EnumerateRunes( ).Any( rune => rune.Value is >= 0x3400 and <= 0x9fff );

    // Chinese joins the parts of an accessible name with a full-width comma.
    private const char SavedNameSeparator = '，';

    private readonly HashSet<string> _leaks = new( StringComparer.Ordinal );

    private readonly HashSet<string> _savedNames = new( StringComparer.Ordinal );

    private readonly HashSet<string> _templatedValues = new( StringComparer.Ordinal );

    // Physical key spellings, recorder previews and the shortcut editor's add/separator glyphs are invariant.
    private const string ChordPattern = @"\A(?:(?:Ctrl|Shift|Alt|Super)\+)*(?:[A-Z0-9]|F(?:[1-9]|1[0-9]|2[0-4])|Tab|Enter|Escape|Space|" +
        @"Backspace|Delete|Insert|Home|End|PageUp|PageDown|Arrow(?:Left|Right|Up|Down)|Left|Right|Up|Down|" +
        @"Ctrl|Shift|Alt|Super|Menu|Mouse[4-9]|Middle|LMB|RMB|MMB|Stylus Primary|Stylus Secondary|…|[_+/,.;\[\]\\'`=\-])\z";

    // Numeric readouts retain invariant digits and their established engineering units.
    private const string NumberPattern = @"\A[−-]?\d+(?:\.\d+)?(?: ?(?:%|px|pt|ms|s|MiB|x|°))?\z";

    // Colour literals are stored values, not captions.
    private const string ColorPattern = @"\A#[0-9a-fA-F]{6}(?:[0-9a-fA-F]{2})?\z";

    // The golden normalizes this test's temporary paths; the picker fixture's file name also remains verbatim.
    private const string PathPattern = @"\A(?:<config>(?:/[^\r\n]*)?|sample\.png)\z";

    // Product identity, readable endonyms and the bilingual recovery title deliberately remain verbatim.
    private const string IdentityPattern = @"\A(?:Wayscriber|wayscriber\.com|English|简体中文|Language / 语言)\z";

    // Only the fixed build snapshot supplied to this probe is accepted.
    private const string BuildPattern = @"\A(?:1\.2\.3(?:\+0123456789abcdef0123456789abcdef01234567)?|0123456789abcdef0123456789abcdef01234567|0123456)\z";

    // ContentPresenter.Content also exposes these persisted choice names behind a translated DataTemplate.
    // Only that data channel is exempt: Text, tooltip, placeholder and accessibility captions must still be selected.
    private const string StoredChoicePattern = @"\A(?:Information|Full|Regular|BottomLeft|Normal|TopLeft|Transparent|" +
        @"Arrow|default|Ellipse|Line|off|Pen|Rectangle|red|Standard|png|SIGUSR1|BottomCenter|Top|Auto|CustomTemplate|Screen|Viewport|Object|Secure|" +
        @"Round|Ink|auto|Hidden|Keep|Automatic|White|EvenSteps|HardCut|Rocket|panel|meter|stepper|always|unlessPenNearby|never|" +
        @"bottomLeft|bottomRight|topCenter|untilRestart|untilNextOpening|untilChanged)\z";

    // Exact key/command tokens quoted from this probe's deliberately invalid user input remain verbatim.
    private const string InputPattern = @"\A(?:Nonsense|unknown\.command)\z";

    [AvaloniaFact]
    [Trait( "Category", "Linux" )]
    public async Task EverySectionAndSearchResultUsesTheSelectedSnapshot( )
    {
        await WithWindow( host =>
        {
            var sections = EditorTests.Sections( host.Window ).Items
                .OfType<ListBoxItem>( )
                .Select( item => item.Tag )
                .OfType<string>( )
                .ToArray( );
            Assert.Equal( 21, sections.Length );
            // A page in tabs is probed a tab at a time, and the Overlay page once more with the status bar's look unfolded.
            foreach ( var section in sections )
            {
                EditorTests.SelectSection( host.Window, section );
                EditorTests.ForEachTab( host.Window, section, tab => Probe( host, tab is null ? section : section + " " + tab ) );
            }

            EditorTests.OpenSetting( host.Window, ConfiguratorSections.Overlay, StatusBarNames.PaddingKey );
            Probe( host, "overlay status look" );

            var queries = new[] { "language", "halo", "pen", "layout", "board", "pdf", "save", "" }
                .Concat( sections.Select( section => ConfiguratorText.English.Settings.Title( section ) ) )
                .Append( "no matching setting xyz" );
            var search = host.Find<TextBox>( EditorNames.SettingsSearch );
            foreach ( var query in queries )
            {
                host.Type( search.Name!, query );
                Probe( host, "Search " + query );
            }

            return Task.CompletedTask;
        } );
        Verify( );
    }

    private Task WithWindow( Func<PresetsTestHost, Task> action, string? section = null, string? rawStyles = null )
    {
        var text = SelectedText;
        var languages = new ConfiguratorLanguages( new Dictionary<string, Func<ConfiguratorText>> { [UiLanguageNames.English] = ( ) => text } );
        if ( IsChinese )
        {
            languages = ConfiguratorLanguages.Shipped;
        }


        AppConfig? config = null;
        if ( IsChinese )
        {
            config = new( ) { Ui = new( ) { Language = UiLanguageNames.SimplifiedChinese } };
        }

        return PresetsTestHost.Run( action, PresetsTestHost.Seeded( ), section: section, rawStyles: rawStyles,
            text: text, languages: languages, initialConfig: config );
    }

    private void Probe( PresetsTestHost host, string scope )
    {
        host.Window.UpdateLayout( );
        RememberNames( host );
        RememberTemplatedValues( host.Window );
        var rows = new StringBuilder( );
        SettingsEnglishGoldenTests.Capture( rows, scope, host.Window, host.Paths.StateDirectory );
        var page = host.Find<ScrollViewer>( EditorNames.SettingsPage );
        SettingsEnglishGoldenTests.ExtraControl( rows, scope, ( Control ) page.Content!, host.Paths.StateDirectory );
        Inspect( rows );
    }

    private void ProbeControl( string scope, Control control, string path )
    {
        RememberTemplatedValues( control );
        var rows = new StringBuilder( );
        SettingsEnglishGoldenTests.ExtraControl( rows, scope, control, path );
        Inspect( rows );
    }

    private void RememberNames( PresetsTestHost host )
    {
        // Match exact values from the edited documents, including user-created names and font families, never arbitrary words.
        _savedNames.UnionWith( host.Document.Config.Boards.Templates.Select( template => template.Name ) );
        _savedNames.UnionWith( host.Document.Config.Boards.Templates.Select( template => template.Id ) );
        _savedNames.UnionWith( BoardsConfig.Shipped.Select( board => board.Id ) );
        _savedNames.UnionWith( host.Document.Config.RenderProfiles.Profiles.Select( profile => profile.Name ) );
        _savedNames.UnionWith( host.Document.Config.Drawing.FontCycle );
        _savedNames.Add( host.Document.Config.Drawing.FontFamily );
        _savedNames.UnionWith( host.Library.Palettes.Select( palette => palette.Name ) );
        _savedNames.UnionWith( host.Library.Palettes.SelectMany( palette => palette.Labels ?? [] ) );
        _savedNames.UnionWith( host.Library.Presets.Select( preset => preset.Name ) );
    }

    private void RememberTemplatedValues( Control root )
    {
        _templatedValues.Clear( );
        var controls = root
            .GetSelfAndVisualDescendants( )
            .OfType<ContentControl>( );
        foreach ( var control in controls )
        {
            if ( control is { IsEffectivelyVisible: true, Content: string value, ContentTemplate: not null } )
            {
                _templatedValues.Add( value );
            }
        }
    }

    private void Inspect( StringBuilder rows )
    {
        var lines = rows
            .ToString( )
            .Split( '\n', StringSplitOptions.RemoveEmptyEntries );
        Assert.NotEmpty( lines );
        foreach ( var line in lines )
        {
            var parts = line.Split( " | ", 3, StringSplitOptions.None );
            var value = parts[^1];
            if ( !IsSelected( value ) && !IsException( parts[1], value ) )
            {
                _leaks.Add( line );
            }
        }
    }

    private bool IsSelected( string value ) => IsChinese ? ContainsHan( value ) : value.StartsWith( "[!! ", StringComparison.Ordinal ) &&
        value.EndsWith( " !!]", StringComparison.Ordinal );

    /// <summary>What a screen reader calls a colour: its saved label, the palette's saved name and its value, with no caption of ours.</summary>
    private bool IsSavedColorName( string value )
    {
        var parts = value.Split( SavedNameSeparator );

        return Matches( parts[^1], ColorPattern ) && parts.All( part => IsSavedName( part ) || Matches( part, ColorPattern ) );
    }

    private bool IsSavedName( string value ) => Matches( value, @"\A(?:" + string.Join( '|', _savedNames.Select( Regex.Escape ) ) + @")\z" );

    private bool IsException( string channel, string value ) =>
        IsChordSequence( value ) || Matches( value, InvariantSymbolPattern ) || Matches( value, NumberPattern ) || Matches( value, ColorPattern ) ||
        Matches( value, PathPattern ) || Matches( value, IdentityPattern ) || Matches( value, BuildPattern ) ||
        channel == "Content" && _templatedValues.Contains( value ) && Matches( value, StoredChoicePattern ) ||
        Matches( value, InputPattern ) || IsSavedName( value ) || channel == "Name" && IsSavedColorName( value );

    // Format names, signal names, colour-format examples, engineering units and geometric control symbols retain their spelling.
    private const string InvariantSymbolPattern = @"\A(?:PNG|SIGUSR1|#rrggbb|%|°|pt|px|KiB|MiB|—|×|⋯|[0-9]+×)\z";

    private static bool IsChordSequence( string value ) =>
        value.Split( ", ", StringSplitOptions.None ).All( chord => Matches( chord, ChordPattern ) );

    private static bool Matches( string value, string pattern ) => Regex.IsMatch( value, pattern, RegexOptions.CultureInvariant );

    private void Verify( ) => Assert.True( _leaks.Count == 0, "Untranslated visible text:\n" + string.Join( '\n', _leaks.Order( ) ) );
}
