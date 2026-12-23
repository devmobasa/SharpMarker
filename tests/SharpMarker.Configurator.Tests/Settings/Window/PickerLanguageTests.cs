using System.Reflection;
using System.Text.Json;
using Avalonia.Headless.XUnit;
using Avalonia.Platform.Storage;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class PickerLanguageTests
{
    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task PickerConstructorsRetainSelectedTitlesFiltersAndResultText( bool session )
    {
        var text = ConfiguratorTestText.Pseudo( );
        var app = new PickerApp( new PickerOwner( ), session, text );
        var window = app.CreateWindow( );
        Assert.Equal( session ? "[!! Wayscriber session picker !!]" : "[!! Wayscriber PNG picker !!]", window.Title );
        foreach ( var state in new[] { "cancel", "selected", "remote", "multiple", "failure" } )
        {
            var provider = DispatchProxy.Create<IStorageProvider, SelectedStorage>( );
            var storage = ( SelectedStorage ) provider;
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
            Assert.Equal( session ? "[!! Open Wayscriber session !!]" : "[!! Choose image !!]", options.Title );
            var filter = Assert.Single( options.FileTypeFilter! );
            Assert.Equal( session ? "[!! Wayscriber sessions !!]" : "[!! PNG and JPEG images !!]", filter.Name );
            Assert.Equal( session ? ["*.wayscriber"] : new[] { "*.png", "*.jpg", "*.jpeg" }, filter.Patterns );
            Assert.Equal( session ? ["application/octet-stream"] : new[] { "image/png", "image/jpeg" }, filter.MimeTypes );

            var lines = output.ToString( ).Split( '\n', StringSplitOptions.TrimEntries | StringSplitOptions.RemoveEmptyEntries );
            using var result = JsonDocument.Parse( lines[^1] );
            var message = result.RootElement;
            if ( state is "remote" or "multiple" )
            {
                Assert.Equal( "failed", message.GetProperty( "event" ).GetString( ) );
                var expected = state == "remote" ? "[!! The selected file is not local !!]" : "[!! Choose exactly one local file !!]";
                Assert.Equal( expected, message.GetProperty( "reason" ).GetString( ) );
            }
            else if ( state == "failure" )
            {
                // Provider exception detail is external text and remains verbatim.
                Assert.Equal( "Storage refused", message.GetProperty( "reason" ).GetString( ) );
            }
            else
            {
                Assert.Equal( state == "cancel" ? "cancelled" : "selected", message.GetProperty( "event" ).GetString( ) );
            }
        }
    }

    public class SelectedStorage : DispatchProxy
    {
        internal string State { get; set; } = "cancel";

        internal FilePickerOpenOptions? Options { get; private set; }

        protected override object? Invoke( MethodInfo? targetMethod, object?[]? args )
        {
            Assert.Equal( "OpenFilePickerAsync", targetMethod?.Name );
            Options = Assert.IsType<FilePickerOpenOptions>( Assert.Single( args! ) );
            if ( State == "failure" )
            {
                throw new IOException( "Storage refused" );
            }

            var files = new List<IStorageFile>( );
            if ( State != "cancel" )
            {
                var file = DispatchProxy.Create<IStorageFile, PickerStateFile>( );
                (( PickerStateFile ) file).Remote = State == "remote";
                files.Add( file );
                if ( State == "multiple" )
                {
                    files.Add( DispatchProxy.Create<IStorageFile, PickerStateFile>( ) );
                }
            }

            return Task.FromResult<IReadOnlyList<IStorageFile>>( files );
        }
    }

    public class PickerStateFile : DispatchProxy
    {
        internal bool Remote { get; set; }

        protected override object? Invoke( MethodInfo? targetMethod, object?[]? args ) => targetMethod?.Name switch
        {
            "get_Name" => "sample.png",
            "get_Path" => new Uri( Remote ? "https://example.invalid/sample.png" : "file:///saved/sample.png" ),
            "Dispose" => null,
            _ => throw new NotSupportedException( targetMethod?.Name )
        };
    }
}
