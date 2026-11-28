using Avalonia;
using Avalonia.Controls;
using Avalonia.Platform;
using Avalonia.Threading;
using SharpMarker.Domain;
using SharpMarker.Services.Portals;
using SharpMarker.Services.Processes;

namespace SharpMarker.Configurator;

internal static class CompanionPlatform
{
    internal static async Task<FolderRevealOutcome> RevealAsync( string file, CancellationToken stop )
    {
        if ( OperatingSystem.IsWindows( ) )
        {
            return WindowsFolderOpener.Reveal( file, stop );
        }

        if ( !OperatingSystem.IsMacOS( ) )
        {
            return await new FolderReveal( DesktopHelper.ForThisProcess( ) ).RevealAsync( file, stop );
        }

        var folder = Path.GetDirectoryName( Path.GetFullPath( file ) )!;
        var result = await new ProcessRunner( ).RunAsync( "/usr/bin/open", ["--", folder],
            new( TimeSpan.FromSeconds( OpenTimeoutSeconds ), Lifetime: ChildLifetime.SurviveParent ),
            cancellationToken: stop );

        return result.Success ? FolderRevealOutcome.Opened : FolderRevealOutcome.Failed;
    }

    internal static void FollowAppearance( EditorWindow window )
    {
        var settings = Application.Current?.PlatformSettings;
        if ( settings is null )
        {
            return;
        }

        var closed = false;

        void Apply( PlatformColorValues values ) => window.ApplyDesktopAppearance( Appearance( values ) );

        void Changed( object? sender, PlatformColorValues values ) => Dispatcher.UIThread.Post( ( ) =>
        {
            if ( !closed )
            {
                Apply( values );
            }
        } );

        Apply( settings.GetColorValues( ) );
        settings.ColorValuesChanged += Changed;
        window.Closed += ( _, _ ) =>
        {
            closed = true;
            settings.ColorValuesChanged -= Changed;
        };
    }

    internal static DesktopAppearance Appearance( PlatformColorValues values )
    {
        var light = values.ThemeVariant == PlatformThemeVariant.Light;
        var color = values.AccentColor1;
        var accent = new Rgba( color.R, color.G, color.B, color.A ).ToHex( );

        return new( Light: light, Accent: accent );
    }

    internal sealed class UnavailablePage( string text ) : ISettingsPage
    {
        public Control View { get; } = new TextBlock { Text = text };
    }

    private const int OpenTimeoutSeconds = 5;
}
