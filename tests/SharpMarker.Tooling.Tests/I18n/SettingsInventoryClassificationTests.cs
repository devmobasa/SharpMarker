using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class SettingsInventoryClassificationTests
{
    [Theory]
    [InlineData( "src/SharpMarker.Config/Settings/DocumentDiagnostics.cs", "DocumentDiagnostics", "FormatInvariant" )]
    [InlineData( "src/SharpMarker.Services/Integration/SetupDiagnostics.cs", "SetupDiagnostics", "FormatInvariant" )]
    [InlineData( "src/SharpMarker.Services/Integration/SetupDiagnostics.cs", "SetupDiagnostics", "FileStateInvariant" )]
    public void InvariantDiagnosticMethodsDoNotExemptNeighbouringCaptions( string file, string owner, string method )
    {
        var code = $"static class {owner} {{ static string {method}() => \"diagnostic\"; static string Caption() => \"Caption\"; }}";
        Scan( file, code, "diagnostic", "Caption" );
    }

    [Theory]
    [InlineData( "ColorField" )]
    [InlineData( "FontField" )]
    [InlineData( "PathField" )]
    [InlineData( "ListEditor" )]
    [InlineData( "SliderField" )]
    [InlineData( "ResetPrompt" )]
    [InlineData( "ConfirmAction" )]
    [InlineData( "PaletteCard" )]
    [InlineData( "SlotCard" )]
    [InlineData( "PresetRow" )]
    public void ControlPartIdentitiesDoNotExemptNeighbouringCaptions( string owner )
    {
        var code = $"class {owner} {{ const string NameSuffix = \"_name\"; const string Caption = \"name\"; }}";
        Scan( "src/SharpMarker.Configurator/Settings/Controls/" + owner + ".cs", code, "_name", "name" );
    }

    [Theory]
    [InlineData( "RenderProfileFields" )]
    [InlineData( "SettingsGroupIds" )]
    public void SettingsIdentityTablesDoNotExemptNeighbouringCaptionFields( string owner )
    {
        var code = $"static class {owner} {{ const string Id = \"settings\"; const string Caption = \"caption\"; }}";
        Scan( "src/SharpMarker.Configurator/Names/" + owner + ".cs", code, "settings", "caption" );
    }

    [Theory]
    [InlineData( "src/SharpMarker.Configurator/Settings/DocumentDiagnostics.cs", "DocumentDiagnostics", "FormatInvariant" )]
    [InlineData( "src/SharpMarker.Config/Settings/DocumentDiagnostics.cs", "OtherDiagnostics", "FormatInvariant" )]
    [InlineData( "src/SharpMarker.Services/Integration/SetupDiagnostics.cs", "SetupDiagnostics", "Caption" )]
    public void DiagnosticNamesAloneCannotHideDisplayText( string file, string owner, string method )
    {
        var code = $"static class {owner} {{ static string {method}() => \"Caption\"; }}";
        Scan( file, code, null, "Caption" );
    }

    private static void Scan( string file, string code, string? classified, string visible )
    {
        var root = Directory.CreateTempSubdirectory( );
        try
        {
            var path = Path.Combine( root.FullName, file );
            Directory.CreateDirectory( Path.GetDirectoryName( path )! );
            File.WriteAllText( path, code );
            var report = StringInventory.Scan( root.FullName );
            if ( classified is not null )
            {
                var entry = Assert.Single( report.Entries, entry => entry.Text == classified );
                Assert.True( entry.Allowed );
                Assert.NotNull( entry.Classification );
            }

            Assert.False( Assert.Single( report.Entries, entry => entry.Text == visible ).Allowed );
        }
        finally
        {
            root.Delete( true );
        }
    }
}
