using System.Text.Json.Nodes;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using SharpMarker.Config;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Configurator;

/// <summary>
/// A folder or file path setting: a text box, which stays editable, and a Browse… button that opens the folder dialog, or a save-file
/// dialog for a file setting. A path chosen under the home directory is written as ~/….
/// </summary>
internal sealed class PathField : Grid
{
    /// <summary>Builds a path row with the profile's suggested session file, keeping the control's draft and publication together.</summary>
    internal static FieldParts Create( FieldContext context, ConfiguratorText text, Func<IFolderPicker> picker, string configPath,
        bool windowsSession = false )
    {
        var placeholder = context.Key == SessionPathKey ? text.Editor.DefaultSessionFile : null;
        var profile = AppPaths.ForProfile( Path.GetDirectoryName( configPath )! );
        var suggestedFile = context.Key == SessionPathKey ? Path.GetFileName( profile.DefaultSession ) : null;
        var note = windowsSession ? SettingsLayout.Note( "" ) : null;
        if ( note is not null )
        {
            note.Name = $"{context.Name}_location";
        }

        var resolved = profile.DefaultSession;
        var previewRevision = 0;
        async Task PreviewAsync( string? value )
        {
            var revision = ++previewRevision;
            string? location;
            try
            {
                location = await Task.Run( ( ) => WindowsSessionPath.Resolve( profile, value ) );
            }
            catch ( Exception error ) when ( error is IOException or UnauthorizedAccessException or ArgumentException or NotSupportedException )
            {
                location = null;
            }

            if ( revision == previewRevision )
            {
                resolved = location ?? profile.DefaultSession;
                note!.Text = location is null
                    ? text.Editor.WindowsSessionLocationUnavailable
                    : text.Editor.WindowsSessionLocation( location );
                note.Foreground = location is null ? CompanionTheme.Brushes.Danger.Foreground : CompanionTheme.Brushes.TextMuted;
            }
        }

        var field = new PathField( text.Controls, context.Name, context.Label, picker, context.Default is null, placeholder,
            value => context.Change( value is null ? null : JsonValue.Create( value ) ), suggestedFile,
            windowsSession ? ( ) => resolved : null );

        void Show( JsonNode? value )
        {
            field.Show( value?.GetValue<string>( ) );
            if ( note is not null )
            {
                _ = PreviewAsync( field.Box.Text );
            }
        }

        Show( context.Value );

        return new FieldParts( field, field.Box, Show, Below: note,
            Description: windowsSession ? text.Editor.WindowsSessionLocationHelp : null );
    }

    private const string SessionPathKey = "path";

    internal const string BrowseSuffix = "_browse";

    private const double Gap = 8;

    private readonly Func<IFolderPicker> _picker;

    private readonly string _title;

    private readonly string _noDialog;

    private readonly bool _optional;

    private readonly string? _suggestedFile;

    private readonly Func<string>? _sessionLocation;

    private readonly Action<string?> _change;

    private string _reported = "";

    private readonly QuietUpdate _quiet = new( );

    /// <param name="name">Names the text box; the button is named after it.</param>
    /// <param name="label">The setting's label, which names the controls and titles the dialog.</param>
    /// <param name="picker">The dialog to use, asked for each time so a window can swap it.</param>
    /// <param name="optional">Whether an empty path is written as no value rather than as an empty string.</param>
    /// <param name="placeholder">What the box says while it is empty.</param>
    /// <param name="change">Receives the path text after each edit or pick; null for an empty optional path.</param>
    /// <param name="suggestedFile">For a file setting, the name the dialog suggests; the dialog then saves a file instead of picking a folder.</param>
    internal PathField( ControlsText text, string name, string label, Func<IFolderPicker> picker, bool optional, string? placeholder, Action<string?> change,
        string? suggestedFile = null, Func<string>? sessionLocation = null )
    {
        _picker = picker;
        _title = label;
        _noDialog = text.NoFileDialog;
        _optional = optional;
        _change = change;
        _suggestedFile = suggestedFile;
        _sessionLocation = sessionLocation;
        ColumnDefinitions = new ColumnDefinitions( "*,Auto" );
        ColumnSpacing = Gap;
        Width = SettingsTheme.ControlWidth;
        Box = new TextBox { Name = name, PlaceholderText = placeholder };
        AutomationProperties.SetName( Box, label );
        Box.TextChanged += ( _, _ ) =>
        {
            if ( !_quiet.IsRunning )
            {
                Report( );
            }
        };

        Browse = new Button
        {
            Name = name + BrowseSuffix,
            Content = text.Browse,
            Theme = CompanionTheme.Kit.SecondaryButton,
            Height = SettingsTheme.ControlHeight,
            VerticalAlignment = VerticalAlignment.Center
        };

        AutomationProperties.SetName( Browse, text.BrowseFor( label ) );
        Browse.Click += async ( _, _ ) => await BrowseAsync( );
        SetColumn( Browse, 1 );
        Children.Add( Box );
        Children.Add( Browse );
    }

    internal TextBox Box { get; }

    internal Button Browse { get; }

    /// <summary>Shows the path the setting holds, without reporting it as an edit. A box being typed in keeps its text.</summary>
    internal void Show( string? value )
    {
        if ( Box.IsFocused )
        {
            return;
        }

        _quiet.Run( ( ) => Box.Text = value ?? "" );
        _reported = Box.Text ?? "";
    }

    /// <summary>
    /// Opens the dialog at the path the box names, and writes the folder or file chosen into the box. On a desktop without the dialog the box
    /// says so until its text changes.
    /// </summary>
    internal async Task BrowseAsync( )
    {
        var picker = _picker( );
        if ( !picker.IsAvailable( this, file: _suggestedFile is not null ) )
        {
            DataValidationErrors.SetErrors( Box, [_noDialog] );
            Box.Focus( );

            return;
        }

        var chosen = _suggestedFile is null
            ? await picker.PickAsync( this, _title, Box.Text )
            : _sessionLocation is { } location
                ? await picker.PickSessionFileAsync( this, _title, location( ), _suggestedFile )
                : await picker.PickFileAsync( this, _title, Box.Text, _suggestedFile );

        if ( chosen is not null )
        {
            Box.Text = HomePaths.Abbreviate( chosen, HomePaths.Home( ) );
            Report( );
        }
    }

    /// <summary>Reports the box's text once: the text box announces a change late, and more than once, so a pick reports at once.</summary>
    private void Report( )
    {
        var text = Box.Text ?? "";
        if ( text != _reported )
        {
            DataValidationErrors.ClearErrors( Box );
            _reported = text;
            _change( text.Length == 0 && _optional ? null : text );
        }
    }
}
