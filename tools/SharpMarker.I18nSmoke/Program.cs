using SharpMarker.Config;
using SharpMarker.Configurator;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Rendering;

namespace SharpMarker.I18nSmoke;

/// <summary>A trimmed catalogue and native fallback proof. Never initializes Avalonia or opens a display.</summary>
internal static class Program
{
    private static int Main( string[] args )
    {
        if ( !IsValidArguments( args ) )
        {
            Console.Error.WriteLine( "Usage: SharpMarker.I18nSmoke LATIN_FIXTURE_FONT CATALOGUE_FIXTURE_FONT [--system-fonts]" );

            return 2;
        }

        var selected = UiLanguages.Resolve( UiLanguageNames.SimplifiedChinese, new( ), [UiLanguageNames.English, UiLanguageNames.SimplifiedChinese] );
        var text = UiText.SimplifiedChinese;
        var command = new CommandCatalog( new AppConfig( ), text.Commands, text.Drag ).All.Single( entry => entry.Name == CommandNames.ToggleHelp );
        var settings = new SimplifiedChineseInterfaceText( ).Title;
        var about = new SimplifiedChineseCompanionText( ).AboutTitle;
        if ( selected.Language != "zh-CN" || command.Label != "帮助" || settings != "界面" || about != "关于 Wayscriber" )
        {
            throw new InvalidOperationException( "Chinese catalogues did not survive trimming." );
        }

        using var engine = new SkiaTextLayoutEngine( File.ReadAllBytes( args[0] ), fallbackFont: File.ReadAllBytes( args[1] ) );
        var layout = engine.Layout( command.Label + settings, new TextStyle( "sans-serif", LocalNames.FontSize ), null, text.Language );
        if ( layout.Size.Width <= 0 || engine.FaceUsage.Entries < LocalNames.MinimumFaces )
        {
            throw new InvalidOperationException( "Deterministic CJK fallback was not reached." );
        }

        Console.WriteLine( $"{selected.Language}: {command.Label}; {settings}; {about}; CJK fallback faces={engine.FaceUsage.Entries}" );
        if ( args.Length == LocalNames.SystemFontArgumentCount )
        {
            ReportSystemFontCoverage( );
        }

        return 0;
    }

    private static bool IsValidArguments( string[] args ) =>
        args.Length == LocalNames.FixtureArgumentCount ||
        (args.Length == LocalNames.SystemFontArgumentCount && args[2] == LocalNames.SystemFontArgument);

    private static void ReportSystemFontCoverage( )
    {
        try
        {
            Console.WriteLine( $"Optional system CJK coverage: {InterfaceFontCoverage.ContainsGlyph( '界' )}" );
        }
        catch ( Exception error )
        {
            Console.WriteLine( $"Optional system CJK coverage unavailable: {error.Message}" );
        }
    }
}

file static class LocalNames
{
    internal const int FontSize = 14;

    internal const int MinimumFaces = 2;

    internal const int FixtureArgumentCount = 2;

    internal const int SystemFontArgumentCount = 3;

    internal const string SystemFontArgument = "--system-fonts";
}
