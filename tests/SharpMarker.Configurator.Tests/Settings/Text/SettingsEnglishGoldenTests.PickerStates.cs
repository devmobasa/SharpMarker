using System.Reflection;
using System.Text;
using Avalonia.Platform.Storage;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsEnglishGoldenTests
{
    private static async Task ExtraPickerStates( StringBuilder rows )
    {
        var choose = typeof( PickerApp ).GetMethod( "ChooseAsync", BindingFlags.NonPublic | BindingFlags.Static )!;
        foreach ( var session in new[] { false, true } )
        {
            foreach ( var state in new[] { "cancel", "selected", "remote", "multiple", "failure" } )
            {
                var storage = DispatchProxy.Create<IStorageProvider, PickerStateStorage>( );
                (( PickerStateStorage ) storage).State = state;
                var original = Console.Out;
                using var output = new StringWriter( );
                try
                {
                    Console.SetOut( output );
                    await ( Task ) choose.Invoke( null, [storage, session, ConfiguratorText.English.Companion] )!;
                }
                finally
                {
                    Console.SetOut( original );
                }

                foreach ( var line in output.ToString( ).Split( '\n', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries ) )
                {
                    rows.AppendLine( $"Picker {session} {state} | {line}" );
                }
            }
        }
    }

    public class PickerStateStorage : DispatchProxy
    {
        internal string State { get; set; } = "cancel";

        protected override object? Invoke( MethodInfo? targetMethod, object?[]? args )
        {
            Assert.Equal( "OpenFilePickerAsync", targetMethod?.Name );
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
