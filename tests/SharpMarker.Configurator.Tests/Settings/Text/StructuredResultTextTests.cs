using System.Globalization;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Processes;
using SharpMarker.Services.Styles;

namespace SharpMarker.Configurator.Tests;

public sealed class StructuredResultTextTests
{
    [Fact]
    public void SelectedPresetDocumentAndIntegrationTablesCoverExactlyTheirIdentities( )
    {
        var text = ConfiguratorTestText.Pseudo( );
        Keys( Enum.GetValues<Tool>( ), text.Presets.Tools.Keys );
        Keys( Enum.GetValues<SettingsError>( ), text.Documents.Notices.Errors.Keys );
        Keys( Enum.GetValues<SetupFileState>( ), text.Background.FileStates.Keys );
        Keys( Enum.GetValues<SetupFailureKind>( ), text.Background.Failures.Keys );
        Keys( Enum.GetValues<ProcessFailure>( ), text.Background.ProcessFailures.Keys );
        Keys( Enum.GetValues<SetupResultKind>( ).Where( kind => kind != SetupResultKind.Status ), text.Background.Results.Keys );
        Assert.All( text.Presets.Tools.Values, Selected );
        Assert.All( text.Documents.Notices.Errors.Values, Selected );
        Assert.All( text.Background.FileStates.Values, Selected );
        Assert.All( text.Background.Results.Values, Selected );
        Assert.All( text.Background.Failures.Values, Selected );
        Assert.All( text.Background.ProcessFailures.Values, Selected );
        Assert.All( text.Background.ServiceStates.Values, Selected );
        Assert.Equal( "external-state", text.Background.ServiceState( "external-state" ) );
    }

    [Fact]
    public void EveryStructuredDocumentAndSetupRefusalFormatsWithSelectedTextAndVerbatimArguments( )
    {
        var text = ConfiguratorTestText.Pseudo( );
        foreach ( var kind in Enum.GetValues<DocumentStatusKind>( ) )
        {
            foreach ( var styles in new[] { false, true } )
            {
                var status = new DocumentStatus( kind, SettingsError.Io )
                {
                    FileName = "my file.json",
                    IsStyleLibrary = styles,
                    ConfigIssues = [new( "/config/my file.json", SettingsError.Io )],
                    Validation = DocumentValidationKind.InvalidSlot
                };
                Selected( text.Documents.Format( status, text.Keybindings, text.Commands ) );
                Selected( text.Documents.Format( status with { IsWrite = true }, text.Keybindings, text.Commands ) );
            }
        }

        foreach ( var kind in Enum.GetValues<DocumentValidationKind>( ) )
        {
            Selected( text.Documents.ValidationProblem( kind, 5 ) );
        }

        foreach ( var kind in Enum.GetValues<SetupFailureKind>( ) )
        {
            var issue = new SetupIssue( kind, "/saved/中文 file" ) { Action = "query", ExitCode = 37, Detail = "external stderr" };
            Selected( text.Background.Failure( issue ) );
        }

        var process = new SetupIssue( SetupFailureKind.ProcessFailed ) { Action = "query", Failure = ProcessFailure.Timeout, Detail = "external stderr" };
        Assert.Contains( "[!! Timeout !!]", text.Background.Failure( process ), StringComparison.Ordinal );
        Assert.Contains( "external stderr", text.Background.Failure( process ), StringComparison.Ordinal );
        Assert.Contains( "/saved/中文 file", text.Background.Result( new( SetupResultKind.Installed, "/saved/中文 file" ) ), StringComparison.Ordinal );
        Assert.Equal( "[!! Delete “名字 [saved]”? !!]", text.Presets.DeleteQuestion( "名字 [saved]" ) );
    }

    [Fact]
    public async Task ALinkedSettingsFileIsNamedAndNoReplacementIsOffered( )
    {
        var root = Directory.CreateTempSubdirectory( "linked-settings-" );
        try
        {
            var paths = AppPaths.ForProfile( root.FullName );
            var text = ConfiguratorText.English;
            Link( paths.Config );
            Link( paths.Styles );

            var configuration = new ConfigurationDocument( new( paths ) );
            await configuration.LoadAsync( );
            Assert.Equal( "config.json is a symbolic link, which Wayscriber does not follow", Message( configuration.StatusInfo ) );
            Assert.False( configuration.BrokenFile );
            Assert.False( await configuration.SaveAsync( replaceBrokenFile: true ) );
            Assert.Equal( "config.json is a symbolic link, which Wayscriber does not follow", Message( configuration.StatusInfo ) );

            var styles = new StyleLibraryDocument( new( paths.Styles ) );
            await styles.LoadAsync( );
            Assert.Equal( "styles.json is a symbolic link, which Wayscriber does not follow", Message( styles.StatusInfo ) );
            Assert.False( styles.BrokenFile );
            Assert.False( await styles.SaveAsync( replaceBrokenFile: true ) );
            Assert.Equal( "styles.json is a symbolic link, which Wayscriber does not follow", Message( styles.StatusInfo ) );

            string Message( DocumentStatus status ) => text.Documents.Format( status, text.Keybindings, text.Commands );

            void Link( string path )
            {
                Directory.CreateDirectory( Path.GetDirectoryName( path )! );
                File.WriteAllText( path + ".target", "{}" );
                File.CreateSymbolicLink( path, path + ".target" );
            }
        }
        finally
        {
            root.Delete( recursive: true );
        }
    }

    [AvaloniaFact]
    public async Task NewBoardAndProfileNamesStayVerbatimUnderThePseudoLocale( )
    {
        await SettingsWindowTests.WithText( ConfiguratorTestText.Pseudo( ), async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, ConfiguratorSections.Boards );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "add_board_template" ) );
            EditorTests.SelectSection( window, "renderProfiles" );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( window, "profile_add" ) );
            Assert.Equal( "Board 1", document.Config.Boards.Templates[0].Name );
            Assert.Equal( "Profile 1", document.Config.RenderProfiles.Profiles[0].Name );
            Assert.True( await document.SaveAsync( ) );
            var stored = new ConfigurationStore( paths ).Load( ).Config;
            Assert.Equal( "Board 1", stored.Boards.Templates[0].Name );
            Assert.Equal( "Profile 1", stored.RenderProfiles.Profiles[0].Name );
        } );
    }

    [AvaloniaFact]
    public async Task GermanPresetEditsKeepInvariantReadoutsAndStoredFractions( )
    {
        var previous = CultureInfo.CurrentCulture;
        try
        {
            CultureInfo.CurrentCulture = CultureInfo.GetCultureInfo( "de-DE" );
            await PresetsTestHost.Run( async host =>
            {
                host.Find<Slider>( "slot_1_width" ).Value = 6.5;
                host.Find<Slider>( "slot_1_opacity" ).Value = 37;
                Assert.Equal( "[!! 6.5 px !!]", host.Find<TextBlock>( "slot_1_width_value" ).Text );
                Assert.Equal( "[!! 37 % !!]", host.Find<TextBlock>( "slot_1_opacity_value" ).Text );
                Assert.True( await host.Styles.SaveAsync( ) );
                using var json = JsonDocument.Parse( await File.ReadAllTextAsync( host.Paths.Styles, TestContext.Current.CancellationToken ) );
                var style = json.RootElement.GetProperty( "slots" )[1].GetProperty( "style" );
                Assert.Equal( "6.5", style.GetProperty( "width" ).GetRawText( ) );
                Assert.Equal( "0.37", style.GetProperty( "opacity" ).GetRawText( ) );
                Assert.Equal( 6.5f, host.Store.Load( ).Value!.Slots[1]!.Style.Width );
            }, PresetsTestHost.Seeded( ), text: ConfiguratorTestText.Pseudo( ) );
        }
        finally
        {
            CultureInfo.CurrentCulture = previous;
        }
    }

    private static void Keys<T>( IEnumerable<T> expected, IEnumerable<T> actual ) where T : struct, Enum =>
        Assert.Equal( expected.Order( ), actual.Order( ) );

    private static void Selected( string value ) => Assert.StartsWith( "[!! ", value, StringComparison.Ordinal );
}
