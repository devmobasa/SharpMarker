using System.Collections.Immutable;
using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Foundation;
using SharpMarker.Services.Persistence;
using SharpMarker.Services.Portals;

namespace SharpMarker.Configurator;

/// <summary>Where Settings' Saved sessions card reads the recent list and how it reveals a session's folder; tests pass stand-ins.</summary>
public sealed record SavedSessionsSource( SessionLibrary Library, Func<string, CancellationToken, Task<FolderRevealOutcome>> Reveal );

/// <summary>
/// The Session page's Saved sessions card, as Wayscriber's session page: each recent session with its file, times and saved files, and
/// Rename, Duplicate, Move, Reveal file, Forget and a two-step Clear saved data. One action runs at a time on a worker, and its result
/// replaces the list. The card changes files and the recent list, never the settings draft.
/// </summary>
internal sealed partial class SavedSessionsCard : IQuestion
{
    private readonly SavedSessionsSource _source;

    private SavedSessionsText _text;

    private ControlsText _controls;

    private readonly Func<AppConfig> _config;

    private readonly Func<IFolderPicker> _picker;

    private readonly StackPanel _list = new( ) { Spacing = CompanionTheme.Unit };

    private readonly TextBlock _status;

    private readonly TextBlock _hint;

    private readonly Button _refresh;

    private Border? _card;

    private ImmutableArray<SavedSessionItem> _items = [];

    private SavedSessionItem? _unconfirmedPublication;

    /// <summary>The session the two-step clear asks about, and whether it clears only the tool state; none while nothing is asked.</summary>
    private Armed? _armed;

    private bool _busy;

    private bool _loaded;

    private bool _revealClearTools;

    /// <param name="config">The saved configuration whose defaults and save policy the action follows.</param>
    /// <param name="picker">The dialog behind Browse, asked for each time so a window can swap it.</param>
    internal SavedSessionsCard( SavedSessionsSource source, ConfiguratorText words, Func<AppConfig> config, Func<IFolderPicker> picker )
    {
        var text = words.SavedSessions;
        _source = source;
        _text = text;
        _controls = words.Controls;
        _config = config;
        _picker = picker;
        _status = SettingsLayout.Note( text.Loading );
        _status.Name = SavedSessionsNames.Status;
        AutomationProperties.SetLiveSetting( _status, AutomationLiveSetting.Polite );
        _refresh = ActionButton( SavedSessionsNames.Refresh, text.Refresh, LoadAsync );
        _hint = SettingsLayout.Note( text.Hint );
    }

    /// <summary>
    /// Adds the card's heading and card to <paramref name="page"/>; the list loads once the card is shown. The window keeps one card, so a
    /// rebuilt page takes over the card of the page before, with an action it is running.
    /// </summary>
    internal void AddTo( StackPanel page )
    {
        var card = _card ?? MakeCard( );
        if ( card.Parent is Panel previous )
        {
            previous.Children.Remove( card );
        }

        page.Children.Add( SettingsLayout.CardTitle( _text.Title ) );
        page.Children.Add( card );
    }

    /// <summary>
    /// Takes the window's words after a rebuild. The same words, as every rebuild but a language switch passes, change nothing, so the list
    /// and what was typed in it stay. In new words an idle card reads the list again when it next shows, as a new card would; a busy one
    /// keeps its action, whose result arrives in the new words.
    /// </summary>
    internal void Retext( ConfiguratorText words )
    {
        var text = words.SavedSessions;
        if ( ReferenceEquals( text, _text ) )
        {
            return;
        }

        _text = text;
        _controls = words.Controls;
        _refresh.Content = text.Refresh;
        AutomationProperties.SetName( _refresh, text.Refresh );
        _hint.Text = text.Hint;
        if ( _busy )
        {
            _status.Text = text.Working;

            return;
        }

        _loaded = false;
        _status.Text = text.Loading;
        Fill( );
    }

    private Border MakeCard( )
    {
        var body = new StackPanel { Spacing = CompanionTheme.Unit, Margin = new Thickness( 2 * CompanionTheme.Unit, 1.5 * CompanionTheme.Unit ) };
        body.Children.Add( _refresh );
        body.Children.Add( _hint );
        body.Children.Add( _status );
        body.Children.Add( _list );
        var card = SettingsLayout.Card( new StackPanel { Children = { body } } );
        _card = card;
        card.AttachedToVisualTree += async ( _, _ ) =>
        {
            if ( !_loaded )
            {
                await LoadAsync( );
            }
        };

        return card;
    }

    /// <summary>Reveals the first session's action after loading, or the card's Refresh button when there are no sessions.</summary>
    internal void RevealClearTools( )
    {
        _revealClearTools = true;
        RevealPendingAction( );
    }

    private void RevealPendingAction( )
    {
        if ( !_revealClearTools || _busy )
        {
            return;
        }

        _revealClearTools = false;
        if ( _card is not { IsEffectivelyVisible: true } )
        {
            return;
        }

        var action = FindClearToolsAction( );
        PageScroll.BringIntoView( action );
        action.Focus( );
        RowSpotlight.Show( _card );
    }

    private Button FindClearToolsAction( )
    {
        var buttons = _list
            .GetVisualDescendants( )
            .OfType<Button>( );

        return buttons.FirstOrDefault( button => button.Name == SavedSessionsNames.Of( 0, SavedSessionsNames.ClearTools ) ) ?? _refresh;
    }

    private Task LoadAsync( ) => RunAsync( ( library, _ ) => library.Load( ), null );

    /// <summary>
    /// Runs one action on a worker with the save policy read when it was asked for, then shows its list and what it did; an action asked
    /// for while another runs is ignored.
    /// </summary>
    /// <param name="changed">The session the action changes; what was typed in its row is used up when the action succeeds.</param>
    private async Task RunAsync( Func<SessionLibrary, SessionStorePolicy, SessionLibraryResult> action, Func<SessionLibraryResult, string>? describe,
        string? changed = null )
    {
        if ( _busy )
        {
            return;
        }

        Begin( );
        try
        {
            var policy = SessionStorePolicy.From( _config( ) );
            var result = await Task.Run( ( ) => action( _source.Library, policy ) );
            _loaded = true;
            _items = result.Items;
            _unconfirmedPublication = result.UnconfirmedPublication;
            _armed = null;
            _status.Text = Describe( result, describe );
            if ( changed is not null && result.Error is null )
            {
                DropTyped( changed );
                FollowFocus( changed, result.Path );
            }
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _status.Text = error.Message;
        }
        finally
        {
            End( );
        }
    }

    private string Describe( SessionLibraryResult result, Func<SessionLibraryResult, string>? describe )
    {
        if ( result is { Partial: true, Error: not null, Path: { } path } )
        {
            return _text.UnconfirmedPublication( path );
        }

        if ( result.Error is { } error )
        {
            return _text.Errors[error];
        }

        var message = describe?.Invoke( result ) ?? "";

        return result.Partial ? _text.Partial( message ) : message;
    }

    /// <summary>Opens the folder holding the session through the portal or the desktop helper; nothing in it changes.</summary>
    private async Task RevealAsync( CatalogueEntry entry )
    {
        if ( _busy )
        {
            return;
        }

        Begin( );
        try
        {
            var outcome = await _source.Reveal( entry.Path, CancellationToken.None );
            _status.Text = outcome switch
            {
                FolderRevealOutcome.Opened => _text.Revealed( entry.DisplayName ),
                FolderRevealOutcome.FolderMissing => _text.FolderMissing( System.IO.Path.GetDirectoryName( entry.Path ) ?? entry.Path ),
                _ => _text.RevealFailed( entry.DisplayName )
            };
        }
        catch ( Exception error ) when ( !FailureCause.IsOutOfMemory( error ) )
        {
            _status.Text = _text.RevealFailed( entry.DisplayName );
        }
        finally
        {
            End( );
        }
    }

    private void Begin( )
    {
        RememberFocus( );
        _busy = true;
        _status.Text = _text.Working;
        _refresh.IsEnabled = false;
        _list.IsEnabled = false;
    }

    private void End( )
    {
        _busy = false;
        _refresh.IsEnabled = true;
        _list.IsEnabled = true;
        Fill( );
        RevealPendingAction( );
    }

    /// <summary>Arms or disarms the two-step clear for one session, as Wayscriber's Confirm Clear and Cancel do.</summary>
    private Task ArmAsync( string? path, bool tools = false )
    {
        RememberFocus( );
        _armed = path is null ? null : new Armed( path, tools );
        if ( _armed is not null )
        {
            _clearPart = tools ? SavedSessionsNames.ClearTools : SavedSessionsNames.Clear;
        }

        Fill( );
        if ( _armed is not null )
        {
            Questions.Asked( this, _list );
        }

        return Task.CompletedTask;
    }

    /// <summary>The armed clear as one of the window's questions, which Escape and leaving the page take back.</summary>
    bool IQuestion.IsAsking => _armed is not null;

    void IQuestion.Withdraw( )
    {
        if ( _armed is null )
        {
            return;
        }

        RememberFocus( );
        _armed = null;
        Fill( );
    }

    /// <summary>A clear asked about and not yet confirmed: the session's file, and whether only its tool state goes.</summary>
    private sealed record Armed( string Path, bool Tools );

    private static Button ActionButton( string name, string label, Func<Task> action )
    {
        var button = new Button { Name = name, Content = label, Theme = CompanionTheme.Kit.SecondaryButton, MinHeight = 4 * CompanionTheme.Unit };
        AutomationProperties.SetName( button, label );
        button.Click += async ( _, _ ) => await action( );

        return button;
    }
}
