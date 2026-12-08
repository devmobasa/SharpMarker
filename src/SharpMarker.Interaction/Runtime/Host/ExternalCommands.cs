using System.Globalization;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction.Commands;
using SharpMarker.Interaction.Menus;
using SharpMarker.Interaction.Localization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Runtime.Host;

public enum ExternalCommandOrigin
{
    Cli, Key, Palette, Agent
}

public sealed record ExternalCommandCandidate( string Id, string Label );

public enum ExternalCommandError
{
    None, Refused, InvalidValue, TargetMissing, MatchedSeveral
}

public sealed record ExternalCommandResult( Outcome Outcome, ExternalCommandError Error = ExternalCommandError.None, string? Reason = null,
    ExternalCommandCandidate[]? Candidates = null );

internal sealed class ExternalCommands( InteractionRuntime runtime, UiText replyText )
{
    internal string? Refusal( string name, object? value = null )
    {
        if ( !runtime.State.Config.Daemon.AllowRemoteControl )
        {
            return replyText.Feedback.Results[ResultTextKey.RemoteControlDisabled];
        }

        var available = runtime.PaletteSource.RowAvailability( name, value, replyText );
        if ( available.Available )
        {
            return null;
        }

        return available.Text ?? replyText.Refusals.Reasons[available.Reason];
    }

    internal ExternalCommandResult Execute( CommandDef command, string? argument, ExternalCommandOrigin origin )
    {
        var name = command.Name;
        var kind = CommandArguments.Kind( name );
        var cannotParse = argument is null ? CommandArguments.RequiresValue( command.Specification ) : kind is null;
        if ( cannotParse )
        {
            var key = argument is null ? ResultTextKey.CommandValueRequired : ResultTextKey.CommandValueUnexpected;

            return new( Outcome.Consumed, ExternalCommandError.InvalidValue, replyText.Feedback.Results[key] );
        }

        var value = argument is null ? ParsedValue.Empty : ParseExternalValue( name, kind!.Value, argument );
        if ( value.Refusal is not null )
        {
            return new( Outcome.Consumed, value.Error, value.Refusal, value.Candidates );
        }

        if ( Refusal( name, value.Value ) is { } refusal )
        {
            return new( Outcome.Consumed, ExternalCommandError.Refused, refusal );
        }

        return RouteExternalCommand( command, value.Value, origin );
    }

    private ExternalCommandResult RouteExternalCommand( CommandDef command, object? value, ExternalCommandOrigin origin )
    {
        string? refusal = null;
        var label = runtime.Panels.RowLabel( command );
        var result = runtime.Router.RouteCommand( command.Name, name => runtime.Execute( name, value, fromKey: origin == ExternalCommandOrigin.Key ),
            text => refusal = text, replyText.CommandRefusal );

        refusal ??= result.Refusal?.Format( replyText );
        if ( refusal is null )
        {
            runtime.State.Notices.Tell( runtime.UiText.Feedback.OutsideCommand( label, origin == ExternalCommandOrigin.Agent ) );
        }

        return new( runtime.SettleAfterChange( result ), refusal is null ? ExternalCommandError.None : ExternalCommandError.Refused, refusal );
    }

    private ParsedValue ParseExternalValue( string name, CommandValueKind kind, string argument ) => kind switch
    {
        CommandValueKind.Colour when Rgba.TryParseHex( argument, out var color ) => new( color ),
        CommandValueKind.Number when IsFiniteNumber( argument, out var number ) => new( number ),
        CommandValueKind.Boolean when bool.TryParse( argument, out var enabled ) => new( enabled ),
        CommandValueKind.Text => new( argument ),
        CommandValueKind.Board or CommandValueKind.Page or CommandValueKind.Preset or CommandValueKind.Session or CommandValueKind.Choice =>
            ResolveExternalTarget( name, kind, argument ),
        _ => new( null, ExternalCommandError.InvalidValue, replyText.Feedback.Format( ResultTextKey.InvalidCommandValue, argument ) )
    };

    private static bool IsFiniteNumber( string argument, out float number ) =>
        float.TryParse( argument, NumberStyles.Float, CultureInfo.InvariantCulture, out number ) && float.IsFinite( number );

    private ParsedValue ResolveExternalTarget( string name, CommandValueKind kind, string argument )
    {
        var scope = TargetScope( name, kind );
        var targets = scope == PaletteKind.Sessions ? SessionTargets( ) : PaletteTargets( scope );
        var matched = CommandArguments.MatchTargets( targets, argument );
        if ( matched.Length == 1 )
        {
            return ApplyTarget( name, ( PaletteResult ) matched[0].Value );
        }

        if ( matched.Length == 0 )
        {
            return new( null, ExternalCommandError.TargetMissing, replyText.Feedback.Format( ResultTextKey.CommandTargetMissing, argument ) );
        }

        var candidates = matched.Select( target => new ExternalCommandCandidate( target.Id, target.Label ) );

        return new( null, ExternalCommandError.MatchedSeveral, replyText.Feedback.Format( ResultTextKey.CommandTargetAmbiguous, argument ), [.. candidates] );
    }

    private CommandTarget[] PaletteTargets( PaletteKind? scope ) =>
    [
        .. runtime.PaletteSource
            .Results( )
            .Where( row => row.Kind == scope && IsTargetValue( row ) )
            .Select( row => new CommandTarget( TargetId( row ), row.Label, row ) )
    ];

    private CommandTarget[] SessionTargets( )
    {
        var info = runtime.Sessions.Info;
        var recent = info.Recent.IsDefault ? [] : info.Recent;
        var current = recent.FirstOrDefault( session => session.Token == info.ActiveToken );
        var active = new PaletteResult( PaletteKind.Sessions, info.Name, PaletteCommandNames.Session, new CurrentPaletteSession( ) );
        var targets = new List<CommandTarget> { new( current?.Id?.ToString( ) ?? info.ActiveToken ?? info.Name, info.Name, active ) };
        foreach ( var session in recent )
        {
            if ( session.Token == info.ActiveToken )
            {
                continue;
            }

            var row = new PaletteResult( PaletteKind.Sessions, session.Name, PaletteCommandNames.Session, session.Token )
            {
                Availability = session.Missing
                    ? new( RefusalReason.InvalidValue, replyText.SessionActions.Unavailable )
                    : runtime.Sessions.AvailabilityFor( replyText )
            };

            targets.Add( new( session.Id?.ToString( ) ?? session.Token, row.Label, row ) );
        }

        return [.. targets];
    }

    private static PaletteKind? TargetScope( string name, CommandValueKind kind ) => kind switch
    {
        CommandValueKind.Board => PaletteKind.Boards,
        CommandValueKind.Page => PaletteKind.Pages,
        CommandValueKind.Preset => PaletteKind.Presets,
        CommandValueKind.Session => PaletteKind.Sessions,
        _ => PaletteCommands.StepKind( name )
    };

    private static bool IsTargetValue( PaletteResult row ) => row.Kind != PaletteKind.Presets || row.Value is ToolPreset;

    private static string TargetId( PaletteResult row ) => row.Value switch
    {
        BoardId id => id.Value,
        SceneId id => id.Value.ToString( ),
        ToolPreset preset => preset.Id.ToString( ),
        CurrentPaletteSession => row.Label,
        string text => text,
        _ => row.Label
    };

    private ParsedValue ApplyTarget( string name, PaletteResult row )
    {
        if ( !row.Availability.Available )
        {
            var available = row.Kind is PaletteKind.Boards or PaletteKind.Presets
                ? runtime.PaletteSource.RowAvailability( row.Command, row.Value, replyText )
                : row.Availability;

            return new( null, ExternalCommandError.Refused, available.Text ?? replyText.Refusals.Reasons[available.Reason] );
        }

        return (name, row.Value) switch
        {
            (PaletteCommandNames.Session, CurrentPaletteSession ) => new( row.Value ),
            (CommandNames.ChooseStylePreset, ToolPreset preset ) => new( preset.Id ),
            _ => new( row.Value )
        };
    }

    private sealed record ParsedValue( object? Value, ExternalCommandError Error = ExternalCommandError.None, string? Refusal = null,
        ExternalCommandCandidate[]? Candidates = null )
    {
        internal static ParsedValue Empty { get; } = new( Value: null );
    }
}
