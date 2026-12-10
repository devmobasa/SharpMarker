using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Boards;
using SharpMarker.Interaction.Canvas;
using SharpMarker.Interaction.Chrome;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Presentation;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed class StyleContext : DocumentReadContext
{
    private readonly InteractionRuntime _owner;

    private (float Before, long Deadline)? _highlightSave;

    internal StyleContext( InteractionRuntime owner ) : base( owner.State ) => _owner = owner;

    internal ToolSettings? PreviewTools => _owner.State.PreviewTools;

    internal float SpotlightMagnification => _owner.State.SpotlightMagnification;

    internal StyleTarget? PresentationStyleTarget => _owner.Canvas.Presentation.Mode switch
    {
        PresentationMode.Spotlight => StyleTarget.Spotlight,
        PresentationMode.Highlight when _owner.Text.Active is null => StyleTarget.HighlightRing,
        _ => null
    };

    internal float HighlighterOpacity => _owner.State.Config.Drawing.HighlighterOpacity;

    internal long? HighlightSaveDeadline => _owner.Styles.Active?.Target == StyleTarget.HighlightRing ? null : _highlightSave?.Deadline;

    internal StyleTarget? PresentationTargetFor( string? property ) => PresentationStyleTarget switch
    {
        StyleTarget.HighlightRing when property == HighlightRingStyle.Property => StyleTarget.HighlightRing,
        StyleTarget.Spotlight when property == ToolbarStyles.SpotlightProperty => StyleTarget.Spotlight,
        _ => null
    };

    internal void SetSpotlightMagnification( float value ) => _owner.State.SpotlightMagnification = SpotlightValues.NormalizeMagnification( value );

    internal void SpotlightFeedback( ) => _owner.Chrome.SpotlightFeedback( action: true );

    internal void PrepareStyleEdit( StyleTarget? target )
    {
        if ( target != StyleTarget.HighlightRing )
        {
            _owner.FinishImageCrop( true );
            _owner.Canvas.FinishBend( );
        }
    }

    internal bool IsHighlightRadiusStep( string command ) =>
        command is CommandNames.IncreaseThickness or CommandNames.DecreaseThickness && PresentationStyleTarget == StyleTarget.HighlightRing;

    internal Outcome? StepHighlightRadius( int steps )
    {
        if ( PresentationStyleTarget != StyleTarget.HighlightRing )
        {
            return null;
        }

        var current = _owner.State.Config.ClickHighlight.Radius;
        var radius = Math.Clamp( current + steps * ( float ) HighlightRingStyle.StepPixels, ClickHighlightLimits.MinimumRadius,
            ClickHighlightLimits.MaximumRadius );

        if ( radius != current )
        {
            PreviewHighlightRadius( radius );
            SetHighlightRadius( radius );
        }

        return Outcome.Consumed;
    }

    internal bool PreviewHighlightRadius( float radius )
    {
        var presentation = _owner.Canvas.Presentation;
        if ( radius == presentation.ClickRadius )
        {
            return false;
        }

        presentation.Configure( _owner.State.Config.ClickHighlight with { Radius = radius } );
        var pointer = _owner.Held.Pointer;
        if ( IsOverCanvas( pointer ) )
        {
            presentation.PreviewSizeAt( pointer );
        }

        _owner.State.Notices.Tell( _owner.UiText.ChromeNotices.HighlightRingSize( radius ) );

        return true;
    }

    private bool IsOverCanvas( Point2 pointer ) => !_owner.Held.PointerAway && _owner.Router.PointerOwner is not null &&
        _owner.Router.SurfaceAt( pointer )?.Value == SurfaceNames.Canvas;

    internal void CancelHighlightRadius( )
    {
        var presentation = _owner.Canvas.Presentation;
        var state = _owner.State;
        if ( state.Notices.Text == _owner.UiText.ChromeNotices.HighlightRingSize( presentation.ClickRadius ) )
        {
            state.Notices.Clear( );
        }

        presentation.Configure( state.Config.ClickHighlight );
        presentation.ClearSizePreview( );
    }

    internal Outcome CommitHighlightRadius( float? radius )
    {
        if ( radius is { } committed )
        {
            SetHighlightRadius( committed );
        }

        return Outcome.Consumed.Combine( FlushHighlightSave( ) );
    }

    private void SetHighlightRadius( float radius )
    {
        var state = _owner.State;
        var current = state.Config.ClickHighlight.Radius;
        if ( current == radius )
        {
            return;
        }

        var before = _highlightSave?.Before ?? current;
        var quiet = TimeSpan.FromMilliseconds( HighlightRingStyle.SaveQuietMilliseconds );
        _highlightSave = radius == before ? null : (before, state.Clock.After( quiet ));
        state.Config = WithRadius( state.Config, radius );
        _owner.Canvas.Presentation.Configure( state.Config.ClickHighlight );
    }

    internal AppConfig ReconcileHighlightRadius( AppConfig config )
    {
        if ( _highlightSave is not { } pending )
        {
            return config;
        }

        if ( config.ClickHighlight.Radius == pending.Before )
        {
            return WithRadius( config, _owner.State.Config.ClickHighlight.Radius );
        }

        _highlightSave = null;

        return config;
    }

    internal Outcome SavePendingHighlight( Outcome outcome, bool tick = false )
    {
        if ( _highlightSave is null )
        {
            return outcome;
        }

        if ( outcome.Effects.Any( static effect => effect is SaveConfiguration ) )
        {
            var radius = _owner.State.Config.ClickHighlight.Radius;
            _highlightSave = null;

            return outcome with { Effects = [.. outcome.Effects.Select( effect => WithHighlightRadius( effect, radius ) )] };
        }

        var quiet = tick && _owner.State.Clock.Timestamp >= HighlightSaveDeadline;
        if ( _owner.Canvas.Presentation.Mode != PresentationMode.Highlight || quiet ||
             outcome.Effects.Any( static effect => effect is SaveToolbar or SaveOverlayPreferences or SaveStyleLibrary ) )
        {
            return FlushHighlightSave( ).Combine( outcome );
        }

        return outcome;
    }

    internal Outcome FlushHighlightSave( )
    {
        if ( _highlightSave is null )
        {
            return Outcome.Ignored;
        }

        _highlightSave = null;

        return Outcome.With( new SaveConfiguration( _owner.State.Config ) );
    }

    private static Effect WithHighlightRadius( Effect effect, float radius ) =>
        effect is SaveConfiguration save ? save with { Config = WithRadius( save.Config, radius ) } : effect;

    private static AppConfig WithRadius( AppConfig config, float radius ) =>
        config with { ClickHighlight = config.ClickHighlight with { Radius = radius } };

    internal void SetPreviewTools( ToolSettings? tools ) => _owner.State.PreviewTools = tools;

    /// <summary>A selection's preview shows only while no other owner holds the shared slot.</summary>
    internal void SetPreview( object owner, ScenePreview preview ) => _owner.State.PreviewSlot.Set( owner, preview );

    internal void ReleasePreview( object owner ) => _owner.State.PreviewSlot.Release( owner );

    internal Outcome Apply( EditResult<Scene> result, string label, bool warnSkippedLocks = false ) =>
        _owner.Publisher.Apply( result, label, warnSkippedLocks: warnSkippedLocks );

    internal void RememberProperty( string id, PropertyValue value ) => _owner.Styles.RememberProperty( id, value );

    /// <summary>The text being typed as it was and as it is, whose changed colour or size meets the tour's goal as a selection's does.</summary>
    internal void Restyled( Shape was, Shape now ) => _owner.Publisher.Restyled( was, now );

    internal bool ValidProperty( string id, PropertyValue value, IEnumerable<Shape> shapes ) => _owner.Styles.ValidProperty( id, value, shapes );

    internal void PublishDefaults( ToolSettings tools )
    {
        _owner.Publisher.Publish( _owner.State.Session with { Tools = tools } );
        ForgetPresetAfterStyleEdit( );
    }

    internal void ForgetPresetAfterStyleEdit( )
    {
        if ( _owner.Publisher.Question is null )
        {
            _owner.State.StyleLibrary.ForgetPreset( );
        }
    }
}
