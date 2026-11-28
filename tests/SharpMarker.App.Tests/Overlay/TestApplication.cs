using SharpMarker.App;
using SharpMarker.Config;
using SharpMarker.Services.Images;

namespace SharpMarker.App.Tests;

/// <summary>The application's ordinary composition with private paths and inert desktop tools.</summary>
internal static class TestApplication
{
    internal static ActiveApplication Create( LaunchOptions launch, AppPaths paths, ConfigurationStore store, ConfigLoadResult loaded ) =>
        new( launch, paths, store, loaded, ApplicationLanguages.Shipped.ForLaunch( launch.Language ),
            new SettingsCompanionRunner( ).RunAsync, paths.StateDirectory, TestDesktopTools.Create( ) );
}
