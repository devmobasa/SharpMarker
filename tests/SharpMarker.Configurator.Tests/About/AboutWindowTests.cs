using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Automation.Peers;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.LogicalTree;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class AboutWindowTests
{
    internal const string Revision = "74fb636a51e28e8480767e1edbbb782076f13564";

    internal static BuildInfo Build => BuildInfo.Parse( "0.1.0+" + Revision );

    [AvaloniaFact]
    [Trait( "Category", "Linux" )]
    public void TheCardShowsTheProductVersionAndTheEmphasizedShortCommit( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        try
        {
            Assert.Equal( "About Wayscriber", window.Title );
            Assert.Equal( "wayscriber-about", X11Properties.GetWmClass( window ) );
            Assert.Equal( AboutWindow.WindowWidth, window.Bounds.Width );
            Assert.False( window.CanResize );
            Assert.Equal( "Wayscriber", Find<TextBlock>( window, AboutNames.Title )
                .Text );

            Assert.Equal( "Screen annotation for Wayland", Find<TextBlock>( window, AboutNames.Tagline )
                .Text );

            Assert.Equal( "0.1.0", Find<SelectableTextBlock>( window, AboutNames.Version )
                .Text );

            var commit = Find<SelectableTextBlock>( window, AboutNames.Commit );
            var runs = commit.Inlines!
                .OfType<Avalonia.Controls.Documents.Run>( )
                .ToArray( );

            Assert.Equal( ["74fb636", Revision[7..]], runs.Select( run => run.Text ) );
            Assert.Equal( Revision, string.Concat( runs.Select( run => run.Text ) ) );
            Assert.Equal( Revision, Assert.IsType<TextBlock>( ToolTip.GetTip( commit ) )
                .Text );

            Assert.True( Find<Button>( window, AboutNames.CopyCommit )
                .IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task CopyDetailsPutsExactlyTheDisplayedSnapshotOnTheClipboard( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        try
        {
            Click( Find<Button>( window, AboutNames.CopyDetails ) );
            await Settle( );

            Assert.Equal( "Wayscriber\nVersion: 0.1.0\nCommit: " + Revision, await window.Clipboard!.TryGetTextAsync( ) );
            Assert.True( Find<Border>( window, AboutNames.Confirmation )
                .IsVisible );

            Assert.Equal( "Copied ✓", Assert.IsType<TextBlock>( Find<Border>( window, AboutNames.Confirmation )
                    .Child )
                .Text );

            Assert.False( Find<TextBlock>( window, AboutNames.Error )
                .IsVisible );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task EachRowCopiesOnlyItsOwnValueWithTheCompleteRevision( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        try
        {
            Click( Find<Button>( window, AboutNames.CopyVersion ) );
            await Settle( );
            Assert.Equal( "0.1.0", await window.Clipboard!.TryGetTextAsync( ) );

            Click( Find<Button>( window, AboutNames.CopyCommit ) );
            await Settle( );
            Assert.Equal( Revision, await window.Clipboard!.TryGetTextAsync( ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void TheCopiedConfirmationRevertsAfterItsDelay( )
    {
        var confirmationTime = TimeSpan.FromMilliseconds( 150 );
        var scheduled = new Queue<(Action Callback, TimeSpan Delay)>( );
        var window = Open( new AboutWindow( Build, _ => Task.CompletedTask, confirmationTime, text: ConfiguratorText.English )
        {
            ScheduleCopyFeedback = ( callback, delay ) => scheduled.Enqueue( (callback, delay) )
        } );

        try
        {
            var copy = Find<Button>( window, AboutNames.CopyVersion );
            var confirmation = Find<Border>( window, AboutNames.Confirmation );

            Click( copy );

            Assert.True( confirmation.IsVisible );
            Assert.Same( AboutIcons.CheckGeometry, Assert.IsType<Avalonia.Controls.Shapes.Path>( copy.Content )
                .Data );

            var (startFade, displayDelay) = Assert.Single( scheduled );
            Assert.Equal( confirmationTime, displayDelay );
            scheduled.Dequeue( );

            startFade( );

            Assert.True( confirmation.IsVisible );
            Assert.Same( AboutIcons.CopyGeometry, Assert.IsType<Avalonia.Controls.Shapes.Path>( copy.Content )
                .Data );

            var (finishFade, fadeDelay) = Assert.Single( scheduled );
            Assert.Equal( TimeSpan.FromMilliseconds( 180 ), fadeDelay );
            scheduled.Dequeue( );

            finishFade( );

            Assert.False( confirmation.IsVisible );
            Assert.Empty( scheduled );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task AClipboardFailureStaysVisibleInTheWindow( )
    {
        var window = Open(
            new AboutWindow( Build, _ => throw new InvalidOperationException( "the selection owner refused" ),
                TimeSpan.FromMilliseconds( 150 ), ConfiguratorText.English ) );

        try
        {
            Click( Find<Button>( window, AboutNames.CopyDetails ) );
            await Settle( );

            var error = Find<TextBlock>( window, AboutNames.Error );
            Assert.True( error.IsVisible );
            Assert.Equal( "Could not copy: the selection owner refused", error.Text );
            Assert.False( Find<Border>( window, AboutNames.Confirmation )
                .IsVisible );

            Assert.Equal( AutomationLiveSetting.Assertive, AutomationProperties.GetLiveSetting( error ) );

            await Task.Delay( 400, TestContext.Current.CancellationToken );
            Assert.True( error.IsVisible, "A failure must stay until the next copy succeeds" );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task ClosingHandsTheCopiedTextToTheOwnerWhileTheClipboardStillHoldsIt( )
    {
        var handed = new List<string>( );
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) { HandOff = handed.Add } );
        Click( Find<Button>( window, AboutNames.CopyVersion ) );
        Click( Find<Button>( window, AboutNames.CopyDetails ) );
        await Settle( );

        window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );
        await Settle( );

        Assert.Equal( ["Wayscriber\nVersion: 0.1.0\nCommit: " + Revision], handed );
        Assert.False( window.IsVisible );
    }

    [AvaloniaFact]
    public async Task ClosingAfterSomethingElseWasCopiedHandsNothingOff( )
    {
        var handed = new List<string>( );
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) { HandOff = handed.Add } );
        Click( Find<Button>( window, AboutNames.CopyCommit ) );
        await Settle( );
        await window.Clipboard!.SetTextAsync( "copied in another application" );

        Click( Find<Button>( window, AboutNames.Close ) );
        await Settle( );

        Assert.Empty( handed );
        Assert.False( window.IsVisible );
    }

    [AvaloniaFact]
    public async Task ClosingWithoutACopyHandsNothingOff( )
    {
        var handed = new List<string>( );
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) { HandOff = handed.Add } );

        Click( Find<Button>( window, AboutNames.Close ) );
        await Settle( );

        Assert.Empty( handed );
        Assert.False( window.IsVisible );
    }

    [AvaloniaFact]
    public void AnUnavailableRevisionIsSaidPlainlyAndCannotBeCopied( )
    {
        var window = Open( new AboutWindow( BuildInfo.Parse( "0.1.0+local" ), text: ConfiguratorText.English ) );
        try
        {
            Assert.Equal( "0.1.0", Find<SelectableTextBlock>( window, AboutNames.Version )
                .Text );

            Assert.Equal( "Source commit unavailable", Find<TextBlock>( window, AboutNames.Commit )
                .Text );

            Assert.False( Find<Button>( window, AboutNames.CopyCommit )
                .IsEnabled );

            Assert.True( Find<Button>( window, AboutNames.CopyVersion )
                .IsEnabled );

            Assert.True( Find<Button>( window, AboutNames.CopyDetails )
                .IsEnabled );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public async Task AnUnavailableRevisionIsCopiedAsUnavailable( )
    {
        var window = Open( new AboutWindow( BuildInfo.Parse( "0.1.0" ), text: ConfiguratorText.English ) );
        try
        {
            Click( Find<Button>( window, AboutNames.CopyDetails ) );
            await Settle( );

            Assert.Equal( "Wayscriber\nVersion: 0.1.0\nCommit: unavailable", await window.Clipboard!.TryGetTextAsync( ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void CopyButtonsHaveAccessibleNamesAndTheTextIsSelectable( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        try
        {
            Assert.Equal( "Copy version", AutomationProperties.GetName( Find<Button>( window, AboutNames.CopyVersion ) ) );
            Assert.Equal( "Copy commit", AutomationProperties.GetName( Find<Button>( window, AboutNames.CopyCommit ) ) );
            Assert.Equal( "Copy details", Find<Button>( window, AboutNames.CopyDetails )
                .Content );

            Assert.Equal( "Close", Find<Button>( window, AboutNames.Close )
                .Content );

            Assert.IsType<SelectableTextBlock>( Find<Control>( window, AboutNames.Version ) );
            Assert.IsType<SelectableTextBlock>( Find<Control>( window, AboutNames.Commit ) );
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void FocusStartsOnCopyDetailsAndTabCyclesTheButtonsBothWays( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        try
        {
            Assert.Same( Find<Button>( window, AboutNames.CopyDetails ), window.FocusManager!.GetFocusedElement( ) );

            string[] forward =
            [
                AboutNames.Close, AboutNames.CopyVersion, AboutNames.CopyCommit, AboutNames.Website, AboutNames.Documentation, AboutNames.ReleaseNotes,
                AboutNames.Report, AboutNames.CopyDetails, AboutNames.Close
            ];

            foreach ( var expected in forward )
            {
                window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
                Assert.Equal( expected, Focused( window ) );
            }

            string[] backward =
            [
                AboutNames.CopyDetails, AboutNames.Report, AboutNames.ReleaseNotes, AboutNames.Documentation, AboutNames.Website, AboutNames.CopyCommit,
                AboutNames.CopyVersion, AboutNames.Close
            ];

            foreach ( var expected in backward )
            {
                window.KeyPress( Key.Tab, RawInputModifiers.Shift, PhysicalKey.Tab, null );
                Assert.Equal( expected, Focused( window ) );
            }
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaFact]
    public void TabSkipsTheCommitCopyWhenTheRevisionIsUnavailable( )
    {
        var window = Open( new AboutWindow( BuildInfo.Parse( "0.1.0" ), text: ConfiguratorText.English ) );
        try
        {
            string[] forward = [AboutNames.Close, AboutNames.CopyVersion, AboutNames.Website];
            foreach ( var expected in forward )
            {
                window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
                Assert.Equal( expected, Focused( window ) );
            }
        }
        finally
        {
            window.Close( );
        }
    }

    [AvaloniaTheory]
    [InlineData( Key.Enter, PhysicalKey.Enter )]
    [InlineData( Key.Space, PhysicalKey.Space )]
    public async Task EnterAndSpaceActivateTheFocusedButton( Key key, PhysicalKey physical )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        Activate( window, key, physical );
        await Settle( );
        Assert.Equal( "Wayscriber\nVersion: 0.1.0\nCommit: " + Revision, await window.Clipboard!.TryGetTextAsync( ) );

        window.KeyPress( Key.Tab, RawInputModifiers.None, PhysicalKey.Tab, null );
        Assert.Equal( AboutNames.Close, Focused( window ) );
        Activate( window, key, physical );
        await Settle( );

        Assert.False( window.IsVisible );
    }

    [AvaloniaFact]
    public void EscapeClosesTheWindow( )
    {
        var window = Open( new AboutWindow( Build, text: ConfiguratorText.English ) );
        window.KeyPress( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape, null );

        Assert.False( window.IsVisible );
    }

    [AvaloniaTheory]
    [InlineData( 1.0 )]
    [InlineData( 2.0 )]
    [InlineData( 5.0 / 3 )]
    public void NoTextIsClippedAtWholeOrFractionalScale( double scale )
    {
        foreach ( var build in new[] { Build, BuildInfo.Parse( "0.1.0-preview.12+" + Revision ), BuildInfo.Parse( "0.1.0" ) } )
        {
            var window = new AboutWindow( build, text: ConfiguratorText.English );
            window.SetRenderScaling( scale );
            Open( window );
            try
            {
                Assert.Equal( AboutWindow.WindowWidth, window.Bounds.Width, 0.5 );
                foreach ( var text in window
                             .GetVisualDescendants( )
                             .OfType<TextBlock>( )
                             .Where( text => text.IsEffectivelyVisible ) )
                {
                    Assert.True( text.DesiredSize.Width <= text.Bounds.Width + 0.01 && text.DesiredSize.Height <= text.Bounds.Height + 0.01,
                        $"{text.Name ?? text.Text} needs {text.DesiredSize} but has {text.Bounds.Size} at {scale}" );

                    var inside = text.TranslatePoint( new Point( text.Bounds.Width, text.Bounds.Height ), window );
                    Assert.True( inside is { } corner && corner.X <= window.Bounds.Width && corner.Y <= window.Bounds.Height,
                        $"{text.Name ?? text.Text} extends past the window at {scale}" );
                }

                // Not clipped: layout rounding at fractional scales (and other fonts) may give the row more room, never less.
                var commit = Find<Control>( window, AboutNames.Commit );
                Assert.True( commit.Bounds.Height + 0.01 >= commit.DesiredSize.Height,
                    $"about_commit needs {commit.DesiredSize.Height} but has {commit.Bounds.Height} at {scale}" );
            }
            finally
            {
                window.Close( );
            }
        }
    }

    internal static AboutWindow Open( AboutWindow window )
    {
        window.Show( );
        window.UpdateLayout( );
        Dispatcher.UIThread.RunJobs( );

        return window;
    }

    internal static T Find<T>( Visual root, string name ) where T : Control =>
        root
            .GetVisualDescendants( )
            .OfType<T>( )
            .Concat( root
                .GetLogicalDescendants( )
                .OfType<T>( ) )
            .First( control => control.Name == name );

    internal static void Click( Button button ) => button.RaiseEvent( new Avalonia.Interactivity.RoutedEventArgs( Button.ClickEvent ) );

    internal static void SelectRadio( Window window, string name ) => new RadioButtonAutomationPeer( Find<RadioButton>( window, name ) ).Select( );

    internal static async Task Settle( )
    {
        for ( var pass = 0; pass < 4; pass++ )
        {
            await Dispatcher.UIThread.InvokeAsync( ( ) => { }, DispatcherPriority.Background );
        }

        Dispatcher.UIThread.RunJobs( );
    }

    private static void Activate( Window window, Key key, PhysicalKey physical )
    {
        window.KeyPress( key, RawInputModifiers.None, physical, null );
        if ( window.IsVisible )
        {
            window.KeyRelease( key, RawInputModifiers.None, physical, null );
        }
    }

    private static string? Focused( Window window ) => (window.FocusManager!.GetFocusedElement( ) as Control)?.Name;
}
