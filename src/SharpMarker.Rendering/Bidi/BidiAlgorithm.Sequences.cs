// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using System.Runtime.CompilerServices;
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    private void BuildX9RemovalMap( )
    {
        // Reserve room for the x9 map
        _x9Map.Length = _originalClasses.Length;
        if ( _hasEmbeddings || _hasIsolates )
        {
            // Build a map the removes all x9 characters
            var j = 0;
            for ( var i = 0; i < _originalClasses.Length; i++ )
            {
                if ( !IsRemovedByX9( _originalClasses[i] ) )
                {
                    _x9Map[j++] = i;
                }
            }

            // Set the final length
            _x9Map.Length = j;
        }
        else
        {
            for ( int i = 0, count = _originalClasses.Length; i < count; i++ )
            {
                _x9Map[i] = i;
            }
        }
    }

    [MethodImpl( MethodImplOptions.AggressiveInlining )]
    private int MapX9( int index ) => _x9Map[index];

    private void AddLevelRun( int start, int length, int level )
    {
        // Get original indices to first and last character in this run
        var firstCharIndex = MapX9( start );
        var lastCharIndex = MapX9( start + length - 1 );
        // Work out sos
        var i = firstCharIndex - 1;
        while ( i >= 0 && IsRemovedByX9( _originalClasses[i] ) )
        {
            i--;
        }

        var prevLevel = i < 0 ? _paragraphEmbeddingLevel : _resolvedLevels[i];
        var sos = DirectionFromLevel( Math.Max( prevLevel, level ) );
        // Work out eos
        var lastType = _workingClasses[lastCharIndex];
        int nextLevel;
        if ( IsIsolateStart( lastType ) )
        {
            nextLevel = _paragraphEmbeddingLevel;
        }
        else
        {
            i = lastCharIndex + 1;
            while ( i < _originalClasses.Length && IsRemovedByX9( _originalClasses[i] ) )
            {
                i++;
            }

            nextLevel = i >= _originalClasses.Length ? _paragraphEmbeddingLevel : _resolvedLevels[i];
        }

        var eos = DirectionFromLevel( Math.Max( nextLevel, level ) );
        // Add the run
        _levelRuns.Add( new LevelRun( start, length, level, sos, eos ) );
    }

    private void FindLevelRuns( )
    {
        var currentLevel = -1;
        var runStart = 0;
        for ( var i = 0; i < _x9Map.Length; ++i )
        {
            int level = _resolvedLevels[MapX9( i )];
            if ( level == currentLevel )
            {
                continue;
            }

            if ( currentLevel != -1 )
            {
                AddLevelRun( runStart, i - runStart, currentLevel );
            }

            currentLevel = level;
            runStart = i;
        }

        // Don't forget the final level run
        if ( currentLevel != -1 )
        {
            AddLevelRun( runStart, _x9Map.Length - runStart, currentLevel );
        }
    }

    private int FindRunForIndex( int index )
    {
        for ( var i = 0; i < _levelRuns.Count; i++ )
        {
            // Passed index is for the original non-x9 filtered data, however
            // the level run ranges are for the x9 filtered data.  Convert before
            // comparing
            if ( MapX9( _levelRuns[i].Start ) == index )
            {
                return i;
            }
        }

        throw new InvalidOperationException( "Internal error" );
    }

    private void ProcessIsolatedRunSequences( )
    {
        // Find all runs with the same level
        FindLevelRuns( );
        // Process them one at a time by first building
        // a mapping using slices from the x9 map for each
        // run section that needs to be joined together to
        // form an complete run.  That full run mapping
        // will be placed in _isolatedRunMapping and then
        // processed by ProcessIsolatedRunSequence().
        while ( _levelRuns.Count > 0 )
        {
            // Clear the mapping
            _isolatedRunMapping.Clear( );
            // Combine mappings from this run and all runs that continue on from it
            var runIndex = 0;
            BidiClass eos;
            var sos = _levelRuns[0].Sos;
            var level = _levelRuns[0].Level;
            while ( true )
            {
                // Get the run
                var r = _levelRuns[runIndex];
                // The eos of the isolating run is the eos of the
                // last level run that comprises it.
                eos = r.Eos;
                // Remove this run as we've now processed it
                _levelRuns.RemoveAt( runIndex );
                // Add the x9 map indices for the run range to the mapping
                // for this isolated run
                _isolatedRunMapping.Add( _x9Map.AsSlice( r.Start, r.Length ) );
                // Get the last character and see if it's an isolating run with a matching
                // PDI and concatenate that run to this one
                var lastCharacterIndex = _isolatedRunMapping[_isolatedRunMapping.Length - 1];
                var lastType = _originalClasses[lastCharacterIndex];
                if ( IsIsolateStart( lastType ) && _isolatePairs.TryGetValue( lastCharacterIndex, out var nextRunIndex ) )
                {
                    // Find the continuing run index
                    runIndex = FindRunForIndex( nextRunIndex );
                }
                else
                {
                    break;
                }
            }

            // Process this isolated run
            ProcessIsolatedRunSequence( sos, eos, level );
        }
    }
}
