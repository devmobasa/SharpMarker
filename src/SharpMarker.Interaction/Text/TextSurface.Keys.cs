using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Text;

internal sealed partial class TextSurface
{
    private Outcome Key( KeyEvent key )
    {
        if ( key.Mods.HasFlag( Modifiers.Alt ) || key.Mods.HasFlag( Modifiers.Super ) )
        {
            return Outcome.Ignored;
        }

        if ( key.Key == KeyCode.Escape )
        {
            State.GuardExit( );

            return _app.FinishText( true, true );
        }

        if ( key.Key == KeyCode.Enter )
        {
            return key.Mods.HasFlag( Modifiers.Shift ) ? InsertLineBreak( key.Timestamp ) : _app.FinishText( true, true );
        }

        if ( key.Mods.HasFlag( Modifiers.Ctrl ) && Shortcut( key ) is { } shortcut )
        {
            return shortcut;
        }

        if ( MoveKey( key ) )
        {
            Changed( );

            return Outcome.Consumed;
        }

        if ( key.Key is KeyCode.Backspace or KeyCode.Delete )
        {
            _editor.Delete( key.Key == KeyCode.Backspace, key.Mods.HasFlag( Modifiers.Ctrl ) );
            _editor.VisualHint = null;
            _preedit = "";
            Changed( );

            return Outcome.Consumed;
        }

        if ( key.Mods is Modifiers.None or Modifiers.Shift && key.Text.Length > 0 )
        {
            return Insert( new( key.Timestamp, key.Text, 0, 0 ) );
        }

        return Outcome.Ignored;
    }

    private Outcome? Shortcut( KeyEvent key )
    {
        if ( key.Key == KeyCode.A )
        {
            _editor.Select( 0, Text.Length );
            Changed( );

            return Outcome.Consumed;
        }

        if ( key.Key is KeyCode.Z or KeyCode.Y )
        {
            var redo = key.Key == KeyCode.Y || key.Mods.HasFlag( Modifiers.Shift );
            if ( !_editor.Undo( redo ) && !redo )
            {
                // An empty retained history can still start partway through a draft.
                return _editor.HistoryTrimmed ? Outcome.Consumed : _app.FinishText( false, false );
            }

            _preedit = "";
            Changed( );

            return Outcome.Consumed;
        }

        if ( key.Key is KeyCode.C or KeyCode.X )
        {
            return _editor.Selected ? CopyText( key.Key == KeyCode.X ) : Outcome.Consumed;
        }

        return key.Key == KeyCode.V && !key.Mods.HasFlag( Modifiers.Shift ) ? PasteText( ) : null;
    }

    private bool MoveKey( KeyEvent key )
    {
        if ( key.Key is not (KeyCode.ArrowLeft or KeyCode.ArrowRight or KeyCode.ArrowUp or KeyCode.ArrowDown or KeyCode.Home or KeyCode.End) )
        {
            return false;
        }

        var layout = TextEditorLayout.TextKindData( Snapshot, State.ShapeContext ).Layout;
        var lineIndex = TextEditorLayout.LineAt( layout, _editor.Caret, _editor.VisualHint?.Line );
        var extend = key.Mods.HasFlag( Modifiers.Shift );
        var word = key.Mods.HasFlag( Modifiers.Ctrl );
        var position = VisualTarget( layout, lineIndex, key.Key, word, extend );
        var anchor = SelectionAnchorForMove( layout, lineIndex, key, extend );
        TextNavigationPosition? selectionAnchor = null;
        TextEditorBuffer.SelectionRange[]? visualRanges = null;
        if ( extend )
        {
            selectionAnchor = SelectionPathAnchor( layout, lineIndex );
            visualRanges = TextSelectionGeometry.Between( layout, selectionAnchor.Value, position );
            if ( visualRanges is { Length: 0 } )
            {
                anchor = (position, new( position.Line, position.Alternative ), true);
            }
        }

        _editor.Move( position.Stop.Offset, extend, anchor.Position?.Stop.Offset, anchor.Hint, anchor.ReplaceAnchor );
        if ( visualRanges is { } ranges )
        {
            _editor.SetVisualSelection( ranges );
        }

        _editor.VisualHint = new( position.Line, position.Alternative );
        if ( key.Key is not (KeyCode.ArrowUp or KeyCode.ArrowDown) )
        {
            _preferredX = null;
        }

        _preedit = "";

        return true;
    }

    private (TextNavigationPosition? Position, TextCaretHint? Hint, bool ReplaceAnchor) SelectionAnchorForMove(
        TextLayout layout, int lineIndex, KeyEvent key, bool extend )
    {
        if ( !extend ||
             key.Key is not (KeyCode.ArrowLeft or KeyCode.ArrowRight) ||
             key.Mods.HasFlag( Modifiers.Ctrl ) && !_editor.Selected )
        {
            return (null, null, false);
        }

        var direction = key.Key == KeyCode.ArrowLeft ? -1 : 1;
        var resolved = ResolveSelectionAnchor( layout, lineIndex, direction );
        var existing = _editor.Anchor;
        if ( existing is null || existing != resolved.Stop.Offset )
        {
            var replaceAnchor = existing == _editor.Caret;

            return (resolved, new( resolved.Line, resolved.Alternative ), replaceAnchor);
        }

        var line = layout.Lines[lineIndex];
        var current = NavigationPosition( lineIndex, line, StopAt( line, _editor.Caret, _editor.VisualHint?.Alternative ) );

        return (current, new( current.Line, current.Alternative ), true);
    }

    private TextNavigationPosition VisualTarget( TextLayout layout, int lineIndex, KeyCode key, bool word, bool extend )
    {
        var line = layout.Lines[lineIndex];
        if ( key is KeyCode.Home or KeyCode.End )
        {
            if ( word )
            {
                var offset = key == KeyCode.Home ? 0 : Text.Length;

                return PositionAt( layout, offset );
            }

            if ( line.Spans.IsEmpty )
            {
                var offset = key == KeyCode.Home ? line.Offset : line.Offset + line.Text.Length;

                return NavigationPosition( lineIndex, line, StopAt( line, offset ) );
            }

            var stops = VisualStops( line, lineIndex ).DistinctBy( position => position.Stop.X ).ToArray( );

            return key == KeyCode.Home ? stops[0] : stops[^1];
        }

        if ( key is KeyCode.ArrowUp or KeyCode.ArrowDown )
        {
            _preferredX ??= TextLineGeometry.CaretX( line, _editor.Caret, _editor.VisualHint?.Alternative );
            var next = lineIndex + (key == KeyCode.ArrowUp ? -1 : 1);
            if ( next < 0 )
            {
                return PositionAt( layout, 0 );
            }

            if ( next >= layout.Lines.Length )
            {
                return PositionAt( layout, Text.Length );
            }

            return NavigationPosition( next, layout.Lines[next], TextLineGeometry.NearestCaret( layout.Lines[next], _preferredX.Value ) );
        }

        var direction = key == KeyCode.ArrowLeft ? -1 : 1;
        if ( !extend && _editor.Selected )
        {
            var edge = SelectionEdge( layout, direction );
            if ( edge is { } selectedEdge )
            {
                return selectedEdge;
            }

            var start = PositionAt( layout, _editor.Start, SelectionEndpointHint( _editor.Start ) );
            var end = PositionAt( layout, _editor.End, SelectionEndpointHint( _editor.End ) );
            var first = start.Line < end.Line || start.Line == end.Line && start.Stop.X <= end.Stop.X;
            var useStart = direction < 0 ? first : !first;

            return useStart ? start : end;
        }

        if ( word )
        {
            if ( line.Spans.IsEmpty )
            {
                return PositionAt( layout, _editor.Word( _editor.Caret, direction ) );
            }

            return WordTarget( layout, lineIndex, direction, extend );
        }

        if ( line.Spans.IsEmpty )
        {
            var offset = direction < 0 ? _editor.Previous( _editor.Caret ) : _editor.Next( _editor.Caret );

            return PositionAt( layout, offset );
        }

        return AdjacentStop( layout, lineIndex, direction, extend );
    }

    private TextCaretHint? SelectionEndpointHint( int offset )
    {
        if ( _editor.Caret == offset )
        {
            return _editor.VisualHint;
        }

        if ( _editor.Anchor == offset )
        {
            return _editor.AnchorVisualHint;
        }

        return null;
    }

    private Outcome CopyText( bool cut )
    {
        var ranges = _editor.SelectionRanges
            .Select( range => (range.Start, range.End) )
            .ToImmutableArray( );

        return State.WriteText( _editor.Selection, new( _generation, _editor.Revision, cut, ranges ) );
    }

    internal void CompleteCopy( TextCopied result )
    {
        if ( result.Generation != _generation ||
             result.Revision != _editor.Revision ||
             !result.Cut ||
             !result.Ranges.SequenceEqual( _editor.SelectionRanges.Select( range => (range.Start, range.End) ) ) )
        {
            return;
        }

        _editor.Replace( "" );
        Changed( );
    }

    private sealed record PasteTarget( OperationId Operation, int Caret, ImmutableArray<TextEditorBuffer.SelectionRange> Ranges );

    private PasteTarget? _paste;

    private Outcome PasteText( )
    {
        var (outcome, admitted) = State.ReadText( _generation, _editor.Revision );
        if ( admitted is { } operation )
        {
            _paste = new( operation, _editor.Caret, _editor.SelectionRanges );
        }

        return outcome;
    }

    private bool IsPasteTarget( OperationId operation, TextPaste result ) =>
        !Composing && result.Generation == _generation && result.Revision == _editor.Revision &&
        _paste is { } target && target.Operation == operation && target.Caret == _editor.Caret &&
        target.Ranges.AsSpan( ).SequenceEqual( _editor.SelectionRanges.AsSpan( ) );

    internal Outcome CompletePaste( OperationId operation, TextPaste result )
    {
        if ( !IsPasteTarget( operation, result ) )
        {
            return Outcome.Consumed;
        }

        _editor.Replace( result.Text );
        _editor.VisualHint = null;
        _preedit = "";
        Changed( );

        return Outcome.Consumed;
    }

    /// <summary>
    /// The bullet a typed marker became at a line start: the literal the user typed and the bullet that replaced it. A checkbox typed next on
    /// that line undoes to the literal.
    /// </summary>
    private (int Start, string Literal, string Bullet)? _automaticBullet;

    private int LogicalLineStart => _editor.Caret == 0 ? 0 : Text.LastIndexOf( '\n', _editor.Caret - 1 ) + 1;

    private void ForgetAutomaticBulletUnlessTyping( InputEvent input )
    {
        if ( !KeepsAutomaticBullet( input ) )
        {
            _automaticBullet = null;
        }
    }

    /// <summary>
    /// The inputs of typing on: a plain or Shift key other than a caret or editing key (its text may come as a commit), a commit, which
    /// <see cref="Insert"/> still forgets the bullet for unless it is plain, an empty preedit, a tick and a pointer move with its frame. Every
    /// other input, an input kind added later included, forgets the bullet.
    /// </summary>
    private static bool KeepsAutomaticBullet( InputEvent input ) => input switch
    {
        KeyEvent key => key.Mods is Modifiers.None or Modifiers.Shift && !IsListNavigationKey( key.Key ),
        TextCommit => true,
        TextPreedit preedit => preedit.Text.Length == 0,
        Tick or PointerMoved or PointerFrame => true,
        _ => false
    };

    private static bool IsListNavigationKey( KeyCode key ) => key is KeyCode.ArrowLeft or KeyCode.ArrowRight or KeyCode.ArrowUp or KeyCode.ArrowDown or
        KeyCode.Home or KeyCode.End or KeyCode.Enter or KeyCode.Escape or KeyCode.Backspace or KeyCode.Delete;

    /// <summary>The line still starts with the bullet the pending conversion wrote, so the literal typed for it can stand in for it.</summary>
    private static bool StartsWithAutomaticBullet( string prefix, int start, (int Start, string Literal, string Bullet) bullet ) =>
        bullet.Start == start && prefix.StartsWith( bullet.Bullet, StringComparison.Ordinal );

    private bool ShouldConvertTypedMarker( TextCommit commit ) =>
        !Composing && !_editor.Selected && commit is { DeleteBefore: 0, DeleteAfter: 0, ReplaceSelection: true } && commit.Text.EndsWith( ' ' );

    private void ConvertTypedMarker( )
    {
        var start = LogicalLineStart;
        var prefix = Text[start.._editor.Caret];
        var converted = TextListMarkers.ConvertedPrefix( prefix );
        if ( converted is null )
        {
            return;
        }

        var literal = prefix;
        if ( _automaticBullet is { } bullet && StartsWithAutomaticBullet( prefix, start, bullet ) )
        {
            literal = bullet.Literal + prefix[bullet.Bullet.Length..];
        }

        _editor.ReplaceRange( start, _editor.Caret, converted, literalPrefix: literal );
        _automaticBullet = converted.EndsWith( TextListMarkers.Bullet, StringComparison.Ordinal ) ? (start, prefix, converted) : null;
    }

    private Outcome InsertLineBreak( long timestamp )
    {
        var start = LogicalLineStart;
        var end = Text.IndexOf( '\n', _editor.Caret );
        var line = Text[start..(end < 0 ? Text.Length : end)];
        var width = TextListMarkers.Width( line );
        if ( Composing || _editor.Selected || width == 0 )
        {
            return Insert( new( timestamp, "\n", 0, 0 ) );
        }

        var spaces = TextListMarkers.LeadingSpaces( line );
        if ( string.IsNullOrWhiteSpace( line[(spaces + width)..] ) )
        {
            _editor.ReplaceRange( start + spaces, start + spaces + width, "" );
        }
        else
        {
            var continuation = "\n" + TextListMarkers.Next( line );
            if ( Text.Length + continuation.Length > TextLimits.MaximumCharacters )
            {
                State.TellCheckboxLimit( );

                return Outcome.Consumed;
            }

            _editor.Replace( continuation );
        }

        _preferredX = null;
        Changed( );

        return Outcome.Consumed;
    }

    internal Outcome ToggleCheckbox( )
    {
        var start = LogicalLineStart;
        var end = Text.IndexOf( '\n', _editor.Caret );
        end = end < 0 ? Text.Length : end;
        var replacement = TextListMarkers.ToggleLine( Text[start..end] );
        if ( Text.Length + replacement.Length - (end - start) > TextLimits.MaximumCharacters )
        {
            State.TellCheckboxLimit( );

            return Outcome.Consumed;
        }

        _editor.ReplaceRange( start, end, replacement, preserveCaret: true );
        Changed( );

        return Outcome.Consumed;
    }
}
