// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    private List<BracketPair> LocatePairedBrackets( )
    {
        // Clear work collections
        _pendingOpeningBrackets.Clear( );
        _pairedBrackets.Clear( );
        // Since List.Sort is expensive on memory if called often (it internally
        // allocates an ArraySorted object) and since we will rarely have many
        // items in this list (most paragraphs will only have a handful of bracket
        // pairs - if that), we use a simple linear lookup and insert most of the
        // time.  If there are more that `sortLimit` paired brackets we abort th
        // linear searching/inserting and using List.Sort at the end.
        const int sortLimit = 8;
        // Process all characters in the run, looking for paired brackets
        for ( int i = 0, length = _runLength; i < length; i++ )
        {
            // Ignore non-neutral characters
            if ( _runResolvedClasses[i] != BidiClass.OtherNeutral )
            {
                continue;
            }

            switch ( _runBiDiPairedBracketTypes[i] )
            {
                case BidiPairedBracketType.Open:
                    if ( _pendingOpeningBrackets.Count == MaxPairedBracketDepth )
                    {
                        goto exit;
                    }

                    _pendingOpeningBrackets.Insert( 0, i );
                    break;
                case BidiPairedBracketType.Close:
                    // see if there is a match
                    for ( var j = 0; j < _pendingOpeningBrackets.Count; j++ )
                    {
                        if ( _runPairedBracketValues[i] != _runPairedBracketValues[_pendingOpeningBrackets[j]] )
                        {
                            continue;
                        }

                        // Add this paired bracket set
                        var opener = _pendingOpeningBrackets[j];
                        if ( _pairedBrackets.Count < sortLimit )
                        {
                            var ppi = 0;
                            while ( ppi < _pairedBrackets.Count && _pairedBrackets[ppi].OpeningIndex < opener )
                            {
                                ppi++;
                            }

                            _pairedBrackets.Insert( ppi, new BracketPair( opener, i ) );
                        }
                        else
                        {
                            _pairedBrackets.Add( new BracketPair( opener, i ) );
                        }

                        // remove up to and including matched opener
                        _pendingOpeningBrackets.RemoveRange( 0, j + 1 );
                        break;
                    }

                    break;
            }
        }

    exit:
        // Is a sort pending?
        if ( _pairedBrackets.Count > sortLimit )
        {
            _pairedBrackets.Sort( );
        }

        return _pairedBrackets;
    }

    private BidiClass InspectPairedBracket( in BracketPair bracketPair )
    {
        var directionFromLevel = DirectionFromLevel( _runLevel );
        var directionOpposite = BidiClass.OtherNeutral;
        for ( var i = bracketPair.OpeningIndex + 1; i < bracketPair.ClosingIndex; i++ )
        {
            var dir = GetStrongClassN0( _runResolvedClasses[i] );
            if ( dir == BidiClass.OtherNeutral )
            {
                continue;
            }

            if ( dir == directionFromLevel )
            {
                return dir;
            }

            directionOpposite = dir;
        }

        return directionOpposite;
    }

    private BidiClass InspectBeforePairedBracket( in BracketPair bracketPair, BidiClass sos )
    {
        for ( var i = bracketPair.OpeningIndex - 1; i >= 0; --i )
        {
            var direction = GetStrongClassN0( _runResolvedClasses[i] );
            if ( direction != BidiClass.OtherNeutral )
            {
                return direction;
            }
        }

        return sos;
    }

    private void SetPairedBracketDirection( in BracketPair pairedBracket, BidiClass direction )
    {
        // Set the direction of the brackets
        _runResolvedClasses[pairedBracket.OpeningIndex] = direction;
        _runResolvedClasses[pairedBracket.ClosingIndex] = direction;
        // Set the directionality of NSM's inside the brackets
        // BN  characters (such as ZWJ or ZWSP) that appear between the base bracket character
        // and the nonspacing mark should be ignored.
        for ( int i = pairedBracket.OpeningIndex + 1; i < pairedBracket.ClosingIndex; i++ )
        {
            if ( _runOriginalClasses[i] == BidiClass.NonspacingMark )
            {
                _runResolvedClasses[i] = direction;
            }
            else if ( _runOriginalClasses[i] != BidiClass.BoundaryNeutral )
            {
                break;
            }
        }

        // Set the directionality of NSM's following the brackets
        for ( int i = pairedBracket.ClosingIndex + 1; i < _runLength; i++ )
        {
            if ( _runOriginalClasses[i] == BidiClass.NonspacingMark )
            {
                _runResolvedClasses[i] = direction;
            }
            else if ( _runOriginalClasses[i] != BidiClass.BoundaryNeutral )
            {
                break;
            }
        }
    }
}
