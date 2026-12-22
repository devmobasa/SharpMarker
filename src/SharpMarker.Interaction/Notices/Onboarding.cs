using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Runtime.Host;
using ConfigTokens = global::SharpMarker.Config;
using DomainTokens = global::SharpMarker.Domain;

namespace SharpMarker.Interaction.Notices;

/// <summary>A goal of the first-run tour, met by doing it whichever way: by key, toolbar, menu or palette.</summary>
internal enum TourGoal
{
    Draw, Undo, Color, Size, Menu, Palette, Help, Hide
}

/// <summary>One thing a step asks for, and the command whose key it shows beside it.</summary>
internal sealed record TourTask( TourGoal Goal, string Label, string? Command = null );

/// <summary>A step of the tour: its title and the tasks that finish it.</summary>
internal sealed record TourStep( string Title, ImmutableArray<TourTask> Tasks, bool RequiresAnswer = false );

/// <summary>
/// The first-run tour and the shortcut tips. The tour is a card of five steps, each finished by doing what it asks, however it is done;
/// a step whose goals were met earlier is passed over. A tip suggests the key for a command run three times in a row the long way, from
/// the toolbar, a menu, the radial menu or the palette: at most two a run, three ever, ninety seconds apart, and none once one is
/// acknowledged. Neither shows before the saved state is read, so opening never waits for it.
/// </summary>
internal sealed partial class Onboarding( InteractionRuntime owner )
{
    internal UiText UiText => owner.UiText;

    internal const int TipStreak = 3, TipsPerRun = 2, TipsEver = 3;

    /// <summary>How many times the palette is opened before the status line stops suggesting it.</summary>
    private const int PaletteHintOpens = 5;

    internal static readonly TimeSpan TipCooldown = TimeSpan.FromSeconds( 90 );

    private OnboardingDocument _saved = OnboardingDocument.Seen;

    /// <summary>Whether the saved state has arrived, and whether the tour was replayed first; only <see cref="Load"/> changes it.</summary>
    private OnboardingLoad _load = OnboardingLoad.Waiting;

    private bool _dirty;

    private readonly TourPracticeBoard _practice = new( owner );

    private string? _releaseNotice;

    private AppState State => owner.State;

    /// <summary>A replayed tour or an automatic tour that is active for this showing.</summary>
    internal bool Touring => _tour is RunningTour run && (run.Replayed || !_automaticTourDeferred);

    /// <summary>The saved state has arrived, so the tour and the tips may show.</summary>
    private bool Arrived => _load.HasArrived( );

    internal OnboardingDocument? Progress => Arrived ? _saved : null;

    internal int Step => _saved.Step;

    private void ChangeTourCard( OnboardingDocument progress )
    {
        owner.Canvas.CancelTourTap( );
        _saved = progress;
        _dirty = true;
    }

    internal ImmutableArray<string> CompletedGoals => _saved.Goals;

    internal void ConfigurePermission( Action? open )
    {
        if ( open is null && PermissionStep )
        {
            owner.Canvas.CancelTourTap( );
        }

        _openPermission = open;
    }

    /// <summary>The card shows: the tour runs and nothing covers the chrome, as a modal panel or Presenter, Focus or passthrough would.</summary>
    internal bool CardShown => Touring && _showing && !State.ChromeHidden && owner.Publisher.Question is null && !ModalOpen;

    /// <summary>Presenter, Focus or passthrough hides the chrome, and with it the card and a tip.</summary>
    internal bool ChromeHidden => State.ChromeHidden;

    /// <summary>A tip shows unless a modal panel or a chrome mode covers the chrome, as the card does.</summary>
    internal bool TipShown => _showing && !State.ChromeHidden && !ModalOpen && !owner.Canvas.HasGesture && !Typing;

    /// <summary>The keys as configured; the card lays its tasks' keys out again when they change.</summary>
    internal CommandCatalog Commands => owner.Commands;

    internal Size2 Size => State.Viewport.Size;

    internal ITextLayoutEngine TextLayout => State.ShapeContext.TextLayout;

    internal InteractionClock Clock => State.Clock;

    /// <summary>The area the toolbar leaves free, where the card sits.</summary>
    internal Rect2 FreeArea => owner.ChromeLayout.FreeArea;

    private bool ModalOpen
    {
        get
        {
            var items = State.Surfaces.Items;
            for ( var index = 0; index < items.Count; index++ )
            {
                if ( items[index]
                    .Traits.HasFlag( SurfaceTraits.Modal ) )
                {
                    return true;
                }
            }

            return false;
        }
    }

    private bool Hints => State.Config.Overlay.OnboardingHints;

    /// <summary>
    /// The saved state, read off the owner thread. A new profile's tour starts unless hints are off; a tour left by hiding goes on where it
    /// was. A tour replayed before the state arrived keeps what it did since, even once finished or skipped, and takes only the tips'
    /// counts from the file. Either way, the palette opens counted before the state arrived are added to the file's.
    /// </summary>
    internal void Configure( OnboardingDocument document, bool offerBackground, bool showing, string? releaseNotice )
    {
        var openedBefore = Arrived ? 0 : _saved.PaletteOpens;
        _backgroundAvailable = offerBackground;
        _showing = showing;
        SetReleaseNotice( releaseNotice );
        Load( OnboardingLoadEvent.StateArrived );
        if ( _load.WasReplayedFirst( ) )
        {
            _saved = MergeReplayed( document );
            if ( showing )
            {
                BeginShowing( );
            }

            _dirty = true;

            return;
        }

        var loaded = document.Normalize( );
        _saved = loaded with { PaletteOpens = loaded.PaletteOpens + openedBefore };
        if ( showing )
        {
            BeginShowing( );
        }

        if ( Hints && _saved.Tour == TourProgress.Pending )
        {
            Start( replayed: false );
        }
    }

    internal void SetReleaseNotice( string? releaseNotice ) => _releaseNotice = releaseNotice;

    /// <summary>
    /// The state a tour replayed before it arrived goes on with: the tour's progress stays this run's, and everything else comes from the
    /// file, the palette opens counted since added to the file's. A field the document gains comes from the file unless it is named here.
    /// </summary>
    private OnboardingDocument MergeReplayed( OnboardingDocument document ) => document with
    {
        SchemaVersion = _saved.SchemaVersion,
        Tour = _saved.Tour,
        Step = _saved.Step,
        Goals = _saved.Goals,
        PaletteOpens = document.PaletteOpens + _saved.PaletteOpens
    };

    /// <summary>The only writer of the load.</summary>
    private void Load( OnboardingLoadEvent change ) => _load = _load.After( change );

    /// <summary>
    /// A configuration reload: hints turned off stop a tour that started by itself, which stays where it was for when they are back, and
    /// close a tip; turned on, they start a tour the saved state still has pending. A replayed tour runs regardless.
    /// </summary>
    internal void Reconfigure( )
    {
        if ( !Arrived )
        {
            return;
        }

        if ( State.Config.Touch.Gestures != true )
        {
            DismissTouchTip( );
        }

        if ( !Hints )
        {
            if ( Tour( TourEvent.HintsOff ) )
            {
                owner.Canvas.CancelTourTap( );
            }

            _tip = null;
            CloseTip( );
        }
        else if ( _tour is not RunningTour && _saved.Tour == TourProgress.Pending )
        {
            Start( replayed: false );
        }
    }

    internal bool Met( TourGoal goal ) => _saved.Goals.Contains( goal.ToString( ) );

    /// <summary>Whether the status line still suggests the palette: only until it has been found, and not over the tour.</summary>
    internal bool PaletteHintShown => Arrived && Hints && !Touring && _saved.PaletteOpens < PaletteHintOpens;

    /// <summary>The key a command has now, or null when it has none.</summary>
    internal string? Key( string command )
    {
        var definition = owner.Commands.Get( command );
        var chords = owner.Commands.Bindings( definition.Id );

        return chords.IsDefaultOrEmpty ? null : chords[0].Display;
    }

    /// <summary>What the step says, with the keys the configuration gives the commands it names.</summary>
    internal string Body( int step )
    {
        if ( PermissionStep )
        {
            return UiText.Tour.PermissionBody;
        }

        if ( ImportStep )
        {
            return ImportBody;
        }

        if ( ReadyStep )
        {
            return ReadyBody;
        }

        if ( step == UiText.Tour.Steps.Length )
        {
            return UiText.Tour.BackgroundBody;
        }

        return ( TourStepId ) step switch
        {
            TourStepId.DrawAndUndo => UiText.Tour.DrawBody( Key( CommandNames.ClearCanvas ) ),
            TourStepId.ColourAndSize => ColorAndSizeBody( ),
            TourStepId.HideAndComeBack => UiText.Tour.HideBody( ShowHideKey ),
            _ => UiText.Tour.Bodies[step]
        };
    }

    private string ColorAndSizeBody( ) =>
        UiText.Tour.ColorAndSizeBody( Key( CommandNames.SetColorRed ), Key( CommandNames.IncreaseThickness ), Key( CommandNames.DecreaseThickness ) );

    /// <summary>
    /// A surface opened: a menu, the palette or help meet their goals however they were opened. An object's own actions, which a right-click
    /// on it opens, are a menu where you point too.
    /// </summary>
    internal void Opened( SurfaceId id )
    {
        LearnSurface( id );
        if ( id.Value == SurfaceNames.Palette )
        {
            Meet( TourGoal.Palette );
        }
        else if ( id.Value == SurfaceNames.Help )
        {
            Meet( TourGoal.Help );
        }
        else if ( id.Value is SurfaceNames.Menu or SurfaceNames.Properties || id == RadialMenuSurface.SurfaceId )
        {
            Meet( TourGoal.Menu );
        }
    }

    /// <summary>After each input and command: colour and size changes meet their goals, and a tip waiting for the panels to close shows.</summary>
    internal Outcome Settle( )
    {
        if ( Touring )
        {
            ObserveTourStyles( );
        }

        var practice = SettlePractice( );

        SettleShortcutTip( );
        OfferRelease( );
        SettleDiscovery( );

        if ( !_dirty || !Arrived || _saved.Unavailable )
        {
            return practice;
        }

        _dirty = false;

        return practice.Combine( Outcome.With( new SaveOnboarding( _saved ) ) );
    }

    private void OfferRelease( )
    {
        if ( _releaseNotice is not { } release || !CanOfferRelease( release ) )
        {
            return;
        }

        State.Notices.Tell( UiText.AppNotices.InstalledRelease( release ), NoticeKind.InstalledRelease );
        _saved = _saved with { LastNotifiedRelease = release };
        _dirty = true;
    }

    private bool CanOfferRelease( string release ) =>
        owner.Publisher.Question is null && !_saved.Unavailable && _saved.LastNotifiedRelease != release && Hints && !Touring && TipShown && Quiet &&
        !HasTip && !owner.NoticeToastShown && State.Notices.Text is null && State.WaitingMessages == 0 &&
        State.StatusBarShown && State.StatusBarOptions.StatusBarInteractive && owner.ChromeLayout.FitsReleaseCue;
}
