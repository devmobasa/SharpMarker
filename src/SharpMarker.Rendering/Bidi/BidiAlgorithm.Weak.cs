// Copyright (c) Six Labors. Licensed under the Apache License, Version 2.0.
// Adapted from Avalonia 12.1.4; see THIRD-PARTY-NOTICES.md.
using Avalonia.Media.TextFormatting.Unicode;

namespace SharpMarker.Rendering.Bidi;

internal sealed partial class BidiAlgorithm
{
    private void ProcessIsolatedRunSequence( BidiClass sos, BidiClass eos, int runLevel )
    {
        // Create mappings onto the underlying data
        var isolatedRunMapping = _isolatedRunMapping.AsSlice( );
        _runResolvedClasses = new MappedArraySlice<BidiClass>( _workingClasses, isolatedRunMapping );
        _runOriginalClasses = new MappedArraySlice<BidiClass>( _originalClasses, isolatedRunMapping );
        _runLevels = new MappedArraySlice<sbyte>( _resolvedLevels, isolatedRunMapping );
        if ( _hasBrackets )
        {
            _runBiDiPairedBracketTypes = new MappedArraySlice<BidiPairedBracketType>( _pairedBracketTypes, isolatedRunMapping );
            _runPairedBracketValues = new MappedArraySlice<int>( _pairedBracketValues, isolatedRunMapping );
        }

        _runLevel = runLevel;
        _runDirection = DirectionFromLevel( runLevel );
        _runLength = _runResolvedClasses.Length;
        // Rule W1
        // Also, set hasXX flags
        int i;
        var previousClass = sos;
        const uint isolateMask = (1U << ( int ) BidiClass.LeftToRightIsolate) | (1U << ( int ) BidiClass.RightToLeftIsolate) | (1U << ( int ) BidiClass.
            FirstStrongIsolate) | (1U << ( int ) BidiClass.PopDirectionalIsolate);
        const uint wRulesMask = (1U << ( int ) BidiClass.EuropeanNumber) | (1U << ( int ) BidiClass.ArabicLetter) | (1U << ( int ) BidiClass.
            EuropeanSeparator) |
            (1U << ( int ) BidiClass.CommonSeparator) | (1U << ( int ) BidiClass.ArabicNumber) | (1U << ( int ) BidiClass.EuropeanTerminator);
        uint wRules = 0;
        for ( i = 0; i < _runLength; i++ )
        {
            var resolvedClass = _runResolvedClasses[i];
            if ( resolvedClass == BidiClass.NonspacingMark )
            {
                _runResolvedClasses[i] = previousClass;
            }
            else
            {
                var classBit = 1U << ( int ) resolvedClass;
                if ( (classBit & isolateMask) != 0U )
                {
                    previousClass = BidiClass.OtherNeutral;
                }
                else
                {
                    wRules |= classBit & wRulesMask;
                    previousClass = resolvedClass;
                }
            }
        }

        // By tracking the types of characters known to be in the current run, we can
        // skip some of the rules that we know won't apply.
        var hasEN = (wRules & (1U << ( int ) BidiClass.EuropeanNumber)) != 0U;
        var hasAL = (wRules & (1U << ( int ) BidiClass.ArabicLetter)) != 0U;
        var hasES = (wRules & (1U << ( int ) BidiClass.EuropeanSeparator)) != 0U;
        var hasCS = (wRules & (1U << ( int ) BidiClass.CommonSeparator)) != 0U;
        var hasAN = (wRules & (1U << ( int ) BidiClass.ArabicNumber)) != 0U;
        var hasET = (wRules & (1U << ( int ) BidiClass.EuropeanTerminator)) != 0U;
        // Rule W2
        if ( hasEN )
        {
            var previousStrong = BidiClass.OtherNeutral;
            for ( i = 0; i < _runLength; i++ )
            {
                _weakRuleClassChecks++;
                var resolvedClass = _runResolvedClasses[i];
                if ( resolvedClass == BidiClass.EuropeanNumber && previousStrong == BidiClass.ArabicLetter )
                {
                    _runResolvedClasses[i] = BidiClass.ArabicNumber;
                    hasAN = true;
                }
                else if ( resolvedClass is BidiClass.LeftToRight or BidiClass.RightToLeft or BidiClass.ArabicLetter )
                {
                    previousStrong = resolvedClass;
                }
            }
        }

        ResolveSeparators( hasAL, hasES, hasCS, hasEN, hasAN );
        ResolveTerminatorsAndNumbers( sos, eos, hasET, hasEN, hasES, hasCS );
        ResolveNeutrals( sos, eos );
    }

    private void ResolveSeparators( bool hasAL, bool hasES, bool hasCS, bool hasEN, bool hasAN )
    {
        int i;
        // Rule W3
        if ( hasAL )
        {
            for ( i = 0; i < _runLength; i++ )
            {
                if ( _runResolvedClasses[i] == BidiClass.ArabicLetter )
                {
                    _runResolvedClasses[i] = BidiClass.RightToLeft;
                }
            }
        }

        // Rule W4
        if ( (hasES || hasCS) && (hasEN || hasAN) )
        {
            for ( i = 1; i < _runLength - 1; ++i )
            {
                ref var resolvedClass = ref _runResolvedClasses[i];
                if ( resolvedClass == BidiClass.EuropeanSeparator )
                {
                    var previousSeparatorClass = _runResolvedClasses[i - 1];
                    var nextSeparatorClass = _runResolvedClasses[i + 1];
                    if ( previousSeparatorClass == BidiClass.EuropeanNumber && nextSeparatorClass == BidiClass.EuropeanNumber )
                    {
                        // ES between EN and EN
                        resolvedClass = BidiClass.EuropeanNumber;
                    }
                }
                else if ( resolvedClass == BidiClass.CommonSeparator )
                {
                    var previousSeparatorClass = _runResolvedClasses[i - 1];
                    var nextSeparatorClass = _runResolvedClasses[i + 1];
                    if ( (previousSeparatorClass == BidiClass.ArabicNumber && nextSeparatorClass == BidiClass.ArabicNumber) || (
                        previousSeparatorClass == BidiClass.EuropeanNumber && nextSeparatorClass == BidiClass.EuropeanNumber) )
                    {
                        // CS between (AN and AN) or (EN and EN)
                        resolvedClass = previousSeparatorClass;
                    }
                }
            }
        }


    }
}
