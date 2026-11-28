using System.Globalization;
using SharpMarker.Domain;

namespace SharpMarker.Configurator;

/// <summary>Balanced palettes and colours hard to see on the default boards.</summary>
public abstract partial class PresetsText
{
    public abstract string BalancedPalette { get; }

    public abstract string BalancedPaletteTitle { get; }

    public abstract string BalancedPaletteHelp { get; }

    public abstract string ColorCount { get; }

    public abstract string ReadsOn { get; }

    public abstract string AddBalancedPalette { get; }

    public abstract string HardToSeeOnWhiteboard { get; }

    public abstract string HardToSeeOnBlackboard { get; }

    /// <summary>The boards a balanced palette is for, as its choice and in the new palette's name.</summary>
    public abstract string BoardTone( BoardTone tone );

    /// <summary>A new balanced palette's name, such as "Balanced · light boards".</summary>
    public abstract string BalancedPaletteName( BoardTone tone );

    /// <summary>A palette chip's tooltip: its hex, then why it is hard to see.</summary>
    public abstract string ChipWarning( string hex, string warning );
}

public sealed partial class EnglishPresetsText : PresetsText
{
    private string _lightBoards = "";

    private string _darkBoards = "";

    private string _bothBoards = "";

    private string _balancedPaletteName = "";

    private string _chipWarning = "";

    public override string BalancedPalette { get; }

    public override string BalancedPaletteTitle { get; }

    public override string BalancedPaletteHelp { get; }

    public override string ColorCount { get; }

    public override string ReadsOn { get; }

    public override string AddBalancedPalette { get; }

    public override string HardToSeeOnWhiteboard { get; }

    public override string HardToSeeOnBlackboard { get; }

    public override string BoardTone( BoardTone tone ) => tone switch
    {
        Domain.BoardTone.Light => _lightBoards,
        Domain.BoardTone.Dark => _darkBoards,
        _ => _bothBoards
    };

    public override string BalancedPaletteName( BoardTone tone ) =>
        string.Format( CultureInfo.InvariantCulture, _balancedPaletteName, BoardTone( tone ) );

    public override string ChipWarning( string hex, string warning ) => string.Format( CultureInfo.InvariantCulture, _chipWarning, hex, warning );

    private void InitializeBalance( Func<string, string> transform )
    {
        _lightBoards = transform( "Light boards" );
        _darkBoards = transform( "Dark boards" );
        _bothBoards = transform( "Light and dark boards" );
        _balancedPaletteName = transform( "Balanced · {0}" );
        _chipWarning = transform( "{0} · {1}" );
    }
}
