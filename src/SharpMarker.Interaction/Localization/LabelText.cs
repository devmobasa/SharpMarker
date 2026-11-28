using System.Collections.Frozen;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Host;

namespace SharpMarker.Interaction.Localization;

/// <summary>Domain and configuration values acquire display captions at the overlay boundary.</summary>
public abstract class LabelText
{
    protected LabelText( IReadOnlyDictionary<PresentationMode, string> presentations, Func<string, string> transform ) =>
        Presentations = Enum
            .GetValues<PresentationMode>( )
            .ToFrozenDictionary( mode => mode, mode => transform( presentations[mode] ) );

    internal abstract SharpMarker.Domain.ColorCaptionsText QuickColors { get; }

    public abstract IReadOnlyDictionary<Tool, string> Tools { get; }

    public abstract IReadOnlyDictionary<EraserMode, string> Erasers { get; }

    public IReadOnlyDictionary<PresentationMode, string> Presentations { get; }

    public abstract IReadOnlyDictionary<PaperKind, string> Papers { get; }

    public abstract IReadOnlyDictionary<Rgba, string> Colors { get; }

    public abstract string Image { get; }

    public abstract string Whiteboard { get; }

    public abstract string Blackboard { get; }

    public abstract string Transparent { get; }

    public abstract string Solid( string color );

    public abstract string PagePosition( int position, int count );
}

public sealed class EnglishLabelText : LabelText
{
    private static readonly IReadOnlyDictionary<PresentationMode, string> PresentationNames = new Dictionary<PresentationMode, string>
    {
        [PresentationMode.None] = "None",
        [PresentationMode.Laser] = "Laser",
        [PresentationMode.Spotlight] = "Spotlight",
        [PresentationMode.Highlight] = "Highlight pointer"
    };

    private readonly string _solid;

    private readonly string _position;

    public EnglishLabelText( Func<string, string>? transform = null ) : base( PresentationNames, transform ?? (static value => value) )
    {
        transform ??= static value => value;
        QuickColors = new SharpMarker.Domain.EnglishColorCaptionsText( transform );
        Image = transform( "Image" );
        Whiteboard = transform( "Whiteboard" );
        Blackboard = transform( "Blackboard" );
        Transparent = transform( "Transparent" );
        _solid = transform( "Solid {0}" );
        _position = transform( "{0} of {1}" );
        var tools = Enum.GetValues<Tool>( ).ToDictionary( tool => tool, ToolCaptions.Name );
        tools[Tool.ShapePen] = "Shape Pen";
        tools[Tool.ClickHighlights] = "ClickHighlights";
        Colors = ColorCaptions( transform );
        Tools = Map( tools, transform );
        Erasers = Map( new Dictionary<EraserMode, string>
        {
            [EraserMode.Object] = "Object eraser",
            [EraserMode.Pixel] = "Pixel eraser"
        }, transform );
        Papers = Map( new Dictionary<PaperKind, string>
        {
            [PaperKind.Plain] = "Plain",
            [PaperKind.Grid] = "Grid",
            [PaperKind.Dots] = "Dots",
            [PaperKind.Lines] = "Ruled lines",
            [PaperKind.IsometricLines] = "Isometric grid",
            [PaperKind.IsometricDots] = "Isometric dots"
        }, transform );
    }

    private static FrozenDictionary<T, string> Map<T>( Dictionary<T, string> values, Func<string, string> transform ) where T : notnull =>
        values.ToFrozenDictionary( pair => pair.Key, pair => transform( pair.Value ) );

    private static FrozenDictionary<Rgba, string> ColorCaptions( Func<string, string> transform ) => BoardColors
        .Presets.Concat( SharpMarker.Domain.Kinds.StickyNotes.Colors.Select( color => (color.Name, color.Color) ) )
        .ToFrozenDictionary( color => color.Color, color => transform( color.Name ) );

    internal override SharpMarker.Domain.ColorCaptionsText QuickColors { get; }

    public override IReadOnlyDictionary<Tool, string> Tools { get; }

    public override IReadOnlyDictionary<EraserMode, string> Erasers { get; }

    public override IReadOnlyDictionary<PaperKind, string> Papers { get; }

    public override IReadOnlyDictionary<Rgba, string> Colors { get; }

    public override string Image { get; }

    public override string Whiteboard { get; }

    public override string Blackboard { get; }

    public override string Transparent { get; }

    public override string Solid( string color ) => string.Format( System.Globalization.CultureInfo.InvariantCulture, _solid, color );

    public override string PagePosition( int position, int count ) => string.Format( System.Globalization.CultureInfo.InvariantCulture,
         _position, position, count );
}
