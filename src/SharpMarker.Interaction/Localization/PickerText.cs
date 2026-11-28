namespace SharpMarker.Interaction.Localization;

/// <summary>The colour picker's title, actions and labels.</summary>
public abstract class PickerText
{
    public abstract string CloseTheColorPickerFirst { get; }

    public abstract string PenColor { get; }

    public abstract string TextColor { get; }

    public abstract string NoteColor { get; }

    public abstract string BoardColor { get; }

    public abstract string FillColor( int count );

    public abstract string OutlineColor( int count );

    public abstract string QuickColor( int slot, string key );

    public abstract string Copy { get; }

    public abstract string Paste { get; }

    public abstract string Pick { get; }

    public abstract string Revert { get; }

    /// <summary>Loads the colour Wayscriber ships for a quick-colour slot, as Wayscriber 0.9's recolour picker does.</summary>
    public abstract string Default { get; }

    public abstract string Done { get; }

    public abstract string NoRecentColors { get; }

    public abstract string Lightness { get; }

    public abstract string Chroma { get; }

    public abstract string Hue { get; }

    public abstract string Alpha { get; }

    public abstract string MakeReadable { get; }

    /// <summary>Lightness from 0 to 1 as a whole percentage, such as "62%".</summary>
    public abstract string LightnessValue( double lightness );

    /// <summary>OKLCH chroma to three decimals, such as "0.193".</summary>
    public abstract string ChromaValue( double chroma );

    /// <summary>A hue in whole degrees, such as "258°".</summary>
    public abstract string HueValue( double hue );

    /// <summary>A colour's alpha from 0 to 1 as a whole percentage, such as "100%".</summary>
    public abstract string AlphaValue( double alpha );

    /// <summary>Under the preview, when the colour is hard to see on the page's board, naming the board.</summary>
    public abstract string HardToSeeOn( string board );
}
