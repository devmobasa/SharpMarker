using System.Reflection;
using System.Text;
using System.Text.Json;
using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using Avalonia.Threading;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public partial class SettingsPseudoLocaleTests
{
    [AvaloniaFact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task AboutAndBothPickerWindowsUseTheSelectedSnapshot( )
    {
        var text = SelectedText;
        var about = new AboutWindow( BuildInfo.Parse( "1.2.3+0123456789abcdef0123456789abcdef01234567" ),
            _ => Task.CompletedTask, TimeSpan.FromMinutes( 1 ), text );
        about.Show( );
        try
        {
            ProbeWindow( "About", about );
            AboutWindowTests.Click( AboutWindowTests.Find<Button>( about, AboutNames.CopyDetails ) );
            await Dispatcher.UIThread.InvokeAsync( ( ) => { } );
            ProbeWindow( "About copied", about );
        }
        finally
        {
            about.Close( );
        }

        foreach ( var session in new[] { false, true } )
        {
            var app = new PickerApp( new PickerOwner( ), session, text );
            var window = app.CreateWindow( );
            window.Show( );
            try
            {
                ProbeWindow( "Picker " + session, window );
                foreach ( var state in new[] { "cancel", "selected", "remote", "multiple", "failure" } )
                {
                    await ProbePicker( app, state );
                }
            }
            finally
            {
                window.Close( );
            }
        }

        Verify( );
    }

    private void ProbeWindow( string scope, Window window )
    {
        var rows = new StringBuilder( );
        SettingsEnglishGoldenTests.Capture( rows, scope, window, "" );
        Inspect( rows );
    }

    private async Task ProbePicker( PickerApp app, string state )
    {
        var provider = DispatchProxy.Create<IStorageProvider, PickerLanguageTests.SelectedStorage>( );
        var storage = ( PickerLanguageTests.SelectedStorage ) provider;
        storage.State = state;
        var original = Console.Out;
        using var output = new StringWriter( System.Globalization.CultureInfo.InvariantCulture );
        try
        {
            Console.SetOut( output );
            await app.ChooseAsync( provider );
        }
        finally
        {
            Console.SetOut( original );
        }

        var options = Assert.IsType<FilePickerOpenOptions>( storage.Options );
        InspectValue( "Picker title", options.Title! );
        foreach ( var filter in options.FileTypeFilter! )
        {
            InspectValue( "Picker filter", filter.Name );
        }

        var lines = output
            .ToString( )
            .Split( '\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries );
        using var result = JsonDocument.Parse( lines[^1] );
        if ( result.RootElement.TryGetProperty( "reason", out var reason ) )
        {
            // Only this exact provider-supplied exception is external prose, never a general exception for English messages.
            if ( state == "failure" )
            {
                Assert.Equal( "Storage refused", reason.GetString( ) );
            }
            else
            {
                InspectValue( "Picker refusal", reason.GetString( )! );
            }
        }
    }

    private void InspectValue( string scope, string value ) => Inspect( new StringBuilder( ).AppendLine( scope + " | Text | " + value ) );
}
