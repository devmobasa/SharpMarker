using System.Globalization;
using System.Text.Json.Nodes;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Previews;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>Profiles edited as cards; unusable draft fields stay visible and keep the last usable saved value.</summary>
internal sealed partial class RenderProfilesPage : ISettingsPage
{
    private readonly ConfiguratorText _text;

    private readonly ConfigurationDocument _document;

    private readonly Action _changed;

    /// <summary>Whether the page still shows what the document holds; a page a rebuild or a load has retired writes nothing.</summary>
    private readonly Func<bool> _current;

    private readonly StackPanel _cards = new( ) { Spacing = 2 * CompanionTheme.Unit };

    private readonly ComboBox _active = new( );

    private readonly ComboBox _exportProfile = new( );

    private readonly Dictionary<string, Control> _fields = [];

    /// <summary>The row of each field that has one; the Add button stands alone and is spotlit itself.</summary>
    private readonly Dictionary<string, Control> _rows = [];

    private readonly QuietUpdate _quiet = new( );

    private int _made;

    /// <param name="current">Whether the page still belongs to the window's current build and the document's current content.</param>
    internal RenderProfilesPage( ConfigurationDocument document, Action changed, ConfiguratorText text,
        Func<StylePreviewRenderer>? renderer = null, Func<IEnumerable<string>>? palette = null, Func<bool>? current = null )
    {
        _current = current ?? (( ) => true);
        _renderer = renderer;
        _palette = palette ?? (( ) => StyleLibrary.BuiltIns.Palettes.SelectMany( item => item.Colors ).Select( color => color.ToHex( ) ));
        _text = text;
        _document = document;
        _changed = changed;
        View = SettingsLayout.Page( SettingsCatalog.Title( RenderProfileNames.Section, _text ),
            SettingsCatalog.SectionDescription( RenderProfileNames.Section, _text ) );

        View.AttachedToVisualTree += ( _, _ ) => RefreshPreviews( );
        var rows = new StackPanel( );
        rows.Children.Add( Row( RenderProfileNames.ActiveKey, ProfileChoice( _active, false ) ) );
        rows.Children.Add( Row( RenderProfileFields.Canvas, Switch( document.Config.RenderProfiles.ApplyToCanvas,
            ( config, on ) => config with { ApplyToCanvas = on } ) ) );

        rows.Children.Add( Row( RenderProfileFields.Ui, Switch( document.Config.RenderProfiles.ApplyToUi,
            ( config, on ) => config with { ApplyToUi = on } ) ) );

        rows.Children.Add( Row( RenderProfileFields.Export, ExportChoice( ) ) );
        rows.Children.Add( Row( RenderProfileNames.ExportProfileKey, ProfileChoice( _exportProfile, true ) ) );
        SettingsLayout.Separate( rows );
        View.Children.Add( SettingsLayout.CardTitle( text.Structure.Groups[StructureNames.General].Title ) );
        View.Children.Add( SettingsLayout.Card( rows ) );
        View.Children.Add( _cards );
        AddBuiltIns( );
        var add = Button( RenderProfileFields.Add, _text.Profiles.AddProfile, Add );
        _fields[RenderProfileNames.ProfilesKey] = add;
        View.Children.Add( add );
        foreach ( var profile in document.Config.RenderProfiles.Profiles )
        {
            AddCard( profile );
        }

        ShowChoices( );
        RefreshSettingMarkers( );
    }

    internal StackPanel View { get; }

    Control ISettingsPage.View => View;

    /// <summary>Reveals a profile field by key; the page takes every key it is asked for.</summary>
    bool ISettingsPage.Reveal( string key )
    {
        Reveal( key );

        return true;
    }

    string? ISettingsPage.Describe( string key, JsonNode? value ) => DescribeSetting( key, value );

    object? ISettingsPage.CaptureDrafts( ) => CaptureDrafts( );

    void ISettingsPage.RestoreDrafts( object drafts ) => RestoreDrafts( ( DraftState ) drafts );

    internal void Reveal( string field )
    {
        var control = _fields.GetValueOrDefault( field );
        var row = _rows.GetValueOrDefault( field );
        if ( _editors.Find( card => card.View.Name == field ) is { } edited )
        {
            edited.RevealEditor( );

            return;
        }

        if ( field == RenderProfileNames.ActiveKey && SelectedCardChoice( ) is { } choice && choice.FindAncestorOfType<Border>( ) is { } card )
        {
            PageScroll.BringIntoView( card, CardSampleArea( card ) );
            SettingFocus.Focus( choice );
            RowSpotlight.Show( card );

            return;
        }

        if ( control is not null )
        {
            PageScroll.BringIntoView( control );
            SettingFocus.Focus( control );
            RowSpotlight.Show( row ?? control );
        }
    }

    private static Rect? CardSampleArea( Border card )
    {
        // Reveal the header and sample even when the editor below them extends past the whole viewport.
        var swatches = card.GetVisualDescendants( ).OfType<ColorSwatchStrip>( ).FirstOrDefault( );
        var last = swatches is { IsVisible: true } ? ( Control ) swatches : card.GetVisualDescendants( ).OfType<StylePreviewImage>( ).FirstOrDefault( );
        var bottom = last?.TranslatePoint( new Point( 0, last.Bounds.Height ), card );

        return bottom is { } point ? new Rect( 0, 0, card.Bounds.Width, point.Y ) : null;
    }

    private RadioButton? SelectedCardChoice( ) => _cards
        .GetVisualDescendants( )
        .OfType<RadioButton>( )
        .FirstOrDefault( button => button is { GroupName: ProfilePickPrefix, IsChecked: true } );

    private Border Row( string key, Control control )
    {
        _fields[key] = control;
        var fallback = DescribeSetting( key, SettingsDefaults.DefaultOf( RenderProfileNames.Section, key ) );
        var built = SettingRowBuilder.Build( RenderProfileNames.Section, key, control, control, fallback, ( ) => ResetSetting( key ), _text );
        _settingMarkers[key] = built.Marker;
        _rows[key] = built.Row;

        return built.Row;
    }

    private CheckBox Switch( bool on, Func<RenderProfilesConfig, bool, RenderProfilesConfig> edit )
    {
        var control = new CheckBox { IsChecked = on, Theme = CompanionTheme.Kit.Switch, HorizontalAlignment = HorizontalAlignment.Right };
        control.IsCheckedChanged += ( _, _ ) =>
        {
            if ( !_quiet.IsRunning )
            {
                Update( config => edit( config, control.IsChecked == true ) );
            }
        };

        return control;
    }

    private ComboBox ProfileChoice( ComboBox control, bool export )
    {
        control.Width = SettingsTheme.ControlWidth;
        control.ItemTemplate = new FuncDataTemplate<Choice>( ( choice, _ ) => new TextBlock { Text = choice?.Label } );
        control.SelectionChanged += ( _, _ ) =>
        {
            if ( !_quiet.IsRunning && control.SelectedItem is Choice choice )
            {
                Update( config => export ? config with { ExportProfile = choice.Id } : config with { Active = choice.Id } );
            }
        };

        return control;
    }

    private ComboBox ExportChoice( )
    {
        var control = new ComboBox
        {
            ItemsSource = Enum.GetValues<RenderProfileExport>( ),
            SelectedItem = _document.Config.RenderProfiles.Export,
            ItemTemplate = new FuncDataTemplate<RenderProfileExport>( ( value, _ ) => new TextBlock { Text = _text.Profiles.ExportChoices[value] } ),
            Width = SettingsTheme.ControlWidth
        };

        control.SelectionChanged += ( _, _ ) =>
        {
            if ( !_quiet.IsRunning && control.SelectedItem is RenderProfileExport value )
            {
                Update( config => config with { Export = value } );
            }
        };

        return control;
    }

    private void ShowChoices( )
    {
        var config = _document.Config.RenderProfiles;
        List<Choice> choices =
        [
            new( RenderProfileNames.Normal, _text.Profiles.BuiltIns[RenderProfileNames.Normal] ),
            new( RenderProfileNames.Print, _text.Profiles.BuiltIns[RenderProfileNames.Print] ),
            new( RenderProfileNames.HighContrast, _text.Profiles.BuiltIns[RenderProfileNames.HighContrast] )
        ];

        choices.AddRange( config.Profiles.Select( profile => new Choice( profile.Id, profile.Name.Length == 0 ? profile.Id : profile.Name ) ) );
        _quiet.Run( ( ) => SelectChoices( choices, config ) );
    }

    /// <summary>Lists <paramref name="choices"/> in both profile choices and selects the starting and the export profile.</summary>
    private void SelectChoices( List<Choice> choices, RenderProfilesConfig config )
    {
        _active.ItemsSource = choices;
        _exportProfile.ItemsSource = choices;
        _active.SelectedItem = choices.First( choice => choice.Id == config.StartingId( _document.Config.Overlay.ColorProfile ) );
        _exportProfile.SelectedItem = choices.First( choice => choice.Id == (config.ExportProfile ?? RenderProfileNames.Normal) );
        ShowActiveCards( );
    }

    private void Add( )
    {
        var config = _document.Config.RenderProfiles;
        var number = 1;
        while ( config.Contains( RenderProfileFields.Prefix + number.ToString( CultureInfo.InvariantCulture ) ) )
        {
            number++;
        }

        var profile = new RenderProfileConfig
        {
            Id = RenderProfileFields.Prefix + number.ToString( CultureInfo.InvariantCulture ),
            Name = SavedNames.Profile( number )
        };

        Update( value => value with { Profiles = value.Profiles.Add( profile ) } );
        AddCard( profile, editing: true );
    }

    private void AddCard( RenderProfileConfig profile, bool editing = false )
    {
        var card = new ProfileCard( this, profile, _made++ );
        _editors.Add( card );
        _cards.Children.Add( card.View );
        card.SetEditing( editing );
        card.ShowActive( ActiveProfile( ) );
        if ( editing )
        {
            card.FocusName( );
        }
    }

    private void Update( Func<RenderProfilesConfig, RenderProfilesConfig> edit )
    {
        // A card's text boxes report their text a moment after it is set, so a card a rebuild or a load has retired can still report. It
        // no longer shows what the document holds, and writing its draft would put a stale profile back.
        if ( !_current( ) )
        {
            return;
        }

        _document.Update( config => config with { RenderProfiles = edit( config.RenderProfiles ) } );
        ShowChoices( );
        RefreshSettingMarkers( );
        RetryTakenIds( );
        _changed( );
    }

    private static Button Button( string name, string label, Action action )
    {
        var button = new Button { Name = name, Content = label, Theme = CompanionTheme.Kit.SecondaryButton, Height = SettingsTheme.ControlHeight };
        button.Click += ( _, _ ) => action( );

        return button;
    }

    private sealed record Choice( string Id, string Label );
}
