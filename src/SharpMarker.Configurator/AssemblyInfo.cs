using System.Runtime.CompilerServices;

[assembly: InternalsVisibleTo( LocalNames.SharpMarkerConfiguratorTests )]
[assembly: InternalsVisibleTo( LocalNames.SharpMarkerConfiguratorLayoutTests )]

file static class LocalNames
{
    internal const string SharpMarkerConfiguratorTests = "SharpMarker.Configurator.Tests";

    internal const string SharpMarkerConfiguratorLayoutTests = "SharpMarker.Configurator.Layout.Tests";
}
