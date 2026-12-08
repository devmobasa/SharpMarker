using System.Collections.Immutable;
using SharpMarker.Domain;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;
using FontNames = SharpMarker.Domain.FontNames;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Notices;

/// <summary>Where the tour card's parts sit, shared by the surface that takes its clicks and the painter that draws it.</summary>
public static class TourCardLayout
{
    public const float Width = 320;

    public const float Padding = 16;

    public const float BodyLine = 18;

    public const float TaskRow = 26;

    public static readonly TextStyle BodyFont = new( FontNames.Sans, 13 );

    private const float Eyebrow = 16, Title = 22, Gap = 10, Buttons = 30;

    /// <summary>The card's width: its own, or the free area's less a margin on an output narrower than that.</summary>
    public static float PanelWidth( Rect2 free ) => MathF.Min( Width, MathF.Max( 0, free.Width - 16 ) );

    /// <summary>The width body text wraps at.</summary>
    public static float TextWidth( Rect2 free ) => MathF.Max( 0, PanelWidth( free ) - 2 * Padding );

    public static float Height( int lines, int tasks, bool import = false ) =>
        2 * Padding + Eyebrow + Title + 6 + lines * BodyLine + Gap + tasks * TaskRow + Gap + Buttons + (import ? Buttons : 0);

    /// <summary>The body lines a free area of this height has room for beside the rest of the card: as many as fit, down to none.</summary>
    public static int Fitting( Rect2 free, int lines, int tasks, bool import = false )
    {
        while ( lines > 0 && Height( lines, tasks, import ) > free.Height - 8 )
        {
            lines--;
        }

        return lines;
    }

    /// <summary>
    /// At the top right of the area the toolbar leaves free, moved up as far as it must to end within it and narrowed to fit across it, so
    /// its buttons stay on the output however short or narrow it is.
    /// </summary>
    public static Rect2 Panel( Rect2 free, int lines, int tasks, bool import = false )
    {
        var (width, height) = (PanelWidth( free ), Height( lines, tasks, import ));
        var left = MathF.Max( free.Left, free.Right - width - 8 );
        var top = MathF.Max( 0, MathF.Min( free.Top + 8, free.Bottom - height ) );

        return new( left, top, left + width, top + height );
    }

    public static Rect2 EyebrowBox( Rect2 panel ) => new( panel.Left + Padding, panel.Top + Padding, SkipBox( panel ).Left, panel.Top + Padding + Eyebrow );

    public static Rect2 TitleBox( Rect2 panel ) => new( panel.Left + Padding, panel.Top + Padding + Eyebrow, panel.Right - Padding,
        panel.Top + Padding + Eyebrow + Title );

    public static Rect2 BodyBox( Rect2 panel, int line )
    {
        var top = panel.Top + Padding + Eyebrow + Title + 6 + line * BodyLine;

        return new( panel.Left + Padding, top, panel.Right - Padding, top + BodyLine );
    }

    public static Rect2 TaskBox( Rect2 panel, int lines, int task )
    {
        var top = BodyBox( panel, lines )
                      .Top +
                  Gap +
                  task * TaskRow;

        return new( panel.Left + Padding, top, panel.Right - Padding, top + TaskRow );
    }

    /// <summary>Skip tour stays in the top right as the card grows with its contents.</summary>
    public static Rect2 SkipBox( Rect2 panel ) => new( panel.Right - Padding - MathF.Min( 82, Half( panel ) ), panel.Top + Padding - 4,
        panel.Right - Padding, panel.Top + Padding + Eyebrow + 4 );

    public static Rect2 NextBox( Rect2 panel ) => new( panel.Right - Padding - MathF.Min( 116, Half( panel ) ), panel.Bottom - Padding - Buttons,
        panel.Right - Padding, panel.Bottom - Padding );

    public static Rect2 BackBox( Rect2 panel ) => new( panel.Left + Padding, panel.Bottom - Padding - Buttons,
        panel.Left + Padding + MathF.Min( 56, Half( panel ) / 2 ), panel.Bottom - Padding );

    public static Rect2 LaterBox( Rect2 panel ) => new( BackBox( panel ).Right, panel.Bottom - Padding - Buttons,
        NextBox( panel ).Left, panel.Bottom - Padding );

    public static Rect2 SkipImportBox( Rect2 panel ) => new( panel.Left + Padding, panel.Bottom - Padding - 2 * Buttons,
        panel.Right - Padding, panel.Bottom - Padding - Buttons );

    private static float Half( Rect2 panel ) => MathF.Max( 0, (panel.Width - 2 * Padding - 8) / 2 );
}

public static class TourCardButtons
{
    public const string Next = "next";

    public const string Back = "back";

    public const string Later = "later";

    public const string SkipImport = "skip-import";
}

/// <summary>
/// The tour's card at the top right: where the tour stands, the step, what to do with the keys for it, what is done, and Skip tour and
/// Next. It takes clicks on itself, Shift+Escape before anything else sees it, and the final choice's answer keys when focused, so drawing
/// goes on everywhere else, and hides while a modal panel or a chrome mode covers the chrome.
/// </summary>
internal sealed class TourCardSurface( Onboarding app ) : IDodging
{
    internal const string Name = "tour";

    private string? _pressed;

    private (int Step, TourStep Definition, bool StartsAtLogin, ImmutableArray<string> Goals, Rect2 Free, string? Toggle, CommandCatalog Keys,
        string Language, TourCardVisual Visual)? _laid;

    public SurfaceId Id { get; } = new( Name );

    public SurfaceTraits Traits => app.Touring ? SurfaceTraits.AcceptsKeys : SurfaceTraits.None;

    public int StackOrder => 26;

    public bool WantsKeys => false;

    public bool WantsKey( KeyEvent key ) => app.CanAnswerBackground( key ) || CanContinue( key );

    private bool CanContinue( KeyEvent key ) => key.Key == KeyCode.Space && app.CanNavigate( key );

    public bool GuardsInput( InputEvent input ) =>
        input is KeyEvent { Pressed: true, Repeat: false, Key: KeyCode.Escape, Mods: Modifiers.Shift } && app.CardShown;

    /// <summary>Shift+Escape skips the tour while the card shows, in the router's first row, above a playback's guard.</summary>
    public Outcome? Guard( InputEvent input )
    {
        if ( !GuardsInput( input ) )
        {
            return null;
        }

        return app.SkipFromKey( );
    }

    public bool Contains( Point2 point ) => app.CardShown &&
                                            Visual( )
                                                .Panel.Contains( point );

    public Rect2? Resting => app.CardShown
        ? Visual( )
            .Panel
        : null;

    /// <summary>How far the chrome is drawn and hit from where it rests while it slides aside from a stroke.</summary>
    public Vector2 Shift { get; private set; }

    public void Dodged( Vector2 shift ) => Shift = shift;

    public Claim ClaimPointer( Point2 point, MouseButton? button ) => !Contains( point ) ? Claim.None :
        button == MouseButton.Left && Hit( point ) is not null ? Claim.Capture : Claim.Consume;

    public Outcome Handle( InputEvent input )
    {
        if ( input is KeyEvent key && app.CanAnswerBackground( key ) )
        {
            return app.AnswerBackground( key.Key == KeyCode.Y );
        }

        if ( input is InteractionCanceled or FocusChanged { Gained: false } )
        {
            Closed( );

            return Outcome.Ignored;
        }

        if ( input is KeyEvent navigation && CanContinue( navigation ) )
        {
            return app.Continue( );
        }

        if ( input is not PointerButton { Button: MouseButton.Left } button )
        {
            return Outcome.Ignored;
        }

        // A release ends the press whether or not the card shows, so a card hidden meanwhile does not come back with a button held.
        var pressed = _pressed;
        if ( !button.Pressed )
        {
            _pressed = null;
        }

        if ( !app.CardShown )
        {
            return Outcome.Ignored;
        }

        var hit = Hit( button.Position );
        if ( button.Pressed )
        {
            _pressed = hit;

            return Outcome.Consumed;
        }

        if ( pressed is not null && pressed == hit )
        {
            return Activate( pressed );
        }

        return Outcome.Consumed;
    }

    private Outcome Activate( string button )
    {
        switch ( button )
        {
            case TokenNames.Skip:
                app.Skip( );
                break;
            case TourCardButtons.Back:
                app.Back( );
                break;
            case TourCardButtons.SkipImport:
                return app.Continue( );
            case TourCardButtons.Later:
                if ( app.PermissionStep )
                {
                    return app.OpenPermission( );
                }

                if ( app.ImportStep )
                {
                    return app.CopyImport( prompt: true );
                }

                return app.ReadyStep ? app.ReplayTour( ) : app.OpenIntegrationSettings( );
            default:
                return app.ImportStep ? app.CopyImport( prompt: false ) : app.Continue( );
        }

        return Outcome.Consumed;
    }

    private string? Hit( Point2 point )
    {
        var visual = Visual( );
        var panel = visual.Panel;
        if ( TourCardLayout.SkipBox( panel ).Contains( point ) )
        {
            return TokenNames.Skip;
        }

        if ( TourCardLayout.NextBox( panel ).Contains( point ) )
        {
            return TourCardButtons.Next;
        }

        if ( visual.SkipImportLabel is not null && TourCardLayout.SkipImportBox( panel ).Contains( point ) )
        {
            return TourCardButtons.SkipImport;
        }

        if ( visual.BackLabel is not null && TourCardLayout.BackBox( panel ).Contains( point ) )
        {
            return TourCardButtons.Back;
        }

        return visual.LaterLabel is not null && TourCardLayout.LaterBox( panel ).Contains( point ) ? TourCardButtons.Later : null;
    }

    /// <summary>The card as it stands, laid out again only when the step, the goals met, the free area or the keys change.</summary>
    private TourCardVisual Visual( )
    {
        var step = Math.Clamp( app.Step, 0, app.Steps.Length - 1 );
        var definition = app.Steps[step];
        var goals = app.CompletedGoals;

        var free = app.FreeArea;
        var toggle = app.ReadyStep || app.BackgroundStep ? app.ShowHideKey : null;
        if ( _laid is { } laid && laid.Step == step && ReferenceEquals( laid.Definition, definition ) && laid.StartsAtLogin == app.StartsAtLogin &&
             laid.Goals == goals && laid.Free == free && laid.Toggle == toggle &&
             laid.Language == app.UiText.Language && ReferenceEquals( laid.Keys, app.Commands ) )
        {
            return laid.Visual;
        }

        var lines = app
            .TextLayout.Layout( app.Body( step ), TourCardLayout.BodyFont, TourCardLayout.TextWidth( free ), app.UiText.Language )
            .Lines.Select( line => line.Text.TrimEnd( ) )
            .ToImmutableArray( );

        var tasks = app.ReadyStep ? app.ReadyKeys( toggle ) : Checklist( definition );
        var import = app.ImportStep;

        // On a short output the text gives way first, so the tasks and the buttons stay.
        lines = lines[..TourCardLayout.Fitting( free, lines.Length, tasks.Length, import )];
        var text = app.UiText.Tour;
        var eyebrow = step < text.Steps.Length ? text.Position( step + 1, text.Steps.Length ) : text.SetupPosition;
        var title = app.BackgroundStep ? app.IntegrationTitle( toggle ) : definition.Title;

        var visual = new TourCardVisual( TourCardLayout.Panel( free, lines.Length, tasks.Length, import ), eyebrow,
            title, lines, tasks, NextCaption( text ) )
        {
            SkipLabel = text.Skip,
            BackLabel = step > 0 ? text.Back : null,
            LaterLabel = SecondaryCaption( text ),
            SkipImportLabel = import ? text.ContinueHint( text.ImportSkip ) : null
        };

        _laid = (step, definition, app.StartsAtLogin, goals, free, toggle, app.Commands, app.UiText.Language, visual);

        return visual;
    }

    private ImmutableArray<TourTaskVisual> Checklist( TourStep definition ) => definition.Tasks
        .Select( task => new TourTaskVisual( task.Label, task.Command is { } command ? app.Key( command ) : null, app.Met( task.Goal ) ) )
        .ToImmutableArray( );

    private string? SecondaryCaption( TourText text )
    {
        if ( app.PermissionStep )
        {
            return text.PermissionAllow;
        }

        if ( app.ImportStep )
        {
            return text.ImportCopyPrompt;
        }

        if ( app.BackgroundStep )
        {
            return text.IntegrationSetup;
        }

        return app.ReadyStep ? text.TryAgain : null;
    }

    private string NextCaption( TourText text )
    {
        if ( app.ImportStep )
        {
            return text.ImportCopyCommand;
        }

        return text.ContinueHint( app.ReadyStep ? text.Finish : text.Next );
    }

    public void Build( DisplayListBuilder
 builder, LayoutContext layout )
    {
        if ( !app.CardShown )
        {
            return;
        }

        var laid = Visual( );
        var visual = _pressed is null ? laid : laid with { Pressed = _pressed };
        builder.Add( new( new( NodeLayer.Overlay, Name, 0 ), visual.Panel, NodeSpace.Screen, visual ) );
    }

    public long? NextDeadline( long now ) => null;

    public void Closed( ) => _pressed = null;
}
