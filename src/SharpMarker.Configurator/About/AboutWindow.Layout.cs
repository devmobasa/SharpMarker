using Avalonia;
using Avalonia.Animation;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Documents;
using Avalonia.Controls.Primitives;
using Avalonia.Controls.Shapes;
using Avalonia.Input;
using Avalonia.Input.Platform;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Threading;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Foundation;
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

public sealed partial class AboutWindow
{
    private void ConfigureWindow( )
    {
        Title = _text.Companion.AboutTitle;
        Width = WindowWidth;
        SizeToContent = SizeToContent.Height;
        CanResize = false;
        CanMinimize = false;
        CanMaximize = false;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        WindowDecorations = WindowDecorations.None;
        TransparencyLevelHint = [WindowTransparencyLevel.Transparent];
        Background = Brushes.Transparent;
        FontFamily = CompanionTheme.Type.Family;
        FontSize = CompanionTheme.Type.Body.Size;
        Foreground = CompanionTheme.Brushes.Text;
        CompanionTheme.Kit.ApplyFluentResources( Resources );
        X11Properties.SetWmClass( this, WindowClass );
        X11Properties.SetNetWmWindowType( this, Avalonia.Controls.Platform.X11NetWmWindowType.Dialog );
        KeyboardNavigation.SetTabNavigation( this, KeyboardNavigationMode.Cycle );

        _frame.Background = CompanionTheme.Brushes.Page;
        _frame.BorderBrush = CompanionTheme.Brushes.Border;
        _frame.BorderThickness = new Thickness( 1 );
        _frame.CornerRadius = new CornerRadius( CompanionTheme.Metrics.WindowRadius );
    }

    private StackPanel Body( )
    {
        var content = new StackPanel { Margin = new Thickness( 3 * CompanionTheme.Unit ), Spacing = 3 * CompanionTheme.Unit };
        content.Children.Add( Header( ) );
        content.Children.Add( Card( ) );
        if ( _update is { } update )
        {
            content.Children.Add( UpdateButton( update ) );
        }

        var links = new StackPanel { Spacing = CompanionTheme.Unit };
        links.Children.Add( Links( ) );
        links.Children.Add( License( ) );

        content.Children.Add( links );
        content.Children.Add( Error( ) );
        content.Children.Add( Footer( ) );

        return content;
    }

    private Grid Header( )
    {
        var titles = new StackPanel { Spacing = 2, Margin = new Thickness( 2 * CompanionTheme.Unit, 0, 0, 0 ), VerticalAlignment = VerticalAlignment.Center };
        titles.Children.Add( new TextBlock
        {
            Name = AboutNames.Title,
            Text = BuildInfo.ProductName,
            FontSize = CompanionTheme.Type.Display.Size,
            FontWeight = CompanionTheme.Type.Display.Weight,
            TextWrapping = TextWrapping.Wrap
        } );

        titles.Children.Add( new TextBlock
        {
            Name = AboutNames.Tagline,
            Text = _text.Companion.AboutTagline,
            FontSize = CompanionTheme.Type.Body.Size,
            Foreground = CompanionTheme.Brushes.TextMuted,
            TextWrapping = TextWrapping.Wrap
        } );

        var header = new Grid { ColumnDefinitions = new ColumnDefinitions( "Auto,*" ) };
        header.Children.Add( new Border
        {
            Width = 6 * CompanionTheme.Unit,
            Height = 6 * CompanionTheme.Unit,
            CornerRadius = new CornerRadius( 12 ),
            VerticalAlignment = VerticalAlignment.Center,
            Child = new AppIcon( )
        } );

        Grid.SetColumn( titles, 1 );
        header.Children.Add( titles );

        return header;
    }

    private Border Card( )
    {
        var version = new SelectableTextBlock
        {
            Name = AboutNames.Version,
            Text = _build.Version,
            FontSize = CompanionTheme.Type.Title.Size,
            FontWeight = CompanionTheme.Type.BodyStrong.Weight,
            TextWrapping = TextWrapping.Wrap,
            IsTabStop = false
        };

        CopyButton( _copyVersion, AboutNames.CopyVersion, _text.About.CopyVersion, ( ) => _build.Version );
        _copyCommit.IsEnabled = _build.Revision is not null;
        CopyButton( _copyCommit, AboutNames.CopyCommit, _text.About.CopyCommit, ( ) => _build.Revision ?? "" );

        var rows = new StackPanel( );
        rows.Children.Add( Row( _text.About.Version, version, _copyVersion ) );
        rows.Children.Add( Divider( ) );
        rows.Children.Add( Row( _text.About.Commit, Commit( ), _copyCommit ) );

        return Surface( rows );
    }

    /// <summary>The raised, rounded frame of each of About's cards.</summary>
    private static Border Surface( Control content )
    {
        return new Border
        {
            Background = CompanionTheme.Brushes.Surface,
            BorderBrush = CompanionTheme.Brushes.BorderMuted,
            BorderThickness = new Thickness( 1 ),
            CornerRadius = new CornerRadius( CompanionTheme.Metrics.CardRadius ),
            Child = content
        };
    }

    /// <summary>The line between two rows of a card.</summary>
    private static Border Divider( )
    {
        return new Border { Height = 1, Background = CompanionTheme.Brushes.BorderMuted, Margin = new Thickness( 2 * CompanionTheme.Unit, 0 ) };
    }

    /// <summary>
    /// The full revision in monospace, with its short form emphasized for reading and the rest receding. All of it is selectable;
    /// hovering shows the complete revision as well.
    /// </summary>
    private Control Commit( )
    {
        if ( _build.Revision is not { } revision )
        {
            var unavailable = new TextBlock
            {
                Name = AboutNames.Commit,
                Text = _text.About.UnavailableCommit,
                FontSize = CompanionTheme.Type.Title.Size,
                Foreground = CompanionTheme.Brushes.TextMuted,
                TextWrapping = TextWrapping.Wrap
            };

            ToolTip.SetTip( unavailable, _text.About.UnavailableCommitHelp );

            return unavailable;
        }

        var commit = new SelectableTextBlock
        {
            Name = AboutNames.Commit,
            FontFamily = CompanionTheme.Type.Monospace,
            FontSize = CompanionTheme.Type.Body.Size,
            TextWrapping = TextWrapping.Wrap,
            IsTabStop = false,
            Inlines = new InlineCollection
            {
                new Run( revision[..BuildInfo.ShortRevisionLength] )
                {
                    FontWeight = CompanionTheme.Type.BodyStrong.Weight,
                    Foreground = CompanionTheme.Brushes.Text
                },
                new Run( revision[BuildInfo.ShortRevisionLength..] ) { Foreground = CompanionTheme.Brushes.TextFaint }
            }
        };

        ToolTip.SetTip( commit, new TextBlock { Text = revision, FontFamily = CompanionTheme.Type.Monospace } );
        AutomationProperties.SetName( commit, _text.About.SourceCommit( revision ) );

        return commit;
    }

    private static Grid Row( string caption, Control value, Button copy )
    {
        var text = new StackPanel { Spacing = 3 };
        text.Children.Add( new TextBlock { Text = caption, FontSize = CompanionTheme.Type.Body.Size, Foreground = CompanionTheme.Brushes.TextMuted } );
        text.Children.Add( value );

        var row = new Grid
        {
            ColumnDefinitions = new ColumnDefinitions( "*,Auto" ),
            Margin = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit, CompanionTheme.Unit, 1.5 * CompanionTheme.Unit )
        };

        row.Children.Add( text );
        copy.Margin = new Thickness( CompanionTheme.Unit, 0, 0, 0 );
        copy.VerticalAlignment = VerticalAlignment.Center;
        Grid.SetColumn( copy, 1 );
        row.Children.Add( copy );

        return row;
    }

    private void CopyButton( Button button, string name, string label, Func<string> text )
    {
        button.Name = name;
        button.Theme = CompanionTheme.Kit.GhostButton;
        button.Width = 4 * CompanionTheme.Unit;
        button.Height = 4 * CompanionTheme.Unit;
        button.Content = Glyph( button, AboutIcons.Copy( ) );
        AutomationProperties.SetName( button, label );
        ToolTip.SetTip( button, label );
        button.Click += async ( _, _ ) => await CopyAsync( text( ), button );
    }

    private static Path Glyph( Button button, Path glyph )
    {
        glyph.Bind( Shape.StrokeProperty, button.GetObservable( TemplatedControl.ForegroundProperty ) );

        return glyph;
    }

    private TextBlock Error( )
    {
        _error.Name = AboutNames.Error;
        _error.IsVisible = false;
        _error.Foreground = CompanionTheme.Brushes.Danger.Foreground;
        _error.FontSize = CompanionTheme.Type.Body.Size;
        _error.TextWrapping = TextWrapping.Wrap;
        AutomationProperties.SetLiveSetting( _error, AutomationLiveSetting.Assertive );

        return _error;
    }

    private Grid Footer( )
    {
        _confirmation.Name = AboutNames.Confirmation;
        _confirmation.IsVisible = false;
        _confirmation.Opacity = 0;
        _confirmation.Transitions = [new DoubleTransition { Property = OpacityProperty, Duration = FadeTime }];
        _confirmation.Background = CompanionTheme.Brushes.Success.Fill;
        _confirmation.CornerRadius = new CornerRadius( 12 );
        _confirmation.Padding = new Thickness( 10, 4 );
        _confirmation.HorizontalAlignment = HorizontalAlignment.Left;
        _confirmation.VerticalAlignment = VerticalAlignment.Center;
        _confirmation.Child = new TextBlock
        {
            Text = _text.About.Copied,
            FontSize = CompanionTheme.Type.Body.Size,
            FontWeight = CompanionTheme.Type.BodyStrong.Weight,
            Foreground = CompanionTheme.Brushes.Success.Foreground
        };

        AutomationProperties.SetLiveSetting( _confirmation, AutomationLiveSetting.Polite );

        _copyDetails.Name = AboutNames.CopyDetails;
        _copyDetails.Theme = CompanionTheme.Kit.PrimaryButton;
        _copyDetails.Content = _text.About.CopyDetails;
        _copyDetails.Height = 4.5 * CompanionTheme.Unit;
        ToolTip.SetTip( _copyDetails, _text.About.CopyDetailsHelp );
        _copyDetails.Click += async ( _, _ ) => await CopyAsync( _text.About.Details( _build ), null );

        _close.Name = AboutNames.Close;
        _close.Theme = CompanionTheme.Kit.SecondaryButton;
        _close.Content = _text.About.Close;
        _close.Height = 4.5 * CompanionTheme.Unit;
        _close.Click += ( _, _ ) => Close( );

        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit, Children = { _copyDetails, _close } };
        var footer = new Grid { ColumnDefinitions = new ColumnDefinitions( "*,Auto" ) };
        footer.Children.Add( _confirmation );
        Grid.SetColumn( buttons, 1 );
        footer.Children.Add( buttons );

        return footer;
    }

    internal Action<Action, TimeSpan> ScheduleCopyFeedback { get; init; } = ( callback, delay ) => DispatcherTimer.RunOnce( callback, delay );

    /// <summary>Copies exactly <paramref name="text"/>; success shows a brief confirmation and failure stays visible.</summary>
    internal async Task<bool> CopyAsync( string text, Button? source )
    {
        var generation = ++_feedback;
        try
        {
            await WriteAsync( text );
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            ShowFailure( _text.About.CopyFailure( error.Message ), FailureKind.Copy );

            return false;
        }

        _copied = text;
        ShowCopied( source );

        ScheduleCopyFeedback( ( ) =>
        {
            if ( generation == _feedback )
            {
                HideCopied( );
            }
        }, _confirmationTime );

        return true;
    }

    private Task WriteAsync( string text )
    {
        if ( _writeText is not null )
        {
            return _writeText( text );
        }

        var clipboard = Clipboard;
        if ( clipboard is null )
        {
            throw new InvalidOperationException( _text.About.ClipboardUnavailable );
        }

        return clipboard.SetTextAsync( text );
    }

    private void ShowCopied( Button? source )
    {
        _error.IsVisible = false;
        _failure = null;
        RestoreCopyGlyphs( );
        if ( source is not null )
        {
            var check = AboutIcons.Check( );
            check.Stroke = CompanionTheme.Brushes.Success.Foreground;
            source.Content = check;
            _checked = source;
        }

        _confirmation.IsVisible = true;
        _confirmation.Opacity = 1;
    }

    private void HideCopied( )
    {
        RestoreCopyGlyphs( );
        _confirmation.Opacity = 0;
        var generation = _feedback;

        ScheduleCopyFeedback( ( ) =>
        {
            if ( generation == _feedback )
            {
                _confirmation.IsVisible = false;
            }
        }, FadeTime );
    }

    private void ShowFailure( string message, FailureKind failure )
    {
        _failure = failure;
        RestoreCopyGlyphs( );
        _confirmation.IsVisible = false;
        _confirmation.Opacity = 0;
        _error.Text = message;
        _error.IsVisible = true;
    }

    private void RestoreCopyGlyphs( )
    {
        if ( _checked is { } button )
        {
            button.Content = Glyph( button, AboutIcons.Copy( ) );
            _checked = null;
        }
    }

    /// <summary>
    /// A close that leaves a copy on the clipboard first checks that the copy is still the clipboard's text, then hands it
    /// off and closes. Application shutdown, as when the owner hides the overlay, closes at once.
    /// </summary>
    private void HandOffBeforeClosing( WindowClosingEventArgs args )
    {
        if ( HandOff is null || _copied is null || _handingOff || args.CloseReason is WindowCloseReason.ApplicationShutdown or WindowCloseReason.OSShutdown )
        {
            return;
        }

        args.Cancel = true;
        _handingOff = true;
        _ = HandOffAndCloseAsync( _copied );
    }

    private async Task HandOffAndCloseAsync( string copied )
    {
        try
        {
            if ( await StillOnClipboardAsync( copied ) )
            {
                HandOff?.Invoke( copied );
            }
        }
        finally
        {
            _copied = null;
            Close( );
        }
    }

    private async Task<bool> StillOnClipboardAsync( string copied )
    {
        if ( Clipboard is not { } clipboard )
        {
            return false;
        }

        try
        {
            return await clipboard
                       .TryGetTextAsync( )
                       .WaitAsync( TimeSpan.FromSeconds( 1 ) ) ==
                   copied;
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            return false;
        }
    }

    /// <summary>The window has no system title bar, so its background moves it.</summary>
    private void MoveFromBackground( PointerPressedEventArgs args )
    {
        if ( !args.GetCurrentPoint( this )
                 .Properties.IsLeftButtonPressed ||
             args.Source is not Visual source ||
             source.FindAncestorOfType<Button>( includeSelf: true ) is not null ||
             source is SelectableTextBlock ||
             source.FindAncestorOfType<SelectableTextBlock>( ) is not null )
        {
            return;
        }

        BeginMoveDrag( args );
    }
}
