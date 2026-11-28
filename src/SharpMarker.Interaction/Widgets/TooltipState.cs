using SharpMarker.Interaction.Runtime.Core;
namespace SharpMarker.Interaction.Widgets;

public sealed class TooltipState( InteractionClock clock )
{
    private string? _hover;

    private string? _text;

    private long? _deadline;

    private bool _follow;

    public string? Visible { get; private set; }

    public long? NextDeadline => _deadline;

    /// <summary>The widget whose tooltip is shown or pending.</summary>
    public string? Owner => _hover;

    public void Hover( string? id, string? text, bool keyboard = false )
    {
        if ( id == _hover && !keyboard )
        {
            if ( text != _text )
            {
                // The same control can say something new, such as a level changed with the pointer still on it.
                _text = text;
                Visible = Visible is null || string.IsNullOrEmpty( text ) ? null : text;
            }

            return;
        }

        _hover = id;
        _text = text;
        Visible = null;
        _deadline = null;
        if ( id is null || string.IsNullOrEmpty( text ) )
        {
            _follow = false;

            return;
        }

        if ( keyboard || _follow )
        {
            Visible = text;
            _follow = true;
        }
        else
        {
            _deadline = clock.After( TimeSpan.FromMilliseconds( 250 ) );
        }
    }

    public void Click( )
    {
        Visible = null;
        _deadline = null;
        _follow = false;

        // Keep the current hover identity suppressed until the pointer changes targets.
    }

    public void Tick( long now )
    {
        if ( _deadline is { } deadline && now >= deadline )
        {
            Visible = _text;
            _deadline = null;
            _follow = true;
        }
    }
}
