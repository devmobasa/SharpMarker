using System.Collections.Immutable;
using Wayscriber.Config;
using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;
using Wayscriber.Interaction.Input;
using Wayscriber.Interaction.Localization;
using Wayscriber.Interaction.Runtime.Core;
using Wayscriber.Interaction.Runtime.Host;
using Wayscriber.Interaction.Text;
using DomainTokens = global::Wayscriber.Domain;
using FontNames = Wayscriber.Domain.FontNames;
using PropertyNames = Wayscriber.Domain.DrawingPropertyNames;

namespace Wayscriber.Interaction.Commands;

internal sealed partial class StyleCommands
{
    internal FontCatalog? Fonts => _fontWarnings.Fonts;

    internal ImmutableArray<string> RecentFonts { get; private set; } = [];

    private Outcome OpenFontPicker( ) => _owner.Chrome.TogglePanel( "fonts" );

    internal string CurrentFontFamily => _owner.Text.Active?.Controls.TextStyle.Family ??
                                         SelectionLookup
                                             .Ordered( State.Index, State.Selection )
                                             .Select( shape => FontWarnings.Family( State, shape ) )
                                             .FirstOrDefault( family => family is not null ) ??
                                         State.Session.Tools.Text.Family;

    internal bool RequiresTextStyleAdmission( string name, object? value )
    {
        if ( name == CommandNames.RepeatLastObjectAction && _owner.Repeat is { } repeat )
        {
            name = repeat.Name;
            value = repeat.Value;
        }

        if ( TextFormattingCommands.IsCommand( name ) || name is CommandNames.OpenFontPicker
            or CommandNames.SetFontFamily
            or CommandNames.CycleFontFamily
            or CommandNames.CycleFontFamilyPrevious
            or PropertyRepeatPrefix + LocalNames.FontFamily )
        {
            return true;
        }

        if ( PresetSlotCommands.TryParse( name, out var slot ) && name.StartsWith( PresetSlotCommands.ApplyPrefix, StringComparison.Ordinal ) )
        {
            return State.Selection.IsEmpty && State.StyleLibrary.PresetSlots[slot] is { Tool: Tool.Text or Tool.Arrow } preset &&
                   !string.Equals( preset.Text.Family, State.Session.Tools.Text.Family, StringComparison.OrdinalIgnoreCase );
        }

        if ( name != CommandNames.ChooseStylePreset || State.StyleLibrary.Presets.IsDefaultOrEmpty )
        {
            return false;
        }

        var index = PresetIndex( value );
        if ( index < 0 )
        {
            return false;
        }

        var family = value is Guid && State.StyleLibrary.ChosenPreset == State.StyleLibrary.Presets[index].Id
            ? (State.StyleLibrary.BeforePreset ?? State.Session.Tools).Text.Family
            : State.StyleLibrary.Presets[index].Text.Family;

        return !string.Equals( family, State.Session.Tools.Text.Family, StringComparison.OrdinalIgnoreCase );
    }

    internal void ConfigureFonts( FontCatalog fonts ) => _fontWarnings.ConfigureFonts( fonts );

    internal void CheckFonts( ) => _fontWarnings.CheckFonts( );

    internal void ReportFontWarnings( ) => _fontWarnings.ReportFontWarnings( );

    internal Outcome SetFontFamily( string requested )
    {
        if ( string.IsNullOrWhiteSpace( requested ) )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.ChooseAFontFamilyFirst );

            return Outcome.Consumed;
        }

        if ( Fonts is not { } fonts )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.FontCatalogueIsLoadingTryAgainShortly );

            return Outcome.Consumed;
        }

        var family = fonts.Find( requested );
        var missing = family is null;
        family ??= FontNames.Sans;
        var value = new PropertyValue.Text( family );
        var outcome = SetDefaultProperty( DomainTokens.DrawingPropertyNames.FontFamily, value );
        var notice = missing ? _owner.UiText.StyleNotices.FontIsUnavailableUsingSans( requested ) : _owner.UiText.StyleNotices.FontSelected( family );
        State.Notices.Tell( notice );
        var revision = State.Notices.Revision;
        var selectedText = SelectionLookup
            .Shapes( State.Index, State.Selection )
            .Any( shape => FontWarnings.Family( State, shape ) is not null );
        if ( _owner.Text.Active is null && selectedText )
        {
            outcome = outcome.Combine( ApplyProperty( DomainTokens.DrawingPropertyNames.FontFamily, value ) );
            if ( State.Notices.Revision != revision )
            {
                State.Notices.Tell( notice + " · " + State.Notices.Text );
            }
        }

        RecentFonts =
        [
            family, .. RecentFonts
                .Where( recent => !recent.Equals( family, StringComparison.OrdinalIgnoreCase ) )
                .Take( 7 )
        ];

        return outcome;
    }

    private Outcome CycleFontFamily( bool previous )
    {
        if ( Fonts is not { } fonts )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.FontCatalogueIsLoadingTryAgainShortly );

            return Outcome.Consumed;
        }

        var configured = State.Config.Drawing.FontCycle;
        var cycle = configured
            .Select( fonts.Find )
            .OfType<string>( )
            .Distinct( StringComparer.OrdinalIgnoreCase )
            .ToArray( );

        if ( cycle.Length == 0 )
        {
            var text = _owner.UiText.StyleNotices;
            State.Notices.Tell( configured.IsEmpty ? text.NoFontsConfiguredToCycleThrough : text.NoInstalledCycleFonts );

            return Outcome.Consumed;
        }

        var current = Array.FindIndex( cycle, family => family.Equals( CurrentFontFamily, StringComparison.OrdinalIgnoreCase ) );
        var next = current < 0 ? 0 : (current + (previous ? cycle.Length - 1 : 1)) % cycle.Length;
        var outcome = SetFontFamily( cycle[next] );
        if ( cycle.Length < configured.Length )
        {
            State.Notices.Tell( _owner.UiText.StyleNotices.UnavailableCycleFontsSkipped( State.Notices.Text ) );
        }

        return outcome;
    }
}

file static class LocalNames
{
    internal const string FontFamily = "fontFamily";
}

/// <summary>Tracks unavailable families across document versions and publishes deduplicated font warnings.</summary>
internal sealed class FontWarnings( InteractionRuntime owner )
{
    private AppState State => owner.State;

    internal FontCatalog? Fonts { get; private set; }

    private Document? _fontDocument;

    private string? _fontDefault;

    private readonly HashSet<string> _checkedFontFamilies = new( StringComparer.OrdinalIgnoreCase );

    private readonly List<string> _pendingFontWarnings = [];

    internal static string? Family( AppState state, Shape shape ) => (state
        .Kinds.For( shape )
        .Properties( shape )
        .Fields.FirstOrDefault( field => field.Id.Value == DrawingPropertyNames.FontFamily )
        ?.Value as PropertyValue.Text)?.Value;

    internal void ConfigureFonts( FontCatalog fonts )
    {
        var changed = !ReferenceEquals( Fonts, fonts );
        if ( changed )
        {
            State.StatusSelection.Clear( );
            _fontDocument = null;
            _fontDefault = null;
            _checkedFontFamilies.Clear( );
            _pendingFontWarnings.Clear( );
        }

        Fonts = fonts;
        if ( fonts.Error is { } error )
        {
            if ( changed )
            {
                State.Notices.Tell( fonts.Failure?.Format( owner.UiText.Configuration ) ?? error );
            }

            return;
        }

        CheckFonts( );
        ReportFontWarnings( );
    }

    internal void CheckFonts( )
    {
        if ( Fonts is not { Error: null } fonts )
        {
            return;
        }

        var document = State.Session.Document;
        if ( !ReferenceEquals( document, _fontDocument ) )
        {
            var previous = _fontDocument?.Scenes.ToHashSet( ReferenceEqualityComparer.Instance );
            foreach ( var scene in document.Scenes )
            {
                if ( previous?.Contains( scene ) == true )
                {
                    continue;
                }

                foreach ( var shape in scene.Shapes )
                {
                    if ( State
                        .Kinds.For( shape )
                        .Capabilities.HasFlag( ShapeCapabilities.Text ) )
                    {
                        CheckFamily( Family( State, shape ), fonts );
                    }
                }
            }

            _fontDocument = document;
        }

        var family = State.Session.Tools.Text.Family;
        if ( family != _fontDefault )
        {
            CheckFamily( family, fonts );
            _fontDefault = family;
        }
    }

    private void CheckFamily( string? family, FontCatalog fonts )
    {
        if ( family is not null && _checkedFontFamilies.Add( family ) && fonts.Find( family ) is null )
        {
            _pendingFontWarnings.Add( family );
        }
    }

    internal void ReportFontWarnings( )
    {
        if ( _pendingFontWarnings.Count == 0 )
        {
            return;
        }

        State.Notices.Tell( owner.UiText.StyleNotices.UnavailableFonts( string.Join( "', '", _pendingFontWarnings ), _pendingFontWarnings.Count ) );
        _pendingFontWarnings.Clear( );
    }
}

/// <summary>Whole-box formatting uses the font-family command's default, draft and selection property paths.</summary>
internal sealed class TextFormattingCommands( InteractionRuntime owner, StyleCommands styles )
{
    private TextSurface? _previewEditor;

    private Shape? _beforePreview;

    internal bool AllowsShortcut( CommandDef command, InputRouter router ) =>
        !IsDefaultTypingShortcutInactive( command ) && router.AllowsShortcut( command.Specification );

    internal IReadOnlyList<CommandDef> ActiveShortcuts( IReadOnlyList<CommandDef> matches )
    {
        if ( !matches.Any( IsDefaultTypingShortcutInactive ) )
        {
            return matches;
        }

        return matches
            .Where( command => !IsDefaultTypingShortcutInactive( command ) )
            .ToArray( );
    }

    private bool IsDefaultTypingShortcutInactive( CommandDef command ) => command.Specification.TextEditingShortcut &&
        owner.Text.Active is null && !owner.State.Config.Keybindings.ContainsKey( command.Id );

    internal bool HasEditor => owner.Text.Active is not null;

    internal TextStyle Current => owner.Text.Active?.Controls.TextStyle ?? SelectedStyle( ) ?? owner.State.Session.Tools.Text;

    private TextStyle? SelectedStyle( )
    {
        var selected = SelectionLookup
            .Ordered( owner.State.Index, owner.State.Selection )
            .FirstOrDefault( IsEditableText );

        return selected is null ? null : TextKind.Content( selected ).TextStyle;
    }

    private bool IsEditableText( Shape shape ) => styles.IsEditableShape( shape ) &&
        owner.State.Kinds.For( shape ).Capabilities.HasFlag( ShapeCapabilities.Text );

    internal static bool IsCommand( string name ) => name is CommandNames.SetTextWeight or CommandNames.ToggleTextBold or
        CommandNames.ToggleTextItalic or CommandNames.ToggleTextHalo or PaletteCommandNames.TextWeight;

    internal Outcome SetWeight( object? value )
    {
        if ( value is not int weight || !TextFormatting.Weights.Contains( weight ) )
        {
            return Outcome.Consumed;
        }

        return Apply( PropertyNames.FontWeight, new PropertyValue.Number( weight ), owner.UiText.CommandPanel.WeightName( weight ) );
    }

    internal Outcome ToggleBold( )
    {
        var weight = Current.Weight == TextFormatting.Bold ? TextFormatting.Regular : TextFormatting.Bold;
        var caption = owner.Commands.Get( CommandNames.ToggleTextBold ).StateLabel( weight != TextFormatting.Bold );

        return Apply( PropertyNames.FontWeight, new PropertyValue.Number( weight ), caption );
    }

    internal Outcome ToggleItalic( )
    {
        var italic = !Current.Italic;
        var caption = owner.Commands.Get( CommandNames.ToggleTextItalic ).StateLabel( !italic );

        return Apply( PropertyNames.FontItalic, new PropertyValue.Toggle( italic ), caption );
    }

    internal Outcome ToggleHalo( )
    {
        var halo = !Current.Halo;
        var caption = owner.Commands.Get( CommandNames.ToggleTextHalo ).StateLabel( !halo );

        return Apply( PropertyNames.TextHalo, new PropertyValue.Toggle( halo ), caption );
    }

    private Outcome Apply( string id, PropertyValue value, string notice )
    {
        var outcome = styles.SetDefaultProperty( id, value );
        owner.State.Notices.Tell( notice );
        var revision = owner.State.Notices.Revision;
        if ( owner.Text.Active is null && SelectedStyle( ) is not null )
        {
            outcome = outcome.Combine( styles.ApplyProperty( id, value ) );
            if ( owner.State.Notices.Revision != revision )
            {
                owner.State.Notices.Tell( notice + " · " + owner.State.Notices.Text );
            }
        }

        return outcome;
    }

    /// <summary>Rows never commit draft properties: clearing a preview restores its original style and preserves typed text.</summary>
    internal void Preview( (string Id, PropertyValue Value)? property )
    {
        if ( _beforePreview is { } before )
        {
            _previewEditor?.RestoreStyle( before );
        }

        if ( property is null || owner.Text.Active is not { } editor )
        {
            _beforePreview = null;
            _previewEditor = null;

            return;
        }

        _previewEditor = editor;
        _beforePreview = editor.Snapshot;
        editor.PreviewStyle( property.Value.Id, property.Value.Value );
    }
}
