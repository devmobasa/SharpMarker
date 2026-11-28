namespace SharpMarker.Interaction.Localization;

public sealed partial class EnglishContextMenuText : ContextMenuText
{
    public EnglishContextMenuText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Footer = transform( "↑↓ Choose · Enter Run · Escape Close" );
        _selected = transform( "{0} selected" );
        _selectionDetail = transform( "{0} · {1} selected" );
        CloseTheContextMenuFirst = transform( "Close the context menu first" );
        Back = transform( "Back" );
        Off = transform( "Off" );
        PNG = transform( "PNG" );
    }

    public override string CloseTheContextMenuFirst { get; }

    public override string Back { get; }

    public override string Off { get; }

    public override string PNG { get; }
}
