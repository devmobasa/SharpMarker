using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Configurator.Model;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator;

/// <summary>What the window gives <see cref="SaveFlow"/>, and what stays usable while a save is written.</summary>
public sealed partial class EditorWindow
{
    /// <summary>Saving, reading again and closing, with the save bar that shows them.</summary>
    internal SaveFlow Saving { get; }

    internal Task DrainSaveForOwnerExitAsync( ) => Saving.DrainForOwnerExitAsync( );

    private SaveHost SaveHost( ) => new( this, ( ) => _text, _session, DraftProblems, ( ) => ValidateToggleShortcutDraft( ),
        ShowProblem, ( ) => _interfaceFontMessage, ( ) => ResetAll( ).View, ValidateLocationsAsync, ( ) => _languageSwitch,
        ApplySavedLanguage, ShowRead, RefreshStatus );

    /// <summary>What is wrong with each draft that the settings could not take: a toggle shortcut that is not one, and the pages' own drafts.</summary>
    private ImmutableArray<SaveProblem> DraftProblems( )
    {
        var problems = _pages.Values.SelectMany( page => page.DraftProblems );
        if ( !IsToggleShortcutDraftValid( ) )
        {
            problems = problems.Append( new( _text.Background.ShortcutInvalid, ToggleShortcut.Section, ToggleShortcut.Key ) );
        }

        return [.. problems];
    }

    /// <summary>Opens the page a problem is on, leaving the search, and brings the problem into view.</summary>
    private void ShowProblem( SaveProblem problem )
    {
        _search.Clear( );
        ShowSection( problem.Section );
        UpdateLayout( );
        _ = RevealSetting( problem.Section, problem.Key ) || _pages.GetValueOrDefault( _section )?.Reveal( problem.Key ) == true;
    }

    /// <summary>The style library an embedder did not supply: the file beside the settings file, which the application replaces with its own.</summary>
    private static StyleLibraryDocument DefaultStyles( ConfigurationDocument document ) =>
        new( new StyleLibraryStore( Path.Combine( Path.GetDirectoryName( document.WritePath ) ?? "", PathNames.StylesJson ) ) );

    private async Task ValidateLocationsAsync( )
    {
        if ( _platform.WindowsPreview )
        {
            await WindowsSessionLocation.ValidateAsync( _session.Document, MonitorSettings.Discovery?.WindowsHeldSession, _platform.RequireSessionAvailable );
        }
    }

    /// <summary>Shows what a read took: the saved language when it changed, which builds the pages, or else the pages built again.</summary>
    private void ShowRead( WaitFocus focus )
    {
        if ( !ApplySavedLanguage( focus ) )
        {
            Rebuild( );
        }
    }

    /// <summary>While a save is written or the files are read, the pages and the reset wait with the save bar's actions.</summary>
    private void ShowBusy( bool busy )
    {
        _sections.IsEnabled = !busy;
        _page.IsEnabled = !busy;
        _resetAll?.View.IsEnabled = !busy;
    }
}
