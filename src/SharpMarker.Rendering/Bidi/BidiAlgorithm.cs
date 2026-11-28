// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using System.Runtime.CompilerServices;
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    private bool _hasCleanState = true;

    private long _weakRuleClassChecks;

    private ArraySlice<BidiClass> _originalClasses;

    private ArraySlice<BidiPairedBracketType> _pairedBracketTypes;

    private ArraySlice<int> _pairedBracketValues;

    private bool _hasBrackets;

    private bool _hasEmbeddings;

    private bool _hasIsolates;

    private readonly Dictionary<int, int> _isolatePairs = new( );

    private ArraySlice<BidiClass> _workingClasses;

    private ArrayBuilder<BidiClass> _workingClassesBuffer;

    private ArraySlice<sbyte> _resolvedLevels;

    private ArrayBuilder<sbyte> _resolvedLevelsBuffer;

    private sbyte _paragraphEmbeddingLevel;

    private readonly Stack<Status> _statusStack = new( );

    private ArrayBuilder<int> _x9Map;

    private readonly List<LevelRun> _levelRuns = new( );

    private ArrayBuilder<int> _isolatedRunMapping;

    private readonly Stack<int> _pendingIsolateOpenings = new( );

    private int _runLevel;

    private BidiClass _runDirection;

    private int _runLength;

    private MappedArraySlice<BidiClass> _runResolvedClasses;

    private MappedArraySlice<BidiClass> _runOriginalClasses;

    private MappedArraySlice<sbyte> _runLevels;

    private MappedArraySlice<BidiPairedBracketType> _runBiDiPairedBracketTypes;

    private MappedArraySlice<int> _runPairedBracketValues;

    private const int MaxPairedBracketDepth = 63;

    private readonly List<int> _pendingOpeningBrackets = new( );

    private readonly List<BracketPair> _pairedBrackets = new( );

    public BidiAlgorithm( )
    {
    }

    public ArraySlice<sbyte> ResolvedLevels => _resolvedLevels;

    public int ResolvedParagraphEmbeddingLevel => _paragraphEmbeddingLevel;

    internal long WeakRuleClassChecks => _weakRuleClassChecks;

    public void Process( ArraySlice<BidiClass> types, ArraySlice<BidiPairedBracketType> pairedBracketTypes, ArraySlice<int> pairedBracketValues,
         sbyte paragraphEmbeddingLevel, bool? hasBrackets, bool? hasEmbeddings, bool? hasIsolates, ArraySlice<sbyte>? outLevels )
    {
        // Reset state
        Reset( );
        if ( types.IsEmpty )
        {
            return;
        }

        _hasCleanState = false;
        // Setup original types and working types
        _originalClasses = types;
        _workingClasses = _workingClassesBuffer.Add( types );
        // Capture paired bracket values and types
        _pairedBracketTypes = pairedBracketTypes;
        _pairedBracketValues = pairedBracketValues;
        // Store things we know
        _hasBrackets = hasBrackets ?? _pairedBracketTypes.Length == _originalClasses.Length;
        _hasEmbeddings = hasEmbeddings ?? true;
        _hasIsolates = hasIsolates ?? true;
        // Find all isolate pairs
        FindIsolatePairs( );
        // Resolve the paragraph embedding level
        if ( paragraphEmbeddingLevel == 2 )
        {
            _paragraphEmbeddingLevel = ResolveEmbeddingLevel( _originalClasses );
        }
        else
        {
            _paragraphEmbeddingLevel = paragraphEmbeddingLevel;
        }

        // Create resolved levels buffer
        if ( outLevels.HasValue )
        {
            if ( outLevels.Value.Length != _originalClasses.Length )
            {
                throw new ArgumentException( "Out levels must be the same length as the input data" );
            }

            _resolvedLevels = outLevels.Value;
        }
        else
        {
            _resolvedLevels = _resolvedLevelsBuffer.Add( _originalClasses.Length );
            _resolvedLevels.Fill( _paragraphEmbeddingLevel );
        }

        // Resolve explicit embedding levels (Rules X1-X8)
        ResolveExplicitEmbeddingLevels( );
        // Build the rule X9 map
        BuildX9RemovalMap( );
        // Process all isolated run sequences
        ProcessIsolatedRunSequences( );
        // Reset whitespace levels
        ResetWhitespaceLevels( );
        // Clean up
        AssignLevelsToCodePointsRemovedByX9( );
    }

    public sbyte ResolveEmbeddingLevel( ArraySlice<BidiClass> data )
    {
        // P2
        for ( var i = 0; i < data.Length; ++i )
        {
            switch ( data[i] )
            {
                case BidiClass.LeftToRight:
                    // P3
                    return 0;
                case BidiClass.ArabicLetter:
                case BidiClass.RightToLeft:
                    // P3
                    return 1;
                case BidiClass.FirstStrongIsolate:
                case BidiClass.LeftToRightIsolate:
                case BidiClass.RightToLeftIsolate:
                    // Skip isolate pairs
                    // (Because we're working with a slice, we need to adjust the indices
                    //  we're using for the isolatePairs map)
                    if ( _isolatePairs.TryGetValue( data.Start + i, out i ) )
                    {
                        i -= data.Start;
                    }
                    else
                    {
                        i = data.Length;
                    }

                    break;
            }
        }

        // P3
        return 0;
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private static bool IsIsolateStart( BidiClass type )
    {
        const uint mask = (1U << ( int ) BidiClass.LeftToRightIsolate) |
            (1U << ( int ) BidiClass.RightToLeftIsolate) | (1U << ( int ) BidiClass.FirstStrongIsolate);
        return ((1U << ( int ) type) & mask) != 0U;
    }

    private void FindIsolatePairs( )
    {
        // Redundant?
        if ( !_hasIsolates )
        {
            return;
        }

        // Lets double check this as we go and clear the flag
        // if there actually aren't any isolate pairs as this might
        // mean we can skip some later steps
        _hasIsolates = false;
        // BD9...
        _pendingIsolateOpenings.Clear( );
        for ( var i = 0; i < _originalClasses.Length; i++ )
        {
            var t = _originalClasses[i];
            switch ( t )
            {
                case BidiClass.LeftToRightIsolate:
                case BidiClass.RightToLeftIsolate:
                case BidiClass.FirstStrongIsolate:
                    {
                        _pendingIsolateOpenings.Push( i );
                        _hasIsolates = true;
                        break;
                    }

                case BidiClass.PopDirectionalIsolate:
                    {
                        if ( _pendingIsolateOpenings.Count > 0 )
                        {
                            _isolatePairs.Add( _pendingIsolateOpenings.Pop( ), i );
                        }

                        _hasIsolates = true;
                        break;
                    }
            }
        }
    }
}
