// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    public void Reset( )
    {
        _weakRuleClassChecks = 0;
        if ( _hasCleanState )
        {
            return;
        }

        _originalClasses = default;
        _pairedBracketTypes = default;
        _pairedBracketValues = default;
        _hasBrackets = default;
        _hasEmbeddings = default;
        _hasIsolates = default;
        _isolatePairs.Clear( );
        _workingClasses = default;
        _workingClassesBuffer = default;
        _resolvedLevels = default;
        _resolvedLevelsBuffer = default;
        _paragraphEmbeddingLevel = default;
        _statusStack.Clear( );
        _x9Map = default;
        _levelRuns.Clear( );
        _isolatedRunMapping = default;
        _pendingIsolateOpenings.Clear( );
        _runLevel = default;
        _runDirection = default;
        _runLength = default;
        _runResolvedClasses = default;
        _runOriginalClasses = default;
        _runLevels = default;
        _runBiDiPairedBracketTypes = default;
        _runPairedBracketValues = default;
        _pendingOpeningBrackets.Clear( );
        _pairedBrackets.Clear( );
        _hasCleanState = true;
    }

    private readonly struct BracketPair : IComparable<BracketPair>
    {
        public BracketPair( int openingIndex, int closingIndex )
        {
            OpeningIndex = openingIndex;
            ClosingIndex = closingIndex;
        }

        public int OpeningIndex { get; }

        public int ClosingIndex { get; }

        public int CompareTo( BracketPair other ) => OpeningIndex.CompareTo( other.OpeningIndex );
    }

    private readonly struct Status
    {
        public Status( sbyte embeddingLevel, BidiClass overrideStatus, bool isolateStatus )
        {
            EmbeddingLevel = embeddingLevel;
            OverrideStatus = overrideStatus;
            IsolateStatus = isolateStatus;
        }

        public sbyte EmbeddingLevel { get; }

        public BidiClass OverrideStatus { get; }

        public bool IsolateStatus { get; }
    }

    private readonly struct LevelRun
    {
        public LevelRun( int start, int length, int level, BidiClass sos, BidiClass eos )
        {
            Start = start;
            Length = length;
            Level = level;
            Sos = sos;
            Eos = eos;
        }

        public int Start { get; }

        public int Length { get; }

        public int Level { get; }

        public BidiClass Sos { get; }

        public BidiClass Eos { get; }
    }
}
