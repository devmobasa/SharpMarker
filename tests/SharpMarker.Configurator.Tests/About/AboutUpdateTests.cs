using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using Avalonia.LogicalTree;
using SharpMarker.Config;
using static SharpMarker.Configurator.Tests.AboutWindowTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>
/// "Update available" in About, as Wayscriber's About shows a newer release: only when the owner's update check found one, and its button
/// opens the release page, nothing more.
/// </summary>
public sealed class AboutUpdateTests
{
    private static readonly AboutUpdate Update = new( "0.2.0", new( "https://github.com/devmobasa/SharpMarker/releases/tag/v0.2.0" ) );

    [AvaloniaFact]
    public void WithoutAKnownReleaseAboutOffersNoUpdate( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        try
        {
            Assert.Null( window
                .GetLogicalDescendants( )
                .OfType<Button>( )
                .FirstOrDefault( button => button.Name == AboutNames.Update ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task AKnownReleaseIsOfferedAndItsButtonOpensTheReleasePage( )
    {
        var opened = new List<Uri>( );
        var window = Open( new AboutWindow( Build, null, TimeSpan.FromSeconds( 1.5 ), ConfiguratorText.English, Update, page =>
        {
            opened.Add( page );

            return Task.FromResult( true );
        } ) );

        try
        {
            var button = Find<Button>( window, AboutNames.Update );
            Assert.Equal( "Update available: 0.2.0", button.Content );
            Assert.Equal( "Open the release page; nothing is downloaded.", ToolTip.GetTip( button ) );

            Click( button );
            await Settle( );

            Assert.Equal( [Update.Page], opened );
            Assert.False( Find<TextBlock>( window, AboutNames.Error )
                .IsVisible );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task APageThatCannotOpenSaysSoUnderTheCard( )
    {
        var window = Open( new AboutWindow( Build, null, TimeSpan.FromSeconds( 1.5 ), ConfiguratorText.English, Update,
            _ => Task.FromResult( false ) ) );

        try
        {
            Click( Find<Button>( window, AboutNames.Update ) );
            await Settle( );

            var error = Find<TextBlock>( window, AboutNames.Error );
            Assert.True( error.IsVisible );
            Assert.Equal( "Could not open the release page: " + Update.Page.AbsoluteUri, error.Text );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void TheButtonSpeaksSimplifiedChinese( )
    {
        var window = Open( new AboutWindow( Build, ConfiguratorTestText.ForScenario( null ), Update ) );
        try
        {
            Assert.Equal( "有可用更新：0.2.0", Find<Button>( window, AboutNames.Update )
                .Content );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task ASuccessfulRetryClearsTheReleasePageFailure( bool throws )
    {
        var succeeds = false;
        var window = Open( new AboutWindow( Build, null, TimeSpan.FromSeconds( 1.5 ), ConfiguratorText.English, Update, _ =>
        {
            if ( throws && !succeeds )
            {
                throw new InvalidOperationException( "the launcher refused" );
            }

            return Task.FromResult( succeeds );
        } ) );

        try
        {
            var button = Find<Button>( window, AboutNames.Update );
            Click( button );
            await Settle( );
            var error = Find<TextBlock>( window, AboutNames.Error );
            Assert.True( error.IsVisible );
            Assert.StartsWith( "Could not open the release page: ", error.Text );

            succeeds = true;
            Click( button );
            await Settle( );

            Assert.False( error.IsVisible );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task ASuccessfulReleasePageOpenKeepsACopyFailureVisible( )
    {
        var succeeds = false;
        var window = Open( new AboutWindow( Build, _ =>
        {
            throw new InvalidOperationException( "the selection owner refused" );
        }, TimeSpan.FromSeconds( 1.5 ), ConfiguratorText.English, Update, _ => Task.FromResult( succeeds ) ) );

        try
        {
            var button = Find<Button>( window, AboutNames.Update );
            Click( button );
            await Settle( );
            Click( Find<Button>( window, AboutNames.CopyDetails ) );
            await Settle( );
            var error = Find<TextBlock>( window, AboutNames.Error );
            Assert.True( error.IsVisible );
            Assert.Equal( "Could not copy: the selection owner refused", error.Text );

            succeeds = true;
            Click( button );
            await Settle( );

            Assert.True( error.IsVisible );
            Assert.Equal( "Could not copy: the selection owner refused", error.Text );
        }
        finally
        {
            window.Close( );
        }
    }
}
