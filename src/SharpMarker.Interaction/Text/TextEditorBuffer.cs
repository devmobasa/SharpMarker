using System.Collections.Immutable;
using System.Globalization;
using System.Text;
using SharpMarker.Domain;
using SharpMarker.Interaction.Input;

namespace SharpMarker.Interaction.Text;

/// <summary>Private editor history; only the completed draft enters document history.</summary>
internal sealed partial class TextEditorBuffer
{
    private sealed record Saved( string Text, int Caret, int? Anchor, TextCaretHint? VisualHint, TextCaretHint? AnchorVisualHint,
        ImmutableArray<SelectionRange> VisualSelection );

    internal readonly record struct SelectionRange( int Start, int End );

    private readonly Stack<Saved> _undo = new( );

    private readonly Stack<Saved> _redo = new( );

    private bool _typing;

    private ImmutableArray<SelectionRange> _visualSelection = [];

    internal TextEditorBuffer( string text )
    {
        Text = text;
        Caret = text.Length;
    }

    internal string Text { get; private set; }

    internal int Caret { get; private set; }

    internal int? Anchor { get; private set; }

    internal int Revision { get; private set; }

    internal bool HasVisualSelection => !_visualSelection.IsEmpty;

    internal TextCaretHint? VisualHint { get; set; }

    internal TextCaretHint? AnchorVisualHint { get; private set; }

    internal int Start
    {
        get
        {
            if ( !_visualSelection.IsEmpty )
            {
                return _visualSelection.Min( range => range.Start );
            }

            return Math.Min( Caret, Anchor ?? Caret );
        }
    }

    internal int End
    {
        get
        {
            if ( !_visualSelection.IsEmpty )
            {
                return _visualSelection.Max( range => range.End );
            }

            return Math.Max( Caret, Anchor ?? Caret );
        }
    }

    internal bool Selected => !_visualSelection.IsEmpty || Start != End;

    internal ImmutableArray<SelectionRange> SelectionRanges
    {
        get
        {
            if ( !_visualSelection.IsEmpty )
            {
                return _visualSelection;
            }

            if ( Start == End )
            {
                return [];
            }

            return [new( Start, End )];
        }
    }

    internal string Selection
    {
        get
        {
            if ( _visualSelection.IsEmpty )
            {
                return Text[Start..End];
            }

            var selected = new StringBuilder( );
            foreach ( var range in _visualSelection )
            {
                selected.Append( Text, range.Start, range.End - range.Start );
            }

            return selected.ToString( );
        }
    }

    private Saved Snapshot => new( Text, Caret, Anchor, VisualHint, AnchorVisualHint, _visualSelection );

    internal void SetVisualSelection( IEnumerable<SelectionRange> ranges ) => _visualSelection = MergeRanges( ranges );

    internal void Move( int target, bool extend = false, int? anchorOffset = null, TextCaretHint? anchorVisualHint = null,
        bool replaceAnchor = false )
    {
        _typing = false;
        if ( extend )
        {
            if ( Anchor is null || replaceAnchor )
            {
                Anchor = anchorOffset ?? Caret;
                AnchorVisualHint = anchorVisualHint ?? VisualHint;
            }
        }
        else
        {
            Anchor = null;
            AnchorVisualHint = null;
        }

        Caret = Boundary( target );
        VisualHint = null;
        _visualSelection = [];
    }

    internal void Select( int anchor, int caret )
    {
        Move( anchor );
        Move( caret, extend: true );
    }

    internal int Boundary( int target )
    {
        target = Math.Clamp( target, 0, Text.Length );
        var current = 0;
        while ( current < target )
        {
            var next = current + StringInfo.GetNextTextElementLength( Text, current );
            if ( next > target )
            {
                break;
            }

            current = next;
        }

        return current;
    }

    internal int Previous( int offset ) => Boundary( Math.Max( 0, offset - 1 ) );

    internal int Next( int offset ) => offset >= Text.Length ? Text.Length : offset + StringInfo.GetNextTextElementLength( Text, offset );

    internal bool Replace( string input, bool typing = false, bool join = false )
    {
        var clean = Clean( input );
        var ranges = SelectionRanges;
        var selectedLength = ranges.Sum( range => range.End - range.Start );
        var inserted = TextEdit.Truncate( clean, TextLimits.MaximumCharacters - (Text.Length - selectedLength) );
        if ( clean.Length > 0 && inserted.Length == 0 )
        {
            return false;
        }

        var start = ranges.IsEmpty ? Caret : ranges[0].Start;
        var next = ReplaceRanges( ranges, inserted, start );
        if ( next == Text )
        {
            return false;
        }

        Save( typing && join && _typing && !Selected );
        var caret = start + inserted.Length;
        Text = next;

        // Combining insertions can join a neighbouring cluster. Keep the caret at its end.
        Caret = Boundary( caret );
        if ( Caret < caret )
        {
            Caret = Next( Caret );
        }

        Anchor = null;
        AnchorVisualHint = null;
        VisualHint = null;
        _visualSelection = [];
        Revision++;
        _typing = typing && inserted.Length > 0 && !char.IsWhiteSpace( inserted[^1] );

        return true;
    }

    internal void ReplaceRange( int start, int end, string input, bool preserveCaret = false, string? literalPrefix = null )
    {
        var original = Snapshot;
        if ( literalPrefix is not null )
        {
            original = original with { Text = Text[..start] + literalPrefix + Text[end..] };
        }

        var count = _undo.Count;
        Select( start, end );
        Replace( input );
        if ( _undo.Count == count )
        {
            Caret = original.Caret;
            Anchor = original.Anchor;
            AnchorVisualHint = original.AnchorVisualHint;
            VisualHint = original.VisualHint;
            _visualSelection = original.VisualSelection;

            return;
        }

        _undo.Pop( );
        _undo.Push( original );

        if ( preserveCaret )
        {
            var delta = Text.Length - original.Text.Length;
            Caret = Boundary( original.Caret + delta );
            if ( original.Anchor is { } anchor )
            {
                Anchor = Boundary( anchor + (anchor >= start ? delta : 0) );
                AnchorVisualHint = original.AnchorVisualHint;
            }
        }
    }

    internal bool Delete( bool backwards, bool word )
    {
        var original = Snapshot;
        var count = _undo.Count;
        if ( !Selected )
        {
            var target = word ? Word( Caret, backwards ? -1 : 1 ) : backwards ? Previous( Caret ) : Next( Caret );
            Anchor = target;
        }

        var changed = Replace( "" );
        if ( _undo.Count > count )
        {
            _undo.Pop( );
            _undo.Push( original );
        }

        return changed;
    }

    internal void ApplyCommit( TextCommit commit, bool join )
    {
        var original = Snapshot;
        var count = _undo.Count;
        var surrounds = commit is { DeleteBefore: > 0 } or { DeleteAfter: > 0 };
        DeleteSurrounding( commit.DeleteBefore, commit.DeleteAfter );
        if ( commit.ReplaceSelection )
        {
            Replace( commit.Text, typing: !surrounds, join: join );
        }

        if ( surrounds && _undo.Count > count )
        {
            while ( _undo.Count > count )
            {
                _undo.Pop( );
            }

            _undo.Push( original );
        }
    }

    internal void DeleteSurrounding( int before, int after )
    {
        var left = Math.Max( 0, Start - Math.Max( 0, before ) );
        var right = Math.Min( Text.Length, End + Math.Max( 0, after ) );
        if ( left > 0 && left < Text.Length && char.IsLowSurrogate( Text[left] ) && char.IsHighSurrogate( Text[left - 1] ) )
        {
            left--;
        }

        if ( right > 0 && right < Text.Length && char.IsLowSurrogate( Text[right] ) && char.IsHighSurrogate( Text[right - 1] ) )
        {
            right++;
        }

        if ( left == Start && right == End )
        {
            return;
        }

        Save( false );
        var selected = Text[Start..End];
        Text = Text[..left] + selected + Text[right..];
        var reversed = Caret < (Anchor ?? Caret);
        Caret = reversed ? left : left + selected.Length;
        Anchor = selected.Length == 0 ? null : reversed ? left + selected.Length : left;
        AnchorVisualHint = null;
        _visualSelection = [];
        Revision++;
    }

    internal bool Undo( bool redo = false )
    {
        var source = redo ? _redo : _undo;
        var destination = redo ? _undo : _redo;
        if ( !source.TryPop( out var state ) )
        {
            return false;
        }

        destination.Push( Snapshot );
        Text = state.Text;
        Caret = state.Caret;
        Anchor = state.Anchor;
        AnchorVisualHint = state.AnchorVisualHint;
        VisualHint = state.VisualHint;
        _visualSelection = state.VisualSelection;
        Revision++;
        _typing = false;

        return true;
    }

    private void Save( bool join )
    {
        if ( !join )
        {
            _undo.Push( Snapshot );
        }

        _redo.Clear( );
        _typing = false;
    }

    private string ReplaceRanges( ImmutableArray<SelectionRange> ranges, string inserted, int insertionOffset )
    {
        if ( ranges.IsEmpty )
        {
            return Text[..insertionOffset] + inserted + Text[insertionOffset..];
        }

        var result = new StringBuilder( Text.Length + inserted.Length );
        var sourceOffset = 0;
        foreach ( var range in ranges )
        {
            result.Append( Text, sourceOffset, range.Start - sourceOffset );
            if ( sourceOffset == 0 )
            {
                result.Append( inserted );
            }

            sourceOffset = range.End;
        }

        result.Append( Text, sourceOffset, Text.Length - sourceOffset );

        return result.ToString( );
    }

    private static ImmutableArray<SelectionRange> MergeRanges( IEnumerable<SelectionRange> ranges )
    {
        var ordered = ranges
            .Where( range => range.Start < range.End )
            .OrderBy( range => range.Start )
            .ToArray( );
        if ( ordered.Length == 0 )
        {
            return [];
        }

        var merged = ImmutableArray.CreateBuilder<SelectionRange>( );
        var start = ordered[0].Start;
        var end = ordered[0].End;
        foreach ( var range in ordered.Skip( 1 ) )
        {
            if ( range.Start <= end )
            {
                end = Math.Max( end, range.End );
                continue;
            }

            merged.Add( new( start, end ) );
            start = range.Start;
            end = range.End;
        }

        merged.Add( new( start, end ) );

        return merged.ToImmutable( );
    }

    internal static string Clean( string text )
    {
        var clean = new StringBuilder( text.Length );
        foreach ( var rune in text
                     .Replace( "\r\n", "\n", StringComparison.Ordinal )
                     .Replace( '\r', '\n' )
                     .EnumerateRunes( ) )
        {
            if ( Rune.GetUnicodeCategory( rune ) != UnicodeCategory.Control || rune.Value is 10 or 9 )
            {
                clean.Append( rune.ToString( ) );
            }
        }

        return clean.ToString( );
    }
}
