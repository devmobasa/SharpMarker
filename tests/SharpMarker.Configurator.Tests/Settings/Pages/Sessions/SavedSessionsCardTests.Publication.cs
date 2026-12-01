using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using SharpMarker.Config.Storage;

namespace SharpMarker.Configurator.Tests;

public sealed partial class SavedSessionsCardTests
{
    [AvaloniaTheory]
    [InlineData( "duplicate", false )]
    [InlineData( "move", false )]
    [InlineData( "clear", false )]
    [InlineData( "duplicate", true )]
    [InlineData( "move", true )]
    [InlineData( "clear", true )]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task AnUnflushedPublicationNamesTheDestinationAndShowsItInTheList( string action, bool chinese )
    {
        var text = chinese ? SimplifiedChineseEditorTests.Text( ) : ConfiguratorText.English;
        await Run( async ( host, path ) =>
        {
            var before = File.ReadAllBytes( path );
            await Publish( host, path, action );
            await Until( ( ) => host.Status != text.SavedSessions.Working );

            var destination = Assert.Single( Directory.GetFiles( host.Paths.SessionsDirectory, "*.wayscriber" ), file => file != path );
            var expected = UnconfirmedMessage( chinese );

            Assert.Equal( expected + destination, host.Status );
            Assert.Contains( host.Window.GetLogicalDescendants( ).OfType<TextBlock>( ), line => line.Text == destination );
            Assert.Equal( before, File.ReadAllBytes( path ) );
        }, files: FailPublicationFlush( ), text: text );
    }

    private static string UnconfirmedMessage( bool chinese )
    {
        if ( chinese )
        {
            return "文件已更改，但可能未持久保存。请在重试前检查已保存的副本：";
        }

        return "The files changed but may not be saved durably. Check the saved copy before retrying: ";
    }

    private static async Task Publish( Host host, string path, string action )
    {
        if ( action == "clear" )
        {
            host.Click( path, SavedSessionsNames.Clear );
            await Until( ( ) => host.Exists( SavedSessionsNames.Of( host.Index( path ), SavedSessionsNames.ConfirmClear ) ) );
            host.Click( path, SavedSessionsNames.ConfirmClear );

            return;
        }

        host.Click( path, action == "move" ? SavedSessionsNames.Move : SavedSessionsNames.Duplicate );
    }

    private static FileOperations FailPublicationFlush( )
    {
        var durable = FileOperations.Durable;
        var published = false;

        return durable with
        {
            Move = ( source, destination, replace ) =>
            {
                durable.Move( source, destination, replace );
                published |= destination.EndsWith( ".wayscriber", StringComparison.Ordinal );
            },
            FlushDirectory = folder =>
            {
                if ( published )
                {
                    published = false;

                    throw new IOException( "Injected destination directory flush failure." );
                }

                durable.FlushDirectory( folder );
            }
        };
    }
}
