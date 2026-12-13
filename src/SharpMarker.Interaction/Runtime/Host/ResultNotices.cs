using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Input;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Names;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;
using SharpMarker.Interaction.Runtime.Core;
using SharpMarker.Interaction.Sessions;

namespace SharpMarker.Interaction.Runtime.Host;

/// <summary>Buttons for completed actions; every retained callback checks the state it would act on.</summary>
internal sealed partial class ResultNotices( InteractionRuntime owner )
{
    internal Outcome Reopen( )
    {
        if ( owner.State.ChromeMode == ChromeMode.Recording )
        {
            return Outcome.Consumed;
        }

        switch ( owner.State.Notices.LastClosed )
        {
            case string text:
                owner.State.Notices.Reopen( text );

                break;
            case ClosedNotice.Result result when result.Stands( ):
                owner.CloseToast( );
                owner.State.Surfaces.Push( new NoticeToastSurface( owner.Operations, result.Id.Value, result.Text, result.Action, result.Second,
                    result.Stands ) );

                break;
            default:
                owner.State.Notices.Tell( owner.UiText.CommandPanel.NoLastNotice, NoticeKind.ReplayUnavailable );

                break;
        }

        return Outcome.Consumed;
    }

    internal void Offer( string name, string message, NoticeAction action, NoticeAction? second, Func<bool>? stands )
    {
        action = Guard( action, stands );
        second = second is null ? null : Guard( second, stands );
        if ( owner.CompletingActivity is { } operation )
        {
            owner.State.Operations.History.Actions( operation, action, second );
        }
        else
        {
            var id = owner.State.Operations.RememberResult( message );
            owner.State.Operations.History.Actions( id, action, second );
        }

        if ( owner.State.ChromeMode == ChromeMode.Recording )
        {
            return;
        }

        owner.CloseToast( );
        owner.State.Surfaces.Push( new NoticeToastSurface( owner.Operations, name, message, action, second, stands ) );
    }

    internal void Session( SessionFileResolved resolved )
    {
        if ( resolved is { RecoveryPath: { } recovery } )
        {
            owner.Offer( ResultNames.SessionToast, resolved.Notice,
                new( ResultNames.OpenRecovery, owner.UiText.Feedback.Results[ResultTextKey.OpenRecovery],
                    ( ) => owner.Sessions.Request( SessionFileAction.Open, recovery ) ) );
        }
        else if ( resolved is { Success: true, Forgotten: { } forgotten } )
        {
            owner.Offer( ResultNames.SessionToast, resolved.Notice, new( ResultNames.UndoRecent, owner.UiText.Feedback.Undo,
                ( ) => owner.Sessions.Request( SessionFileAction.RestoreRecent, restoreRecent: forgotten ) ) );
        }
        else
        {
            owner.State.Notices.Tell( resolved.Notice );
        }
    }

    internal static NoticeAction Guard( NoticeAction action, Func<bool>? stands )
    {
        if ( stands is null )
        {
            return action;
        }

        return action with { Run = ( ) => stands( ) ? action.Run( ) : Outcome.Consumed };
    }

    internal void CloseStaleToast( )
    {
        var items = owner.State.Surfaces.Items;
        for ( var index = 0; index < items.Count; index++ )
        {
            if ( items[index] is NoticeToastSurface { Stands: false } toast )
            {
                owner.State.Surfaces.Remove( toast.Id );

                return;
            }
        }
    }

    /// <summary>Reads only the background facts; a validity check must not materialize a backdrop on each step.</summary>
    internal bool IsLiveDesktopUnavailable( ) => owner.State.Scene.Background switch
    {
        InheritBackground => owner.State.Session.Document.FindBoard( owner.State.Scene.Board )?.Look.Color is not null,
        ImageBackground => true,
        _ => false
    };

    internal void Settings( string message, ConfiguratorFieldTarget field )
    {
        owner.State.Notices.Clear( );
        owner.Offer( LocalNames.SettingsToast, message,
            new( LocalNames.Settings, owner.UiText.Feedback.Settings, ( ) => owner.Chrome.OpenConfigurator( field.Section, field ) ) );
    }

    internal void Cleared( int count )
    {
        owner.State.Notices.Clear( );

        var state = owner.State;
        var session = state.Session.Info.Id;
        var scene = state.Scene.Id;
        var history = state.Session.Histories.GetValueOrDefault( scene );
        var undo = owner.Commands.Bindings( owner.Commands.Get( CommandNames.Undo ).Id ).FirstOrDefault( ).Display;
        var message = owner.UiText.CanvasNotices.Cleared( count, undo );
        owner.Offer( LocalNames.ClearToast, message, owner.CommandButton( owner.UiText.Feedback.Undo, CommandNames.Undo ),
            stands: ( ) => state.Session.Info.Id == session && state.Scene.Id == scene &&
                          ReferenceEquals( state.Session.Histories.GetValueOrDefault( scene ), history ) && !HasUndoInterception( ) );
    }

    private bool HasUndoInterception( ) => owner.Canvas.HasGesture || owner.Styles.Active is not null || owner.ImageCrop is not null ||
        owner.Text.Active is not null || owner.State.HasPreview ||
        owner.Router.ButtonsHeld && owner.Router.Captured?.Value != LocalNames.ClearToast;

    internal void Saved( string path, OperationMessage message )
    {
        var description = message.Describe( owner.UiText );
        if ( IsRepeatedHelper( message.Feedback ) )
        {
            AttachFileActions( path );
            owner.State.Notices.Tell( description );

            return;
        }

        AttachFileActions( path, description );
    }

    private void AttachFileActions( string path, string? toast = null )
    {
        NoticeAction copy = new( LocalNames.Copy, owner.UiText.Feedback.CopyPath, ( ) => owner.Operations.CopyPath( path ) );
        NoticeAction open = new( LocalNames.Open, owner.UiText.Feedback.OpenFolder, ( ) => owner.Operations.OpenFolder( path ) );

        if ( toast is not null )
        {
            // The path can still be copied later. The host checks the target when opening its folder.
            owner.Offer( SurfaceNames.SavedToast, toast, copy, open, stands: static ( ) => true );
        }
        else if ( owner.CompletingActivity is { } operation )
        {
            owner.State.Operations.History.Actions( operation, copy, open );
        }
    }

    internal void Frozen( string message )
    {
        owner.State.Notices.Clear( );

        var frozen = owner.State.Viewport.Frozen;
        owner.Offer( LocalNames.FrozenToast, message,
            owner.CommandButton( owner.UiText.Feedback.Results[ResultTextKey.GoLive], CommandNames.ToggleFreeze ),
            stands: ( ) => frozen is not null && ReferenceEquals( owner.State.Viewport.Frozen, frozen ) );
    }

    internal void HiddenChrome( string command, string message ) => owner.Offer( LocalNames.HiddenToast, message,
        owner.CommandButton( owner.UiText.Feedback.Results[ResultTextKey.ShowAgain], command ),
        stands: ( ) => IsChromeHidden( command ) );

    private bool IsChromeHidden( string command ) => command switch
    {
        CommandNames.ToggleZoomChip => !owner.State.ZoomPillVisible,
        CommandNames.ToggleStatusBar => !owner.State.StatusVisible,
        CommandNames.ToggleFloatingBadge => !owner.State.FloatingBadgeVisible,
        CommandNames.ToggleInputHud => !owner.InputHud.On,
        CommandNames.ToggleToolbar => !owner.State.Toolbar.Visible || owner.State.Toolbar.Display == ToolbarDisplay.Hidden,
        CommandNames.TogglePresenterTimer => !owner.Timer.Shown,
        _ => false
    };
}

file static class LocalNames
{
    internal const string Copy = "copy";

    internal const string Open = "open";

    internal const string SettingsToast = "result-settings";

    internal const string Settings = "settings";

    internal const string ClearToast = "drawings-cleared";

    internal const string FrozenToast = "screen-frozen";

    internal const string HiddenToast = "chrome-hidden";
}
