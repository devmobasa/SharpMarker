// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using System.Runtime.CompilerServices;
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    private void ResetWhitespaceLevels( )
    {
        for ( var i = 0; i < _resolvedLevels.Length; i++ )
        {
            var originalClass = _originalClasses[i];
            switch ( originalClass )
            {
                case BidiClass.ParagraphSeparator:
                case BidiClass.SegmentSeparator:
                    {
                        // Rule L1, clauses one and two.
                        _resolvedLevels[i] = _paragraphEmbeddingLevel;
                        // Rule L1, clause three.
                        for ( var j = i - 1; j >= 0; --j )
                        {
                            if ( IsWhitespace( _originalClasses[j] ) )
                            {
                                // including format codes
                                _resolvedLevels[j] = _paragraphEmbeddingLevel;
                            }
                            else
                            {
                                break;
                            }
                        }

                        break;
                    }
            }
        }

        // Rule L1, clause four.
        for ( var j = _resolvedLevels.Length - 1; j >= 0; j-- )
        {
            if ( IsWhitespace( _originalClasses[j] ) )
            { // including format codes
                _resolvedLevels[j] = _paragraphEmbeddingLevel;
            }
            else
            {
                break;
            }
        }
    }

    private void AssignLevelsToCodePointsRemovedByX9( )
    {
        // Redundant?
        if ( !_hasIsolates && !_hasEmbeddings )
        {
            return;
        }

        // No-op?
        if ( _workingClasses.Length == 0 )
        {
            return;
        }

        // Fix up first character
        if ( _resolvedLevels[0] < 0 )
        {
            _resolvedLevels[0] = _paragraphEmbeddingLevel;
        }

        if ( IsRemovedByX9( _originalClasses[0] ) )
        {
            _workingClasses[0] = _originalClasses[0];
        }

        for ( int i = 1, length = _workingClasses.Length; i < length; i++ )
        {
            var originalClass = _originalClasses[i];
            if ( IsRemovedByX9( originalClass ) )
            {
                _workingClasses[i] = originalClass;
                _resolvedLevels[i] = _resolvedLevels[i - 1];
            }
        }
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static bool IsWhitespace( BidiClass biDiClass )
    {
        const uint mask = (1U << ( int ) BidiClass.LeftToRightEmbedding) | (1U << ( int ) BidiClass.RightToLeftEmbedding) | (1U << ( int ) BidiClass.
            LeftToRightOverride) | (1U << ( int ) BidiClass.RightToLeftOverride) | (1U << ( int ) BidiClass.PopDirectionalFormat) | (1U << ( int )
                BidiClass.LeftToRightIsolate) | (1U << ( int ) BidiClass.RightToLeftIsolate) | (1U << ( int ) BidiClass.FirstStrongIsolate) | (1U << (
                    int ) BidiClass.PopDirectionalIsolate) | (1U << ( int ) BidiClass.BoundaryNeutral) | (1U << ( int ) BidiClass.WhiteSpace);
        return ((1U << ( int ) biDiClass) & mask) != 0U;
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static BidiClass DirectionFromLevel( int level ) => ((level & 0x1) == 0) ? BidiClass.LeftToRight : BidiClass.RightToLeft;

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static bool IsRemovedByX9( BidiClass biDiClass )
    {
        const uint mask = (1U << ( int ) BidiClass.LeftToRightEmbedding) | (1U << ( int ) BidiClass.RightToLeftEmbedding) | (1U << ( int ) BidiClass.
            LeftToRightOverride) | (1U << ( int ) BidiClass.RightToLeftOverride) | (1U << ( int ) BidiClass.PopDirectionalFormat) | (1U << ( int )
                BidiClass.BoundaryNeutral);
        return ((1U << ( int ) biDiClass) & mask) != 0U;
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static bool IsNeutralClass( BidiClass direction )
    {
        const uint mask = (1U << ( int ) BidiClass.ParagraphSeparator) | (1U << ( int ) BidiClass.SegmentSeparator) | (1U << ( int ) BidiClass.
            WhiteSpace) | (1U << ( int ) BidiClass.OtherNeutral) | (1U << ( int ) BidiClass.RightToLeftIsolate) | (1U << ( int ) BidiClass.
                LeftToRightIsolate) | (1U << ( int ) BidiClass.FirstStrongIsolate) | (1U << ( int ) BidiClass.PopDirectionalIsolate);
        return ((1U << ( int ) direction) & mask) != 0U;
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static BidiClass GetStrongClassN0( BidiClass direction )
    {
        switch ( direction )
        {
            case BidiClass.EuropeanNumber:
            case BidiClass.ArabicNumber:
            case BidiClass.ArabicLetter:
            case BidiClass.RightToLeft:
                return BidiClass.RightToLeft;
            case BidiClass.LeftToRight:
                return BidiClass.LeftToRight;
            default:
                return BidiClass.OtherNeutral;
        }
    }
}
