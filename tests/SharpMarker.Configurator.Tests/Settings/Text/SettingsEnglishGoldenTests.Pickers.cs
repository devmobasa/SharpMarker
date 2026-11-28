using System.Reflection;
using System.Text;
using Avalonia.Platform.Storage;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SettingsEnglishGoldenTests
{
    private static async Task Pickers( StringBuilder rows )
    {
        // The original picker has no public options factory. Invoke its existing storage boundary without opening a native dialog.
        var choose = typeof( PickerApp ).GetMethod( "ChooseAsync", BindingFlags.NonPublic | BindingFlags.Static )!;
        foreach ( var session in new[] { false, true } )
        {
            var storage = DispatchProxy.Create<IStorageProvider, GoldenStorage>( );
            var capture = ( GoldenStorage ) storage;
            capture.Rows = rows;
            capture.Session = session;
            var operation = ( Task ) choose.Invoke( null, [storage, session, ConfiguratorText.English.Companion] )!;
            await operation;
            Assert.True( capture.Called );
        }
    }

    /// <summary>Captures the options passed to Avalonia's non-implementable storage interface; it never opens a picker.</summary>
    public class GoldenStorage : DispatchProxy
    {
        internal StringBuilder Rows { get; set; } = new( );

        internal bool Session { get; set; }

        internal bool Called { get; private set; }

        protected override object? Invoke( MethodInfo? targetMethod, object?[]? args )
        {
            Assert.Equal( "OpenFilePickerAsync", targetMethod?.Name );
            var options = Assert.IsType<FilePickerOpenOptions>( Assert.Single( args! ) );
            Called = true;
            Rows.AppendLine( $"Picker {Session} | {options.Title}" );
            foreach ( var type in options.FileTypeFilter! )
            {
                Rows.AppendLine( $"Picker {Session} | {type.Name} | {string.Join( ", ", type.Patterns! )} | {string.Join( ", ", type.MimeTypes! )}" );
            }

            return Task.FromResult<IReadOnlyList<IStorageFile>>( [] );
        }
    }
}
