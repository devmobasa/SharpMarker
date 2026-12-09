using System.Collections.Immutable;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Layout;
using Avalonia.Media;
using SharpMarker.Configurator.Model;
using SharpMarker.Domain;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>
/// The Quick colours section of the Presets page: a card for each palette, Add palette, Restore built-in palettes and Balanced palette….
/// </summary>
internal sealed partial class PresetsPage
{
    private readonly StackPanel _palettes = new( ) { Spacing = 2 * CompanionTheme.Unit };

    private readonly WrapPanel _paletteGallery = new( ) { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };

    private readonly Button _addPalette = new( );

    private readonly Button _addBuiltIn = new( );

    private readonly TextBlock _libraryProblem = new( )
    {
        Foreground = CompanionTheme.Brushes.Danger.Foreground,
        TextWrapping = TextWrapping.Wrap,
        IsVisible = false
    };

    private ConfirmAction? _restore;

    private BalancedPaletteForm? _balanced;

    private void BuildPaletteSection( )
    {
        View.Children.Add( SettingsLayout.CardTitle( Text.Presets.QuickColors ) );
        View.Children.Add( SettingsLayout.Note( Text.Presets.QuickColorsHelp ) );

        View.Children.Add( _libraryProblem );
        View.Children.Add( _paletteGallery );
        View.Children.Add( _palettes );
        View.Children.Add( PaletteButtons( ) );
        View.Children.Add( _restore!.Prompt );
        View.Children.Add( _balanced!.View );
    }

    private StackPanel PaletteButtons( )
    {
        _addPalette.Name = PresetsNames.AddPalette;
        _addPalette.Content = Text.Presets.AddPalette;
        _addPalette.Theme = CompanionTheme.Kit.SecondaryButton;
        _addPalette.Height = SettingsTheme.ControlHeight;
        _addPalette.Click += ( _, _ ) => AddPalette( );

        // add a built-in
        _addBuiltIn.Name = PresetsNames.AddBuiltInPalette;
        _addBuiltIn.Content = Text.Presets.AddBuiltInPalette;
        _addBuiltIn.Theme = CompanionTheme.Kit.SecondaryButton;
        _addBuiltIn.Height = SettingsTheme.ControlHeight;
        _addBuiltIn.Click += ( _, _ ) => ShowBuiltInPalettes( );

        // restore and balance
        _restore = new ConfirmAction( Text.Controls, PresetsNames.RestorePalettes, Text.Presets.RestorePalettes, Text.Presets.Restore,
            SettingsTheme.ControlHeight, RestorePalettes );
        _restore.Question = Text.Presets.RestoreQuestion;
        _balanced = new BalancedPaletteForm( Text, PresetsNames.BalancedPalette, AddBalancedPalette );

        var buttons = new WrapPanel { ItemSpacing = CompanionTheme.Unit, LineSpacing = CompanionTheme.Unit };
        buttons.Children.Add( _addPalette );
        buttons.Children.Add( _addBuiltIn );
        buttons.Children.Add( _restore.Trigger );
        buttons.Children.Add( _balanced.Trigger );

        return new StackPanel { Children = { buttons } };
    }

    private void FillPalettes( ) => FillPalettes( null );

    private void FillPalettes( string? focus )
    {
        _palettes.Children.Clear( );
        _paletteGallery.Children.Clear( );
        _paletteCards.Clear( );
        var library = Library;
        for ( var index = 0; index < library.Palettes.Length; index++ )
        {
            var card = new PaletteCard( this, index, library.Palettes[index], library.Palettes.Length > 1 );
            _paletteCards.Add( card );
            _palettes.Children.Add( card.View );
            _paletteGallery.Children.Add( card.Gallery );
        }

        ShowIssues( PresetsValidation.Diagnose( library ) );
        if ( focus is not null )
        {
            FocusNamed( focus );
        }
    }

    /// <summary>Builds the palette cards again after a change of structure, then focuses the control with this name.</summary>
    internal void RebuildPalettes( string? focus )
    {
        FillPalettes( focus );
        Refresh( );
    }

    internal void DeletePalette( int index )
    {
        Edit( library => StyleEdits.DeletePalette( library, index ) );
        var last = Math.Max( 0, PaletteCount - 1 );
        RebuildPalettes( PresetsNames.PaletteName( Math.Min( index, last ), PaletteCard.NameSuffix ) );
    }

    private void AddPalette( )
    {
        Edit( StyleEdits.AddPalette );
        var added = PaletteCount - 1;
        RebuildPalettes( PresetsNames.PaletteName( added, PaletteCard.NameSuffix ) );
    }

    private void ShowBuiltInPalettes( )
    {
        var menu = new MenuFlyout( );
        foreach ( var palette in BuiltInStyles.Palettes )
        {
            var item = new MenuItem { Header = palette.Name };
            item.Click += ( _, _ ) =>
            {
                Edit( library => StyleEdits.AddBuiltInPalette( library, palette ) );
                RebuildPalettes( PresetsNames.PaletteName( PaletteCount - 1, PaletteCard.NameSuffix ) );
            };

            menu.Items.Add( item );
        }

        FlyoutBase.SetAttachedFlyout( _addBuiltIn, menu );
        FlyoutBase.ShowAttachedFlyout( _addBuiltIn );
    }

    /// <summary>A balanced palette goes into the draft as a new palette, named for its boards, and its name takes the focus.</summary>
    private void AddBalancedPalette( ImmutableArray<Rgba> colors, BoardTone tone )
    {
        Edit( library => StyleEdits.AddPalette( library, Text.Presets.BalancedPaletteName( tone ), colors ) );
        RebuildPalettes( PresetsNames.PaletteName( PaletteCount - 1, PaletteCard.NameSuffix ) );
    }

    private void RestorePalettes( )
    {
        Edit( StyleEdits.RestoreBuiltInPalettes );
        RebuildPalettes( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) );
    }

    /// <summary>Add palette stops at the limit, and Restore built-in palettes waits until a palette differs from the built-in ones.</summary>
    private void UpdatePaletteButtons( )
    {
        _addPalette.IsEnabled = PaletteCount < StyleLibraryLimits.MaximumPalettes;
        _addBuiltIn.IsEnabled = _addPalette.IsEnabled;
        if ( _balanced is not null )
        {
            _balanced.Trigger.IsEnabled = _addPalette.IsEnabled;
        }

        if ( _restore is null )
        {
            return;
        }

        _restore.Trigger.IsEnabled = !PresetsDefaults.PalettesAreBuiltIn( Library );
        if ( !_restore.Trigger.IsEnabled )
        {
            _restore.Withdraw( );
        }
    }

    /// <summary>A problem of the library as a whole, such as no palette at all, above the palettes.</summary>
    private void ShowLibraryIssue( string? message )
    {
        _libraryProblem.Text = message;
        _libraryProblem.IsVisible = message is not null;
    }
}
