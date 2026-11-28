using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Services.Previews;

/// <summary>Sample words and accessible descriptions shared by the renderer and Settings.</summary>
public abstract class StylePreviewText
{
    public abstract string Title { get; }

    public abstract string Help { get; }

    public abstract string Both { get; }

    public abstract string Whiteboard { get; }

    public abstract string Blackboard { get; }

    public abstract string Highlighter { get; }

    public abstract string Label { get; }

    public abstract string Letters { get; }

    public abstract string Empty { get; }

    public abstract string Keywords { get; }

    public abstract string Failure( string reason );

    public abstract string NoPreview( Tool tool );

    public abstract string Describe( string board, string color, float width, StrokeHalo halo );

    public string Board( StylePreviewBoard board ) => board == StylePreviewBoard.Whiteboard ? Whiteboard : Blackboard;
}

public sealed class EnglishStylePreviewText : StylePreviewText
{
    private readonly Func<string, string> _translate;

    public EnglishStylePreviewText( Func<string, string>? transform = null )
    {
        _translate = transform ?? (static value => value);
    }

    public override string Title => _translate( "Preview" );

    public override string Help => _translate( "Your unsaved edits, drawn the way the overlay draws them." );

    public override string Both => _translate( "Both" );

    public override string Whiteboard => _translate( "Whiteboard" );

    public override string Blackboard => _translate( "Blackboard" );

    public override string Highlighter => _translate( "Highlighter" );

    public override string Label => _translate( "Label" );

    public override string Letters => _translate( "Aa" );

    public override string Empty => _translate( "Empty" );

    public override string Keywords => _translate( "preview sample ink drawing styles" );

    public override string Failure( string reason ) => string.Format( CultureInfo.InvariantCulture,
        _translate( "The preview could not be drawn: {0}" ), reason );

    public override string NoPreview( Tool tool ) => string.Format( CultureInfo.InvariantCulture,
        _translate( "No preview for {0}" ), _translate( ToolCaptions.Name( tool ) ) );

    public override string Describe( string board, string color, float width, StrokeHalo halo ) => string.Format( CultureInfo.InvariantCulture,
        _translate( "Preview on the {0}: {1} pen {2} px, halo {3}; pen, highlighter, arrow and text." ), board, color, width, Halo( halo ) );

    private string Halo( StrokeHalo halo ) => halo switch
    {
        StrokeHalo.Off => _translate( "off" ),
        StrokeHalo.On => _translate( "on" ),
        _ => _translate( "auto" )
    };
}
