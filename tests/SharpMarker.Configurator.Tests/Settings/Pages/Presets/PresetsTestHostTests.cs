using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;
using SharpMarker.Config.Storage;
using SharpMarker.TestSupport;

namespace SharpMarker.Configurator.Tests;

public sealed class PresetsTestHostTests
{
    /// <summary>A first-document conflict is not readiness: Replace still waits for the sibling style write.</summary>
    [AvaloniaFact]
    public async Task AConflictWaitIncludesTheRemainingStyleWriteBeforeResolution( )
    {
        using var release = new ManualResetEventSlim( );
        var started = new TaskCompletionSource( TaskCreationOptions.RunContinuationsAsynchronously );
        var files = HoldPublication( started, release );

        await PresetsTestHost.Run( async host =>
        {
            host.Type( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ), "Mine" );
            host.Document.Update( config => config with { Ui = config.Ui with { Language = UiLanguageNames.SimplifiedChinese } } );
            Assert.True( new ConfigurationStore( host.Paths ).Save( new AppConfig( ) ).Success );

            var shell = host.Window.Content;
            var draft = host.Find<TextBox>( PresetsNames.PaletteName( 0, PaletteCard.NameSuffix ) );
            host.Click( EditorNames.Save );
            Task? ready = null;
            try
            {
                await started.Task.WaitAsync( TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ), TestContext.Current.CancellationToken );
                Assert.True( host.Document.SaveConflict );
                Assert.True( host.Styles.Dirty );
                Assert.False( host.Find<Button>( EditorNames.Conflict + EditorNames.ReplaceSuffix ).IsEffectivelyEnabled );

                // The result may inspect rebuilt controls, so it must only be queried once the save bar accepts input again.
                ready = host.UntilIdleAsync( ( ) =>
                {
                    Assert.True( host.Find<Button>( EditorNames.Conflict + EditorNames.ReplaceSuffix ).IsEffectivelyEnabled );

                    return host.Document.SaveConflict || host.Styles.SaveConflict;
                } );

                Assert.False( ready.IsCompleted, "A document conflict must not finish the wait while the sibling write is held." );
            }
            finally
            {
                release.Set( );
                await PresetsTestHost.UntilAsync( ( ) => host.Find<ListBox>( EditorNames.SettingsSections ).IsEnabled );
                if ( ready is not null )
                {
                    await ready;
                }
            }

            Assert.Same( shell, host.Window.Content );
            Assert.Same( draft, host.Find<TextBox>( draft.Name! ) );
            Assert.Equal( "Mine", draft.Text );
            Assert.Equal( "Wayscriber · Settings", host.Window.Title );
            Assert.False( host.Styles.Dirty );
            Assert.True( host.Find<Button>( EditorNames.Conflict + EditorNames.ReplaceSuffix ).IsEffectivelyEnabled );

            host.Click( EditorNames.Conflict + EditorNames.ReplaceSuffix );
            var title = new SimplifiedChineseEditorText( ).WindowTitle;
            await host.UntilIdleAsync( ( ) => host.Window.Title == title );
            Assert.False( host.Document.Dirty );
            Assert.False( host.Styles.Dirty );
            Assert.Equal( "zh-CN", new ConfigurationStore( host.Paths ).Load( ).Config.Ui.Language );
            Assert.Equal( "Mine", host.Store.Load( ).Value!.Palettes[0].Name );
        }, section: ConfiguratorSections.Presets, styleFiles: files );
    }

    private static FileOperations HoldPublication( TaskCompletionSource started, ManualResetEventSlim release )
    {
        var durable = FileOperations.Durable;

        return durable with
        {
            WriteNewFile = ( path, write ) =>
            {
                started.TrySetResult( );
                Assert.True( release.Wait( TimeSpan.FromSeconds( TestTimeouts.HandshakeGuardSeconds ), TestContext.Current.CancellationToken ) );
                durable.WriteNewFile( path, write );
            }
        };
    }
}
