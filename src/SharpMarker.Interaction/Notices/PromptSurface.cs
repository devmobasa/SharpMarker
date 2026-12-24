using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Text;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Notices;

/// <summary>
/// A prompt for one line of text: a name with a label above its field, or a note beside what it is about. Enter accepts; Escape gives
/// the prompt up, and so does an outside press unless the name asked for takes one as Enter.
/// </summary>
internal sealed partial class PromptSurface : ISurface, ITextFieldSurface
{
    private readonly PromptContext _app;

    private readonly Func<string, Outcome> _accept;

    private readonly NameRequest? _name;

    private readonly InlinePrompt? _inline;

    private readonly SingleLineField _field;

    internal PromptSurface( PromptContext app, string id, NameRequest name, Func<string, Outcome> accept )
    {
        _app = app;
        _accept = accept;
        _name = name;
        _field = new( name.Current );
        _field.SelectAll( );
        Id = new( id );
    }

    internal PromptSurface( PromptContext app, string id, InlinePrompt inline, Func<string, Outcome> accept )
    {
        _app = app;
        _accept = accept;
        _inline = inline;
        _field = new( inline.Initial );
        Id = new( id );
    }

    public SurfaceId Id { get; }

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.AcceptsText | SurfaceTraits.DismissOnOutsidePress |
                                   SurfaceTraits.ClosesOnLanguageChange;

    public int StackOrder => 40;

    public bool WantsKeys => true;

    public SingleLineField? TextField => _field;

    public TextInputSnapshot? TextInput => _field.Input( FieldBounds );

    /// <summary>Where the text is typed, which the input method's window opens beside.</summary>
    internal Rect2 FieldBounds
    {
        get
        {
            var bounds = Bounds;
            if ( _inline is not null )
            {
                return bounds;
            }

            var left = bounds.Left + LocalNames.PaddingPixels;
            var bottom = MathF.Max( bounds.Top, bounds.Bottom - LocalNames.PaddingPixels );
            var top = MathF.Max( bounds.Top, bottom - LocalNames.FieldPixels );

            return new( left, top, MathF.Max( left, bounds.Right - LocalNames.PaddingPixels ), bottom );
        }
    }

    private Rect2 Bounds
    {
        get
        {
            var free = _app.FreeArea;
            var width = MathF.Min( LocalNames.WidthPixels, free.Width );
            if ( _inline is { } prompt )
            {
                return InlineBounds( free, prompt.Anchor, width );
            }

            var left = Math.Clamp( LocalNames.LeftPixels, free.Left, free.Right - width );
            var height = LocalNames.LabelPixels + LocalNames.FieldPixels + LocalNames.PaddingPixels;

            return new( left, free.Top, left + width, free.Top + MathF.Min( height, free.Height ) );
        }
    }

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Consume : Claim.None;

    public void Closed( )
    {
        if ( _inline is { } prompt )
        {
            _app.ClearHint( prompt.Hint, prompt.LengthHint );
        }
    }

    public Outcome Handle( InputEvent input )
    {
        if ( FieldInput.Composition( input, _field.IsComposing ) is { } typed )
        {
            _field.Apply( typed );

            return Outcome.Consumed;
        }

        switch ( input )
        {
            case InteractionCanceled canceled:
                return Close( _name is { AcceptOutside: true } && canceled.Reason == TokenNames.OutsidePress, outside: true );
            case KeyEvent { Pressed: true } key:
                return Key( key );
            default:
                return Outcome.Consumed;
        }
    }

    private Outcome Key( KeyEvent key )
    {
        if ( key.Key == KeyCode.Enter )
        {
            // A held Enter, such as the one that opened the prompt from the palette, does not answer it.
            return key.Repeat ? Outcome.Consumed : Close( save: true );
        }

        if ( key.Key == KeyCode.Escape )
        {
            return Close( save: false );
        }

        if ( FieldInput.Key( key ) is { } edit )
        {
            _field.Apply( edit );
        }

        return Outcome.Consumed;
    }

    private Outcome Close( bool save, bool outside = false )
    {
        var value = _field.Text.Trim( );
        if ( save && Refusal( value, outside ) is { } refusal )
        {
            _app.Tell( refusal );

            return Outcome.Consumed;
        }

        _app.Close( Id );
        var accepted = save && IsAnswer( value ) ? _accept( value ) : Outcome.Consumed;

        return accepted.Combine( Outcome.With( new EnableTextInput( null ) ) );
    }

    /// <summary>Why the text cannot be accepted, or null when it can.</summary>
    private string? Refusal( string value, bool outside )
    {
        if ( _inline is { } prompt )
        {
            return value.Length > prompt.MaximumCharacters ? prompt.LengthHint : null;
        }

        if ( _name is not { } name || IsPresentName( value ) )
        {
            return null;
        }

        var text = _app.UiText.Prompt;
        if ( name.Required && value.Length == 0 && !outside )
        {
            return text.ANameNeedsAtLeastOneCharacter;
        }

        if ( value.Length > LocalNames.NameCharacters || name.Validate?.Invoke( value ) == false )
        {
            return name.Validate is null ? text.NameLengthLimit : text.ValidNameHint;
        }

        return null;
    }

    private bool IsAnswer( string value ) => _inline is not null || value.Length > 0 && !IsPresentName( value );

    private bool IsPresentName( string value ) => value.Length > 0 && value == _name?.Current.Trim( );

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        if ( _inline is { } prompt )
        {
            var tooLong = _field.Text.AsSpan( ).Trim( ).Length > prompt.MaximumCharacters;
            Add( "", Bounds, _field.Visual( prompt.Placeholder, tooLong ) );

            return;
        }

        var bounds = Bounds;
        Add( "", bounds, new WidgetVisual( WidgetKind.Panel, "" ) );

        var label = new Rect2( bounds.Left, bounds.Top, bounds.Right, FieldBounds.Top );
        Add( LocalNames.LabelPart, label, new WidgetVisual( WidgetKind.Label, _name!.Label ) );
        Add( LocalNames.FieldPart, FieldBounds, _field.Visual( "", _field.Text.AsSpan( ).Trim( ).Length > LocalNames.NameCharacters ) );

        void Add( string part, Rect2 area, object visual ) =>
            builder.Add( new( new( NodeLayer.Overlay, Id.Value + part, 0 ), area, NodeSpace.Screen, visual ) );
    }

    public long? NextDeadline( long now ) => null;
}

file static class LocalNames
{
    internal const int NameCharacters = 64;

    internal const float LeftPixels = 20;

    internal const float WidthPixels = 300;

    internal const float LabelPixels = 32;

    internal const float FieldPixels = 32;

    internal const float PaddingPixels = 8;

    internal const string LabelPart = ":label";

    internal const string FieldPart = ":field";
}
