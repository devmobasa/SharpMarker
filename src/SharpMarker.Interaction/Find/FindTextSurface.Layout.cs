using SharpMarker.Domain;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Find;

internal sealed partial class FindTextSurface
{
    private const int ControlCount = ( int ) FindControl.Close + 1;

    private float Scale => MathF.Min( 1, app.Panels.FloatingFreeArea.Width / FindNames.BarWidth );

    private Rect2 Bounds
    {
        get
        {
            var free = app.Panels.FloatingFreeArea;
            var width = FindNames.BarWidth * Scale;
            var left = free.Center.X - width / 2;

            return new( left, free.Top + FindNames.Margin, left + width, free.Top + FindNames.Margin + FindNames.BarHeight );
        }
    }

    private Rect2 Field => new( Bounds.Left + FindNames.Margin, Bounds.Top + FindNames.Margin, Count.Left, Bounds.Bottom - FindNames.Margin );

    private Rect2 Count => new( Button( FindControl.Previous ).Left - FindNames.CountWidth * Scale, FieldTop,
        Button( FindControl.Previous ).Left, FieldBottom );

    private float FieldTop => Bounds.Top + FindNames.Margin;

    private float FieldBottom => Bounds.Bottom - FindNames.Margin;

    private Rect2 Button( FindControl control )
    {
        var right = Bounds.Right - FindNames.Margin;
        var button = FindNames.ButtonWidth * Scale;
        if ( control == FindControl.Close )
        {
            return new( right - button, FieldTop, right, FieldBottom );
        }

        right -= button;
        var scope = FindNames.ScopeWidth * Scale;
        if ( control == FindControl.Scope )
        {
            return new( right - scope, FieldTop, right, FieldBottom );
        }

        right -= scope + (( int ) FindControl.Next - ( int ) control) * button;

        return new( right - button, FieldTop, right, FieldBottom );
    }

    private FindControl ControlAt( Point2 point )
    {
        for ( var control = ( int ) FindControl.Previous; control < ControlCount; control++ )
        {
            var bounds = Button( ( FindControl ) control );
            if ( bounds.Contains( point ) )
            {
                return ( FindControl ) control;
            }
        }

        return FindControl.Query;
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( _due is null )
        {
            app.Refresh( _editor.Text, _allBoards );
            if ( !app.HideHighlights )
            {
                BuildHighlights( builder );
            }
        }

        var text = app.UiText.Find;
        var empty = _editor.Text.Length > 0 && app.Matches.IsEmpty && _due is null;
        builder.Add( new( new( NodeLayer.Chrome, FindNames.Surface, 0 ), Bounds, NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Panel, "" ) ) );
        builder.Add( new( new( NodeLayer.Chrome, FindNames.Field, 0 ), Field, NodeSpace.Screen,
            new FindFieldVisual( _editor.Text, _preedit, _editor.Caret, _editor.Anchor ?? _editor.Caret, text.Placeholder, empty,
                _focused && _focus == FindControl.Query )
            {
                PreeditCaret = _preeditCaret,
                CaretAlternative = _editor.VisualHint?.Alternative == true
            } ) );
        var count = MatchCount( );
        builder.Add( new( new( NodeLayer.Chrome, FindNames.Count, 0 ), Count, NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Label, _editor.Text.Length == 0 ? "" : count ) { Centered = true } ) );
        AddButton( builder, FindControl.Previous, FindNames.Previous, text.Previous, FindNames.PreviousSymbol );
        AddButton( builder, FindControl.Next, FindNames.Next, text.Next, FindNames.NextSymbol );
        AddButton( builder, FindControl.Scope, FindNames.Scope, _allBoards ? text.AllBoards : text.ThisPage );
        AddButton( builder, FindControl.Close, FindNames.Close, text.Close, FindNames.CloseSymbol );
    }

    private string MatchCount( )
    {
        if ( _due is not null )
        {
            return app.UiText.Find.Searching;
        }

        if ( app.Matches.IsEmpty )
        {
            return app.UiText.Find.NoMatches;
        }

        return app.UiText.Find.MatchCount( app.Current + 1, app.Matches.Length );
    }

    private void AddButton( DisplayListBuilder builder, FindControl control, string name, string label, string? symbol = null )
    {
        builder.Add( new( new( NodeLayer.Chrome, name, 0 ), Button( control ), NodeSpace.Screen,
            new WidgetVisual( WidgetKinds.Button, symbol ?? label, Focused: _focused && _focus == control, Pressed: _pressed == control )
            {
                Detail = symbol is null ? null : label,
                Centered = true
            } ) );
    }

    private void BuildHighlights( DisplayListBuilder builder )
    {
        // These mark document coordinates, so the bar's dodge must never move them.
        builder.Offset = default;
        for ( var index = 0; index < app.Matches.Length; index++ )
        {
            var match = app.Matches[index];
            if ( match.Page == app.Page )
            {
                var shown = app.Viewport.ToScreen( match.Bounds );
                var bounds = shown.Inflate( FindNames.HighlightPadding );
                builder.Add( new( new( NodeLayer.Presentation, FindNames.Highlight, 0, match.Shape ), bounds, NodeSpace.Screen,
                    new FindHighlightVisual( index == app.Current ) ) );
            }
        }

        builder.Offset = Shift;
    }
}

/// <summary>Chrome only: a search match is absent from the document and every offscreen export.</summary>
public sealed record FindHighlightVisual( bool Current );

/// <summary>A single-line query with a selection and input-method composition, painted without changing the document.</summary>
public sealed record FindFieldVisual( string Text, string Preedit, int Caret, int Anchor, string Placeholder, bool Error, bool Focused )
{
    public const float FontSize = 13;

    public const float Padding = 8;

    public const float CaretRoom = 2;

    public int PreeditCaret { get; init; }

    public bool CaretAlternative { get; init; }
}
