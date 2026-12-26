using Wayscriber.Config;
using Wayscriber.Services.Diagnostics;
using Wayscriber.Services.Shortcuts;
using Wayscriber.TestSupport;

namespace Wayscriber.App.Tests;

/// <summary>A complete test catalogue registered through the same resolver as shipped catalogues.</summary>
internal static class ApplicationTestLanguages
{
    internal static ApplicationLanguages Create( ) => new( new Dictionary<string, Func<ApplicationText>>
    {
        [UiLanguageNames.English] = static ( ) => ApplicationLanguages.Shipped.Resolve( UiLanguageNames.English ).Text,
        [UiLanguageNames.SimplifiedChinese] = CreatePseudo
        // The pseudo-locale stands in for the Chinese interface, so whether this machine has CJK fonts does not change its notices.
    }, static ( ) => new( ), static _ => true );

    private static ApplicationText CreatePseudo( ) => new( PseudoLocale.Text with { Language = UiLanguageNames.SimplifiedChinese },
        new EnglishTrayText( PseudoLocale.Expand ), new EnglishServiceText( PseudoLocale.Expand ),
        new EnglishSessionFailureText( PseudoLocale.Expand ), new EnglishSettingsWriteText( PseudoLocale.Expand ),
        new EnglishDoctorText( PseudoLocale.Expand ), CreateWayscriberPseudo( ), new EnglishCliText( ) );

    private static WayscriberText CreateWayscriberPseudo( )
    {
        var english = new EnglishWayscriberText( );
        var captions = Enum.GetValues<WayscriberCaption>( )
            .ToDictionary( caption => caption, caption => PseudoLocale.Expand( english.Caption( caption ) ) );

        return new PseudoWayscriberText( captions );
    }

    private sealed class PseudoWayscriberText( IReadOnlyDictionary<WayscriberCaption, string> captions ) : WayscriberText( captions );
}
