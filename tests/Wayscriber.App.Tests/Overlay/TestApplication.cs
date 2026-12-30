using Wayscriber.App;
using Wayscriber.Config;
using Wayscriber.Services.Images;

namespace Wayscriber.App.Tests;

/// <summary>The application's ordinary composition with private paths and inert desktop tools.</summary>
internal static class TestApplication
{
    internal static ActiveApplication Create( LaunchOptions launch, AppPaths paths, ConfigurationStore store, ConfigLoadResult loaded,
        TimeProvider? time = null ) =>
        new( launch, paths, store, loaded, ApplicationLanguages.Shipped.ForLaunch( launch.Language ),
            new SettingsCompanionRunner( ).RunAsync, paths.StateDirectory, TestDesktopTools.Create( ), time: time );
}
