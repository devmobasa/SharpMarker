using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Menus;

internal sealed partial class PaletteSource
{
    /// <summary>Automatic, then each language by its own name, so that a reader can always find theirs whatever the interface shows now.</summary>
    private void AddLanguageRows( ImmutableArray<PaletteResult>.Builder rows )
    {
        var current = UiLanguages.CanonicalSetting( state.Config.Ui.Language );
        rows.Add( LanguageRow( UiText.CommandPanel.AutomaticLanguage, UiLanguageNames.Automatic, current ) );
        foreach ( var language in UiLanguages.Interface )
        {
            rows.Add( LanguageRow( language.Endonym, language.Code, current ) );
        }
    }

    private static PaletteResult LanguageRow( string label, string code, string? current ) =>
        new( PaletteKind.Languages, label, CommandNames.OpenInterfaceLanguage, code ) { Current = code == current, Aliases = code };
}
