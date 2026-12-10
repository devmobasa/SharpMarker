using SharpMarker.Domain;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using SharpMarker.Interaction.Text;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Notices;

/// <summary>
/// A one-line text prompt. Enter accepts, as an outside press does unless told otherwise; Escape gives it up. A <paramref name="required"/>
/// prompt keeps an empty field open with a word on why, though an outside press still leaves it.
/// </summary>
internal sealed partial class PromptSurface(
    PromptContext app,
    string name,
    Func<string, Outcome> accept,
    Func<string, bool>? validate = null,
    bool acceptOutside = true,
    bool required = false, InlinePrompt? inline = null ) : ISurface
{
    private readonly InlinePrompt? _inline = inline;

    private readonly TextEditorBuffer? _editor = inline is null ? null : new( inline.Initial );

    private string _text = "";

    public SurfaceId Id { get; } = new( name );

    public SurfaceTraits Traits => SurfaceTraits.Modal | SurfaceTraits.AcceptsKeys | SurfaceTraits.AcceptsText | SurfaceTraits.DismissOnOutsidePress;

    public int StackOrder => 40;

    public bool WantsKeys => true;

    public TextInputSnapshot? TextInput
    {
        get
        {
            if ( _editor is { } editor )
            {
                return InlineTextInput( editor, Bounds );
            }

            return new( _text, Bounds );
        }
    }

    internal Rect2 Bounds
    {
        get
        {
            var free = app.FreeArea;
            var width = MathF.Min( 300, free.Width );
            var height = MathF.Min( 40, free.Height );
            if ( _inline is { } prompt )
            {
                return InlineBounds( free, prompt.Anchor, width, height );
            }

            var left = Math.Clamp( 20, free.Left, free.Right - width );

            return new( left, free.Top, left + width, free.Top + height );
        }
    }

    public bool Contains( Point2 point ) => Bounds.Contains( point );

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => Contains( point ) ? Claim.Consume : Claim.None;

    public void Closed( )
    {
        if ( _inline is { } prompt )
        {
            app.ClearHint( prompt.Hint, prompt.LengthHint );
        }
    }

    public Outcome Handle( InputEvent input )
    {
        if ( _editor is not null && input is TextPreedit preedit )
        {
            _composition = preedit;

            return Outcome.Consumed;
        }

        if ( input is TextCommit commit )
        {
            if ( _editor is { } editor )
            {
                _composition = null;
                editor.ApplyCommit( commit with { Text = commit.Text.ReplaceLineEndings( " " ) }, join: true );
            }
            else
            {
                _text = _text[..Math.Max( 0, _text.Length - Math.Max( 0, commit.DeleteBefore ) )] + commit.Text;
            }

            return Outcome.Consumed;
        }

        if ( input is InteractionCanceled canceled )
        {
            return Close( acceptOutside && canceled.Reason == TokenNames.OutsidePress, outside: true );
        }

        if ( input is KeyEvent { Pressed: true } key )
        {
            if ( key.Key is KeyCode.Enter or KeyCode.Escape )
            {
                if ( _editor is not null && key.Key == KeyCode.Enter && (key.Repeat || _composition is { Text.Length: > 0 }) )
                {
                    return Outcome.Consumed;
                }

                return Close( key.Key == KeyCode.Enter );
            }

            if ( _editor is { } editor )
            {
                return InlineKey( key, editor );
            }

            if ( key.Key == KeyCode.Backspace )
            {
                _text = _text[..Math.Max( 0, _text.Length - 1 )];
            }
            else if ( key.Mods is Modifiers.None or Modifiers.Shift )
            {
                _text += key.Text;
            }

            return Outcome.Consumed;
        }

        return Outcome.Consumed;
    }

    private Outcome Close( bool save, bool outside = false )
    {
        var value = (_editor?.Text ?? _text).Trim( );
        if ( _inline is { } inlinePrompt )
        {
            if ( save && value.Length > inlinePrompt.MaximumCharacters )
            {
                app.Tell( inlinePrompt.LengthHint );

                return Outcome.Consumed;
            }

            app.Close( Id );

            return (save ? accept( value ) : Outcome.Consumed).Combine( Outcome.With( new EnableTextInput( null ) ) );
        }

        if ( save && required && value.Length == 0 && !outside )
        {
            app.Tell( app.UiText.Prompt.ANameNeedsAtLeastOneCharacter );

            return Outcome.Consumed;
        }

        if ( save && (value.Length > 64 || validate?.Invoke( value ) == false) )
        {
            app.Tell( validate is null ? app.UiText.Prompt.NameLengthLimit : app.UiText.Prompt.ValidNameHint );

            return Outcome.Consumed;
        }

        app.Close( Id );

        return (save && value.Length > 0 ? accept( value ) : Outcome.Consumed).Combine( Outcome.With( new EnableTextInput( null ) ) );
    }

    public void Build( DisplayListBuilder builder, LayoutContext layout )
    {
        var key = new NodeKey( NodeLayer.Overlay, Id.Value, 0 );
        if ( _inline is { } prompt && _editor is { } editor )
        {
            builder.Add( InlineField( key, Bounds, prompt, editor ) );

            return;
        }

        builder.Add( new( key, Bounds, NodeSpace.Screen, new WidgetVisual( WidgetKinds.TextField, _text, Focused: true ) ) );
    }

    public long? NextDeadline( long now ) => null;
}
