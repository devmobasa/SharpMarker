// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    private void ResolveTerminatorsAndNumbers( BidiClass sos, BidiClass eos, bool hasET, bool hasEN, bool hasES, bool hasCS )
    {
        int i;
        // Rule W5
        if ( hasET && hasEN )
        {
            for ( i = 0; i < _runLength; ++i )
            {
                if ( _runResolvedClasses[i] != BidiClass.EuropeanTerminator )
                {
                    continue;
                }

                // Locate end of sequence
                var sequenceStart = i;
                var sequenceEnd = i;
                while ( sequenceEnd < _runLength && _runResolvedClasses[sequenceEnd] == BidiClass.EuropeanTerminator )
                {
                    sequenceEnd++;
                }

                // Preceded by, or followed by EN?
                if ( (sequenceStart == 0 ? sos : _runResolvedClasses[sequenceStart - 1]) == BidiClass.EuropeanNumber || (
                    sequenceEnd == _runLength ? eos : _runResolvedClasses[sequenceEnd]) == BidiClass.EuropeanNumber )
                {
                    // Change the entire range
                    for ( ; i < sequenceEnd; ++i )
                    {
                        _runResolvedClasses[i] = BidiClass.EuropeanNumber;
                    }
                }

                // continue at end of sequence
                i = sequenceEnd;
            }
        }

        // Rule W6
        if ( hasES || hasET || hasCS )
        {
            for ( i = 0; i < _runLength; ++i )
            {
                ref var resolvedClass = ref _runResolvedClasses[i];
                switch ( resolvedClass )
                {
                    case BidiClass.EuropeanSeparator:
                    case BidiClass.EuropeanTerminator:
                    case BidiClass.CommonSeparator:
                        {
                            resolvedClass = BidiClass.OtherNeutral;
                            break;
                        }
                }
            }
        }

        // Rule W7.
        if ( hasEN )
        {
            var previousStrongClass = sos;
            for ( i = 0; i < _runLength; ++i )
            {
                ref var resolvedClass = ref _runResolvedClasses[i];
                switch ( resolvedClass )
                {
                    case BidiClass.EuropeanNumber:
                        {
                            // If prev strong type was an L change this to L too
                            if ( previousStrongClass == BidiClass.LeftToRight )
                            {
                                _runResolvedClasses[i] = BidiClass.LeftToRight;
                            }

                            break;
                        }

                    case BidiClass.LeftToRight:
                    case BidiClass.RightToLeft:
                        {
                            // Remember previous strong type (NB: AL should already be changed to R)
                            previousStrongClass = resolvedClass;
                            break;
                        }
                }
            }
        }
    }
}
