using System.Diagnostics;
using SharpMarker.Config;

internal static class PendingFontsProbe
{
    internal static async Task Run( string root )
    {
        var fifo = Path.Combine( root, LocalNames.FontsPipe );
        using ( var create = Process.Start( new ProcessStartInfo( LocalNames.Mkfifo ) { ArgumentList = { fifo } } )! )
        {
            await create.WaitForExitAsync( );
            if ( create.ExitCode != 0 )
            {
                throw new IOException( "Could not create the owned fontconfig pipe." );
            }
        }

        var enumeration = SystemFontCatalog.LoadAsync( );

        // Opening the writer proves fontconfig has opened the reader. With no bytes or EOF yet, enumeration cannot finish.
        var writer = await Task
            .Run( ( ) => new FileStream( fifo, FileMode.Open, FileAccess.Write ) )
            .WaitAsync( TimeSpan.FromSeconds( 10 ) );

        var watcher = new ConfigurationWatcher( new ConfigurationStore( new( root, root, root, root ) ) );
        try
        {
            await watcher
                .DisposeAsync( )
                .AsTask( )
                .WaitAsync( TimeSpan.FromSeconds( 2 ) );

            if ( enumeration.IsCompleted || !watcher.Reloads.Completion.IsCompleted )
            {
                throw new InvalidOperationException( "Watcher disposal must complete while font enumeration remains pending." );
            }

            Console.WriteLine( "Watcher closed with font enumeration pending" );
        }
        finally
        {
            await writer.WriteAsync( "<fontconfig/>"u8.ToArray( ) );
            await writer.DisposeAsync( );
            await enumeration.WaitAsync( TimeSpan.FromSeconds( 10 ) );
            await watcher.DisposeAsync( );
        }
    }
}

file static class LocalNames
{
    internal const string FontsPipe = "fonts.pipe";

    internal const string Mkfifo = "mkfifo";
}
