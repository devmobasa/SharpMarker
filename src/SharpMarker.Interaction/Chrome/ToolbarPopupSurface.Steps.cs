using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Widgets;
using TokenNames = SharpMarker.Interaction.Names.TokenNames;

namespace SharpMarker.Interaction.Chrome;

internal sealed partial class ToolbarPopupSurface
{
    private const float StepperWidth = 28;

    private const float StepCountWidth = 36;

    private const float PaceStepSeconds = 0.1f;

    private int? _previewPaceMs;

    private ToolbarConfig? _lastStepToolbar;

    private DrawingConfig? _lastStepDrawing;

    private void AddStepRows( System.Collections.Generic.List<Widget> rows )
    {
        var text = App.UiText.Popup;
        rows.Add( new SectionHeader( StepSectionNames.Header ) { Label = text.StepUndoRedo } );
        rows.Add( new Toggle( StepSectionNames.Buttons, StepSectionNames.Buttons, App.Toolbar.StepSection )
        {
            Look = WidgetLook.Check,
            Label = text.StepButtons
        } );

        rows.Add( new Toggle( StepSectionNames.Delay, StepSectionNames.Delay, App.Toolbar.StepDelay )
        {
            Look = WidgetLook.Check,
            Label = text.DelaySlider
        } );

        if ( App.Toolbar.StepSection )
        {
            rows.Add( StepRow( undo: true ) );
            rows.Add( StepRow( undo: false ) );
        }

        if ( App.Toolbar.StepDelay )
        {
            var seconds = (_previewPaceMs ?? App.Config.Drawing.ReplayStepMs) / ( float ) ReplayPaceLimits.MillisecondsPerSecond;
            rows.Add( new Slider( StepSectionNames.Pace, StepSectionNames.Pace, seconds,
                ReplayPaceLimits.MinimumMs / ( float ) ReplayPaceLimits.MillisecondsPerSecond,
                ReplayPaceLimits.MaximumMs / ( float ) ReplayPaceLimits.MillisecondsPerSecond )
            {
                Label = text.Pace,
                Inline = true,
                WheelStep = PaceStepSeconds,
                Snap = PaceStepSeconds
            } );
        }
    }

    private Row StepRow( bool undo )
    {
        var name = undo ? CommandNames.CustomUndo : CommandNames.CustomRedo;
        var command = App.Commands.Get( name );
        var availability = App.Availability( name );
        var shortcut = string.Join( StepSectionNames.KeySeparator, App
            .Commands.Bindings( command.Id )
            .Select( chord => chord.Display ) );
        var count = undo ? App.Config.Drawing.CustomUndoSteps : App.Config.Drawing.CustomRedoSteps;
        var text = App.UiText.Popup;

        return new Row( undo ? StepSectionNames.UndoRow : StepSectionNames.RedoRow, [
            new Button( command.Id.Value, name )
            {
                Label = command.Label,
                Shortcut = shortcut,
                Hint = StepCommandHint( availability, command.Label, shortcut ),
                Enabled = availability.Available
            },
            new Button( undo ? StepSectionNames.UndoLess : StepSectionNames.RedoLess, undo ? StepSectionNames.UndoLess : StepSectionNames.RedoLess )
            {
                Label = StepSectionNames.Minus,
                Hint = text.AdjustSteps( command.Label, increase: false ),
                PreferredWidth = StepperWidth
            },
            new Caption( undo ? StepSectionNames.UndoCount : StepSectionNames.RedoCount )
            {
                Label = count.ToString( CultureInfo.InvariantCulture ),
                Centered = true,
                PreferredWidth = StepCountWidth
            },
            new Button( undo ? StepSectionNames.UndoMore : StepSectionNames.RedoMore, undo ? StepSectionNames.UndoMore : StepSectionNames.RedoMore )
            {
                Label = StepSectionNames.Plus,
                Hint = text.AdjustSteps( command.Label, increase: true ),
                PreferredWidth = StepperWidth
            }
        ] )
        { Packed = true };
    }

    private static string? StepCommandHint( Availability availability, string label, string shortcut )
    {
        if ( !availability.Available )
        {
            return availability.Text;
        }

        return shortcut.Length == 0 ? null : label + StepSectionNames.HintSeparator + shortcut;
    }

    private bool HaveStepRowsChanged( ) => _pane == TokenNames.Canvas &&
        (!ReferenceEquals( _lastStepToolbar, App.Toolbar ) || !ReferenceEquals( _lastStepDrawing, App.Config.Drawing ) ||
         !ReferenceEquals( _lastSession, App.Session ));

    /// <summary>Dragging changes only the slider's preview; releasing or accepting typed seconds writes the configuration once.</summary>
    private sealed class PaceEdit( ToolbarPopupSurface popup ) : IPropertyEdit
    {
        public bool Preview( string id, PropertyValue value )
        {
            if ( id != StepSectionNames.Pace || value is not PropertyValue.Number { Value: var seconds } || !float.IsFinite( seconds ) )
            {
                return false;
            }

            popup._previewPaceMs = Math.Clamp( ( int ) MathF.Round( seconds * ReplayPaceLimits.MillisecondsPerSecond ),
                ReplayPaceLimits.MinimumMs, ReplayPaceLimits.MaximumMs );

            popup.Refresh( );

            return true;
        }

        public Outcome Commit( )
        {
            var result = popup._previewPaceMs is { } milliseconds ? popup.App.SetReplayPace( milliseconds ) : Outcome.Consumed;
            popup._previewPaceMs = null;
            popup.Refresh( );

            return result;
        }

        public void Cancel( )
        {
            popup._previewPaceMs = null;
            popup.Refresh( );
        }
    }
}
