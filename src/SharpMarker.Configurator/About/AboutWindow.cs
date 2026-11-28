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
using Path = Avalonia.Controls.Shapes.Path;

namespace SharpMarker.Configurator;

/// <summary>
/// A compact About card for one build snapshot: product name, version and source commit, with copy actions. It shows only
/// facts embedded in the build; it makes no network check and so never claims to be the latest version.
/// </summary>
public sealed partial class AboutWindow : Window
{
    /// <summary>The X11 WM_CLASS name and class, which a compositor window rule can match.</summary>
    public const string WindowClass = "wayscriber-about";

    public const double WindowWidth = 480;

    private static readonly TimeSpan ConfirmationTime = TimeSpan.FromSeconds( 1.5 );

    private static readonly TimeSpan FadeTime = TimeSpan.FromMilliseconds( 180 );

    private readonly BuildInfo _build;

    private readonly ConfiguratorText _text;

    private readonly Func<string, Task>? _writeText;

    private readonly AboutUpdate? _update;

    private readonly Func<Uri, Task<bool>>? _openPage;

    private readonly TimeSpan _confirmationTime;

    private readonly Border _frame = new( );

    private readonly Border _confirmation = new( );

    private readonly TextBlock _error = new( );

    private FailureKind? _failure;

    private enum FailureKind
    {
        Copy,
        Page
    }

    private readonly Button _copyVersion = new( );

    private readonly Button _copyCommit = new( );

    private readonly Button _copyDetails = new( );

    private readonly Button _close = new( );

    private int _feedback;

    private Button? _checked;

    private string? _copied;

    private bool _handingOff;

    /// <param name="update">The newer release the owner's update check found, which the window offers; null shows none.</param>
    public AboutWindow( BuildInfo build, ConfiguratorText text, AboutUpdate? update = null ) : this( build, null, ConfirmationTime, text, update )
    {
    }

    /// <param name="build">The snapshot shown and copied.</param>
    /// <param name="writeText">Writes copied text; null uses this window's clipboard.</param>
    /// <param name="confirmationTime">How long the copied confirmation stays.</param>
    /// <param name="update">The newer release to offer, or null.</param>
    /// <param name="openPage">Opens the release page and says whether it did; null uses this window's launcher.</param>
    internal AboutWindow( BuildInfo build, Func<string, Task>? writeText, TimeSpan confirmationTime, ConfiguratorText text, AboutUpdate? update = null,
        Func<Uri, Task<bool>>? openPage = null )
    {
        ArgumentNullException.ThrowIfNull( build );
        _build = build;
        _text = text;
        _writeText = writeText;
        _confirmationTime = confirmationTime;
        _update = update;
        _openPage = openPage;

        ConfigureWindow( );
        _frame.Child = new Panel { Children = { Body( ) } };
        Content = _frame;

        Opened += ( _, _ ) =>
        {
            ApplyShape( );
            _copyDetails.Focus( );
        };

        KeyDown += ( _, args ) =>
        {
            if ( args.Key == Key.Escape )
            {
                args.Handled = true;
                Close( );
            }
        };

        _frame.PointerPressed += ( _, args ) => MoveFromBackground( args );
        Closing += ( _, args ) => HandOffBeforeClosing( args );
    }

    /// <summary>
    /// Receives text this window still owns on the clipboard as it closes. An X11 selection ends with its process, so an owner
    /// that outlives the companion can keep the text there. Null when nothing outlives this window.
    /// </summary>
    internal Action<string>? HandOff { get; init; }
}
