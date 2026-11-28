// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    private void ResolveNeutrals( BidiClass sos, BidiClass eos )
    {
        int i;
        // Rule N0 - process bracket pairs
        if ( _hasBrackets )
        {
            int count;
            var pairedBrackets = LocatePairedBrackets( );
            for ( i = 0, count = pairedBrackets.Count; i < count; i++ )
            {
                var pairedBracket = pairedBrackets[i];
                var strongDirection = InspectPairedBracket( pairedBracket );
                // Case "d" - no strong types in the brackets, ignore
                if ( strongDirection == BidiClass.OtherNeutral )
                {
                    continue;
                }

                // Case "b" - strong type found that matches the embedding direction
                if ( (strongDirection == BidiClass.LeftToRight || strongDirection == BidiClass.RightToLeft) && strongDirection == _runDirection )
                {
                    SetPairedBracketDirection( pairedBracket, strongDirection );
                    continue;
                }

                // Case "c" - found opposite strong type found, look before to establish context
                strongDirection = InspectBeforePairedBracket( pairedBracket, sos );
                if ( strongDirection == _runDirection || strongDirection == BidiClass.OtherNeutral )
                {
                    strongDirection = _runDirection;
                }

                SetPairedBracketDirection( pairedBracket, strongDirection );
            }
        }

        // Rules N1 and N2 - resolve neutral types
        for ( i = 0; i < _runLength; ++i )
        {
            var resolvedClass = _runResolvedClasses[i];
            if ( IsNeutralClass( resolvedClass ) )
            {
                // Locate end of sequence
                var seqStart = i;
                var seqEnd = i;
                while ( seqEnd < _runLength && IsNeutralClass( _runResolvedClasses[seqEnd] ) )
                {
                    seqEnd++;
                }

                // Work out the preceding class
                BidiClass classBefore;
                if ( seqStart == 0 )
                {
                    classBefore = sos;
                }
                else
                {
                    classBefore = _runResolvedClasses[seqStart - 1];
                    switch ( classBefore )
                    {
                        case BidiClass.ArabicNumber:
                        case BidiClass.EuropeanNumber:
                            {
                                classBefore = BidiClass.RightToLeft;
                                break;
                            }
                    }
                }

                // Work out the following class
                BidiClass classAfter;
                if ( seqEnd == _runLength )
                {
                    classAfter = eos;
                }
                else
                {
                    classAfter = _runResolvedClasses[seqEnd];
                    switch ( classAfter )
                    {
                        case BidiClass.ArabicNumber:
                        case BidiClass.EuropeanNumber:
                            {
                                classAfter = BidiClass.RightToLeft;
                                break;
                            }
                    }
                }

                // Work out the final resolved type
                BidiClass finalResolveClass;
                if ( classBefore == classAfter )
                {
                    // Rule N1
                    finalResolveClass = classBefore;
                }
                else
                {
                    // Rule N2
                    finalResolveClass = _runDirection;
                }

                // Apply changes
                for ( var j = seqStart; j < seqEnd; j++ )
                {
                    _runResolvedClasses[j] = finalResolveClass;
                }

                // continue after this run
                i = seqEnd;
            }
        }

        ResolveImplicitLevels( );
    }

    private void ResolveImplicitLevels( )
    {
        int i;
        // Rules I1 and I2 - resolve implicit types
        if ( (_runLevel & 0x01) == 0 )
        {
            // Rule I1 - even
            for ( i = 0; i < _runLength; i++ )
            {
                var resolvedClass = _runResolvedClasses[i];
                ref var currentRunLevel = ref _runLevels[i];
                switch ( resolvedClass )
                {
                    case BidiClass.RightToLeft:
                        {
                            currentRunLevel++;
                            break;
                        }

                    case BidiClass.ArabicNumber:
                    case BidiClass.EuropeanNumber:
                        {
                            currentRunLevel += 2;
                            break;
                        }
                }
            }
        }
        else
        {
            // Rule I2 - odd
            for ( i = 0; i < _runLength; i++ )
            {
                var resolvedClass = _runResolvedClasses[i];
                ref var currentRunLevel = ref _runLevels[i];
                if ( resolvedClass != BidiClass.RightToLeft )
                {
                    currentRunLevel++;
                }
            }
        }
    }
}
