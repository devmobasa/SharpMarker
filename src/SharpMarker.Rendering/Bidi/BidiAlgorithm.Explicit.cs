// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    private const int MaximumEmbeddingLevel = 125;

    private struct EmbeddingCounters
    {
        internal int OverflowIsolates;

        internal int OverflowEmbeddings;

        internal int ValidIsolates;

        internal readonly bool CanPush( int level ) => level <= MaximumEmbeddingLevel && OverflowIsolates == 0 && OverflowEmbeddings == 0;
    }

    private void ResolveExplicitEmbeddingLevels( )
    {
        if ( !_hasIsolates && !_hasEmbeddings )
        {
            return;
        }

        var counters = new EmbeddingCounters( );
        _statusStack.Clear( );
        _statusStack.Push( new( _paragraphEmbeddingLevel, BidiClass.OtherNeutral, false ) );
        for ( var index = 0; index < _originalClasses.Length; index++ )
        {
            ResolveExplicitCharacter( index, ref counters );
        }
    }

    private void ResolveExplicitCharacter( int index, ref EmbeddingCounters counters )
    {
        switch ( _originalClasses[index] )
        {
            case BidiClass.RightToLeftEmbedding:
            case BidiClass.LeftToRightEmbedding:
            case BidiClass.RightToLeftOverride:
            case BidiClass.LeftToRightOverride:
                PushEmbedding( index, ref counters );
                break;
            case BidiClass.RightToLeftIsolate:
            case BidiClass.LeftToRightIsolate:
            case BidiClass.FirstStrongIsolate:
                PushIsolate( index, ref counters );
                break;
            case BidiClass.PopDirectionalIsolate:
                PopIsolate( ref counters );
                ApplyEmbedding( index );
                break;
            case BidiClass.PopDirectionalFormat:
                PopEmbedding( ref counters );
                break;
            case BidiClass.ParagraphSeparator:
                _resolvedLevels[index] = _paragraphEmbeddingLevel;
                break;
            case BidiClass.BoundaryNeutral:
                break;
            default:
                ApplyEmbedding( index );
                break;
        }
    }

    private void PushEmbedding( int index, ref EmbeddingCounters counters )
    {
        var kind = _originalClasses[index];
        var right = kind is BidiClass.RightToLeftEmbedding or BidiClass.RightToLeftOverride;
        var level = NextEmbeddingLevel( right );
        if ( counters.CanPush( level ) )
        {
            var direction = kind switch
            {
                BidiClass.RightToLeftOverride => BidiClass.RightToLeft,
                BidiClass.LeftToRightOverride => BidiClass.LeftToRight,
                _ => BidiClass.OtherNeutral
            };
            _statusStack.Push( new( level, direction, false ) );
            _resolvedLevels[index] = level;
        }
        else if ( counters.OverflowIsolates == 0 )
        {
            counters.OverflowEmbeddings++;
        }
    }

    private sbyte NextEmbeddingLevel( bool right )
    {
        var level = _statusStack.Peek( ).EmbeddingLevel;

        return ( sbyte ) (right ? (level + 1) | 1 : (level + 2) & ~1);
    }

    private void PushIsolate( int index, ref EmbeddingCounters counters )
    {
        var kind = _originalClasses[index];
        if ( kind == BidiClass.FirstStrongIsolate )
        {
            var end = _isolatePairs.GetValueOrDefault( index, _originalClasses.Length );
            var direction = ResolveEmbeddingLevel( _originalClasses.Slice( index + 1, end - index - 1 ) );
            kind = direction == 1 ? BidiClass.RightToLeftIsolate : BidiClass.LeftToRightIsolate;
        }

        ApplyEmbedding( index );
        var level = NextEmbeddingLevel( kind == BidiClass.RightToLeftIsolate );
        if ( counters.CanPush( level ) )
        {
            counters.ValidIsolates++;
            _statusStack.Push( new( level, BidiClass.OtherNeutral, true ) );
        }
        else
        {
            counters.OverflowIsolates++;
        }
    }

    private void ApplyEmbedding( int index )
    {
        var current = _statusStack.Peek( );
        _resolvedLevels[index] = current.EmbeddingLevel;
        if ( current.OverrideStatus != BidiClass.OtherNeutral )
        {
            _workingClasses[index] = current.OverrideStatus;
        }
    }

    private void PopIsolate( ref EmbeddingCounters counters )
    {
        if ( counters.OverflowIsolates > 0 )
        {
            counters.OverflowIsolates--;
        }
        else if ( counters.ValidIsolates != 0 )
        {
            counters.OverflowEmbeddings = 0;
            while ( !_statusStack.Peek( ).IsolateStatus )
            {
                _statusStack.Pop( );
            }

            _statusStack.Pop( );
            counters.ValidIsolates--;
        }
    }

    private void PopEmbedding( ref EmbeddingCounters counters )
    {
        if ( counters.OverflowIsolates != 0 )
        {
            return;
        }

        if ( counters.OverflowEmbeddings > 0 )
        {
            counters.OverflowEmbeddings--;
        }
        else if ( !_statusStack.Peek( ).IsolateStatus && _statusStack.Count >= 2 )
        {
            _statusStack.Pop( );
        }
    }
}
