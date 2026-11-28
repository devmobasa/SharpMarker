using Avalonia;
using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Layout;

namespace SharpMarker.Configurator;

/// <summary>
/// A reset that asks first. The trigger button is enabled while something differs from the defaults; one click turns it into the
/// question "Reset N settings?" with Reset and Cancel, and focus moves to Cancel. Cancel, Escape, any edit or leaving the page
/// withdraws the question. The reset itself is the caller's: it changes the draft only.
/// </summary>
internal sealed class ResetPrompt : IQuestion
{
    internal const string ConfirmSuffix = "_confirm";

    internal const string CancelSuffix = "_cancel";

    internal const string QuestionSuffix = "_question";

    private readonly ControlsText _text;

    private readonly Func<int> _count;

    private readonly Func<string> _state;

    private readonly Action _apply;

    private readonly Button _trigger;

    private readonly Button _confirm;

    private readonly Button _cancel;

    private readonly TextBlock _question;

    private readonly StackPanel _asking;

    private string _asked = "";

    /// <param name="name">The trigger's name; the question's buttons add _confirm and _cancel.</param>
    /// <param name="label">The trigger's text.</param>
    /// <param name="height">The buttons' height.</param>
    /// <param name="count">How many settings the reset would change.</param>
    /// <param name="state">The edited configuration as text, which changes whenever an edit is made.</param>
    /// <param name="apply">Resets the draft, after the question is confirmed.</param>
    internal ResetPrompt( ControlsText text, string name, string label, double height, Func<int> count, Func<string> state, Action apply )
    {
        _text = text;
        _count = count;
        _state = state;
        _apply = apply;
        _trigger = Make( name, label, CompanionTheme.Kit.SecondaryButton, height );
        _confirm = Make( name + ConfirmSuffix, text.Reset, CompanionTheme.Kit.PrimaryButton, height );
        _cancel = Make( name + CancelSuffix, text.Cancel, CompanionTheme.Kit.SecondaryButton, height );
        _question = new TextBlock { Name = name + QuestionSuffix, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetLiveSetting( _question, AutomationLiveSetting.Polite );
        _asking = new StackPanel { Orientation = Orientation.Horizontal, Spacing = CompanionTheme.Unit, IsVisible = false };
        _asking.Children.Add( _question );
        _asking.Children.Add( _confirm );
        _asking.Children.Add( _cancel );
        View = new StackPanel { Orientation = Orientation.Horizontal, VerticalAlignment = VerticalAlignment.Center };
        View.Children.Add( _trigger );
        View.Children.Add( _asking );
        _trigger.Click += ( _, _ ) => Ask( );
        _confirm.Click += ( _, _ ) => Confirm( );
        _cancel.Click += ( _, _ ) => Withdraw( );
        Refresh( );
    }

    internal StackPanel View { get; }

    internal Button Trigger => _trigger;

    public bool IsAsking => _asking.IsVisible;

    /// <summary>Shows the question for what would change now, and moves focus to Cancel; nothing to reset asks nothing.</summary>
    internal void Ask( )
    {
        var settings = _count( );
        if ( settings == 0 )
        {
            return;
        }

        _asked = _state( );
        _question.Text = _text.ResetQuestion( settings );
        Show( true );
        Questions.Asked( this, View );
        _cancel.Focus( );
    }

    /// <summary>Takes the question back, leaving focus on the trigger when the question had it.</summary>
    public void Withdraw( )
    {
        if ( !IsAsking )
        {
            return;
        }

        var focused = _cancel.IsKeyboardFocusWithin || _confirm.IsKeyboardFocusWithin;
        Show( false );
        if ( focused && _trigger.IsEnabled )
        {
            _trigger.Focus( );
        }
    }

    /// <summary>Enables the trigger while something differs from the defaults, and withdraws a question that an edit has made stale.</summary>
    internal void Refresh( )
    {
        _trigger.IsEnabled = _count( ) > 0;
        if ( IsAsking && _state( ) != _asked )
        {
            Withdraw( );
        }
    }

    private void Confirm( )
    {
        Show( false );
        _apply( );
    }

    private void Show( bool asking )
    {
        _asking.IsVisible = asking;
        _trigger.IsVisible = !asking;
    }

    private static Button Make( string name, string label, Avalonia.Styling.ControlTheme theme, double height )
    {
        var button = new Button { Name = name, Content = label, Theme = theme, Height = height, VerticalAlignment = VerticalAlignment.Center };
        AutomationProperties.SetName( button, label );

        return button;
    }
}
