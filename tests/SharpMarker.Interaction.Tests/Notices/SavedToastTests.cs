using SharpMarker.Config;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>A saved file gets a toast that names it and offers its path and folder, instead of a notice with the whole path.</summary>
public sealed class SavedToastTests
{
    private const string Saved = "/home/me/Pictures/screenshot_2026-10-08_133300.png";

    [Fact]
    public void ASavedExportShowsAToastNotANoticeAndClosesAfterEightSeconds( )
    {
        var s = Saving( );

        Assert.Null( s.App.State.Notices.Text );
        Assert.Contains( "saved", s.Surfaces );
        Assert.Contains( s.App.Build( ), node => node.Payload is WidgetVisual { Label: "Saved screenshot_2026-10-08_133300.png" } );

        s.Advance( 7900 );
        Assert.Contains( "saved", s.Surfaces );
        s.Advance( 200 );
        Assert.DoesNotContain( "saved", s.Surfaces );
    }

    [Theory]
    [InlineData( false )]
    [InlineData( true )]
    public void CopyPathAndOpenFolderKeepTheSavedPathEvenAfterReopening( bool reopen )
    {
        var s = Saving( reopen );
        Click( s, "saved:copy" );

        var write = Assert.Single( s.Effects.OfType<ClipboardWrite>( ) );
        Assert.Equal( Saved, write.Text );
        s.Complete( write, new OperationMessage( "" ) );
        Assert.Equal( "Path copied", s.App.State.Notices.Text );
        Assert.DoesNotContain( "saved", s.Surfaces );

        s = Saving( reopen );
        Click( s, "saved:open" );

        Assert.Equal( Saved, Assert.Single( s.Effects.OfType<OpenFolder>( ) )
            .File );

        Assert.DoesNotContain( s.Effects, effect => effect is Exit );
    }

    [Fact]
    public void AMessageWithoutASavedFileIsStillAPlainNotice( )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.SaveCanvasPng );

        s.Complete( s
            .Effects.OfType<ExportCanvas>( )
            .Last( ), new OperationMessage( "Copied screenshot" ) );

        Assert.Equal( "Copied screenshot", s.App.State.Notices.Text );
        Assert.DoesNotContain( "saved", s.Surfaces );
    }

    private static Scenario Saving( bool reopen = false )
    {
        var s = Scenario
            .Start( size: new( 1280, 800 ) )
            .Command( CommandNames.SaveCanvasPng );

        s.Complete( s
            .Effects.OfType<ExportCanvas>( )
            .Last( ), new OperationMessage( "Saved screenshot_2026-10-08_133300.png", SavedPath: Saved ) );

        if ( reopen )
        {
            s.Advance( 8100 );
            Assert.DoesNotContain( "saved", s.Surfaces );
            s.Command( CommandNames.ShowLastNotice );
            Assert.Contains( "saved", s.Surfaces );
        }

        return s;
    }

    private static void Click( Scenario s, string owner )
    {
        var button = s
            .App.Build( )
            .Single( node => node.Key.Owner == owner ).Bounds.Center;

        s
            .Press( button.X, button.Y )
            .Release( );
    }
}
