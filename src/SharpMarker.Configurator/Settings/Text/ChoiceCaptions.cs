using Avalonia.Controls;
using Avalonia.Controls.Templates;

namespace SharpMarker.Configurator;

/// <summary>
/// The captions of the choice boxes. A choice keeps the value the configuration file holds ("off", "TopLeft", "png"); the box shows
/// its explicit caption: sentence case with the words of a name apart ("Top left"), file formats in capitals ("PNG") and
/// activation signals as they are written ("SIGUSR1").
/// </summary>
internal static partial class ChoiceCaptions
{

    /// <summary>The caption of <paramref name="value"/>, the value of the setting <paramref name="key"/>.</summary>
    internal static string Caption( string key, string? value, ChoiceText text )
    {
        if ( string.IsNullOrEmpty( value ) )
        {
            return string.Empty;
        }

        if ( key == FieldKeys.Format )
        {
            return text.Formats.GetValueOrDefault( value, value );
        }

        return text.Values.GetValueOrDefault( value, value );
    }

    /// <summary>A template that draws each item of a choice as its caption.</summary>
    internal static FuncDataTemplate<string> Template( string key, ChoiceText text ) =>
        new( ( value, _ ) => new TextBlock { Text = Caption( key, value, text ) } );

}
