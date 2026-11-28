using SharpMarker.Services.Integration;

namespace SharpMarker.Configurator.Tests;

/// <summary>Keeps the unchanged pre-extraction golden source compiling against the new structured integration API.</summary>
internal static class SettingsGoldenDiagnostics
{
    internal static string FileState( this IntegrationSetup setup, string path ) => SetupDiagnostics.FileStateInvariant( setup.InspectFile( path ) );
}
