using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Media;
using Tessera;

namespace SharpMarker.Configurator;

/// <summary>
/// An action that asks first, on its own line. The trigger is an ordinary button where the caller puts it; pressing it shows a row with
/// the question, a button that does it and Cancel, and moves the focus to Cancel. Cancel, Escape or an edit can withdraw the row.
/// </summary>
internal sealed class ConfirmAction : IQuestion
{
    internal const string ConfirmSuffix = "_confirm";

    internal const string CancelSuffix = "_cancel";

    internal const string QuestionSuffix = "_question";

    private readonly Action _apply;

    private readonly Button _confirm;

    private readonly Button _cancel;

    private readonly TextBlock _question;

    private readonly Control _returnFocus;

    /// <param name="name">The trigger's name; the question and its buttons add suffixes.</param>
    /// <param name="label">The trigger's text.</param>
    /// <param name="confirmLabel">The text of the button that does it, such as Delete.</param>
    /// <param name="height">The buttons' height.</param>
    /// <param name="apply">Does it, after the question is confirmed.</param>
    /// <param name="returnFocus">The control to focus when withdrawing the focused question; defaults to its trigger.</param>
    /// <param name="askWhen">When supplied, asks only if this returns true. Otherwise the trigger acts directly.</param>
    internal ConfirmAction( ControlsText text, string name, string label, string confirmLabel, double height, Action apply,
        bool destructive = false, Control? returnFocus = null, Func<bool>? askWhen = null )
    {
        _apply = apply;
        Trigger = Make( name, label, CompanionTheme.Kit.SecondaryButton, height );
        if ( askWhen is not null )
        {
            // A trigger whose label changes takes its accessible name from its current content.
            Trigger.ClearValue( AutomationProperties.NameProperty );
        }

        _returnFocus = returnFocus ?? Trigger;
        _confirm = Make( name + ConfirmSuffix, confirmLabel, destructive ? CompanionTheme.Kit.DestructiveButton : CompanionTheme.Kit.PrimaryButton, height );
        _cancel = Make( name + CancelSuffix, text.Cancel, CompanionTheme.Kit.SecondaryButton, height );
        _question = new TextBlock { Name = name + QuestionSuffix, VerticalAlignment = VerticalAlignment.Center, TextWrapping = TextWrapping.Wrap };
        AutomationProperties.SetLiveSetting( _question, AutomationLiveSetting.Polite );
        var choices = new WrapPanel
        {
            ItemSpacing = CompanionTheme.Unit,
            LineSpacing = CompanionTheme.Unit,
            VerticalAlignment = VerticalAlignment.Center,
            Children = { _confirm, _cancel }
        };

        Prompt = new Border
        {
            Background = CompanionTheme.Brushes.Warning.Fill,
            CornerRadius = new CornerRadius( CompanionTheme.Metrics.ControlRadius ),
            Padding = new Thickness( 1.5 * CompanionTheme.Unit, CompanionTheme.Unit ),
            IsVisible = false,
            Child = new AdaptiveRow( _question, choices ) { MinStartWidth = 12 * CompanionTheme.Unit, StackedAlignment = HorizontalAlignment.Left }
        };

        Trigger.Click += ( _, _ ) =>
        {
            if ( askWhen?.Invoke( ) == false )
            {
                _apply( );
            }
            else
            {
                Ask( );
            }
        };
        _confirm.Click += ( _, _ ) => Confirm( );
        _cancel.Click += ( _, _ ) => Withdraw( );
    }

    internal Button Trigger { get; }

    /// <summary>The row with the question; it takes a line of its own where the caller puts it.</summary>
    internal Border Prompt { get; }

    public bool IsAsking => Prompt.IsVisible;

    /// <summary>The question the row asks, such as "Delete this palette?".</summary>
    internal string Question { get; set; } = "";

    internal void SetAvailability( bool visible, bool enabled )
    {
        Trigger.IsVisible = visible;
        Trigger.IsEnabled = enabled;
        if ( !visible || !enabled )
        {
            Withdraw( );
        }
    }

    /// <summary>Shows the question, and moves the focus to Cancel.</summary>
    internal void Ask( )
    {
        if ( !Trigger.IsEnabled )
        {
            return;
        }

        _question.Text = Question;
        Prompt.IsVisible = true;
        Questions.Asked( this, Prompt );
        _cancel.Focus( );
    }

    /// <summary>Takes the question back, restoring focus to the chosen control when the question had it.</summary>
    public void Withdraw( )
    {
        if ( !IsAsking )
        {
            return;
        }

        var focused = _cancel.IsKeyboardFocusWithin || _confirm.IsKeyboardFocusWithin;
        Prompt.IsVisible = false;
        if ( focused && _returnFocus.IsEnabled )
        {
            _returnFocus.Focus( );
        }
    }

    private void Confirm( )
    {
        Prompt.IsVisible = false;
        _apply( );
    }

    private static Button Make( string name, string label, Avalonia.Styling.ControlTheme theme, double height )
    {
        var button = new Button { Name = name, Content = label, Theme = theme, Height = height, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName( button, label );

        return button;
    }
}
