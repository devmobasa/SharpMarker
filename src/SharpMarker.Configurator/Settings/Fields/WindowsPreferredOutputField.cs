using System.Text.Json.Nodes;
using Avalonia.Controls;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>
/// The Windows preview's preferred display: the displays the owner reports, each saved by its own target, with the saved choice kept and
/// named while its display is away or known only by a legacy name.
/// </summary>
internal static class WindowsPreferredOutputField
{
    /// <param name="monitors">The owner's display reports, which the list follows as displays come and go.</param>
    internal static FieldParts Create( FieldContext context, EditorText text, MonitorSettingsState monitors )
    {
        var picker = new ComboBox { Width = SettingsTheme.ControlWidth };
        var selected = context.Value?.GetValue<string>( );
        var showing = false;
        var shown = false;
        MonitorDiscovery? snapshot = null;
        List<DisplayChoice> choices = [];

        DisplayChoice ChoiceFor( string? value )
        {
            if ( WindowsDisplayPreference.TryParse( value, out var saved ) )
            {
                return choices.FirstOrDefault( item => string.Equals( saved.TargetId, item.TargetId, StringComparison.OrdinalIgnoreCase ) ) ??
                    new( value, text.WindowsUnavailableDisplay( saved.Label ), CanSave: false );
            }

            if ( value is null )
            {
                return choices[0];
            }

            var name = text.WindowsLegacyDisplay( value );
            if ( snapshot is { Available: true } && !snapshot.Outputs.Any( output => string.Equals( output.Name, value, StringComparison.OrdinalIgnoreCase ) ) )
            {
                name = text.WindowsUnavailableDisplay( name );
            }

            return new( value, name, CanSave: false );
        }

        void Show( MonitorDiscovery? discovery, bool refreshSelection = false )
        {
            if ( shown && !refreshSelection && SameDisplayTopology( snapshot, discovery ) )
            {
                return;
            }

            showing = true;
            try
            {
                shown = true;
                snapshot = discovery;
                choices = [new( null, text.WindowsPrimaryDisplay )];
                if ( discovery is { Available: true } )
                {
                    choices.AddRange( ConnectedDisplayChoices( discovery, text ) );
                }

                var selectedChoice = ChoiceFor( selected );
                if ( !choices.Contains( selectedChoice ) )
                {
                    choices.Add( selectedChoice );
                }

                var items = choices.Select( choice =>
                    new ComboBoxItem { Content = choice.Caption, IsEnabled = choice.CanSave, Tag = choice } ).ToArray( );
                picker.ItemsSource = items;
                picker.SelectedIndex = choices.IndexOf( selectedChoice );
            }
            finally
            {
                showing = false;
            }
        }

        picker.SelectionChanged += ( _, _ ) =>
        {
            if ( !showing && picker.SelectedItem is ComboBoxItem { Tag: DisplayChoice { CanSave: true } choice } )
            {
                selected = choice.Value;
                context.Change( JsonValue.Create( selected ) );
            }
        };
        monitors.ShowPreferredOutput = discovery => Show( discovery );
        Show( monitors.Discovery );

        return new( picker, picker, value =>
        {
            selected = value?.GetValue<string>( );
            Show( monitors.Discovery, refreshSelection: true );
        }, value => ChoiceFor( value?.GetValue<string>( ) ).Caption, Description: text.WindowsPreferredDisplayHelp );
    }

    private static bool SameDisplayTopology( MonitorDiscovery? previous, MonitorDiscovery? current ) =>
        previous?.Available == current?.Available && (previous is null || current is not null && previous.Outputs.SequenceEqual( current.Outputs ));

    private static IEnumerable<DisplayChoice> ConnectedDisplayChoices( MonitorDiscovery discovery, EditorText text )
    {
        var ids = discovery.Outputs.Where( output => output.WindowsIdentity is { Status: WindowsDisplayIdentityStatus.Identified } )
            .ToLookup( output => output.WindowsIdentity!.TargetId, StringComparer.OrdinalIgnoreCase );
        foreach ( var output in discovery.Outputs )
        {
            var label = output.Description ?? output.Name ?? text.WindowsDisplay;
            if ( output.WindowsIdentity is { } identity )
            {
                var alias = output.Name ?? text.WindowsDisplay;
                var bounds = identity.Bounds;
                label = $"{label} ({alias} · {bounds.Width}×{bounds.Height} · {bounds.X}, {bounds.Y})";
                if ( identity is { Status: WindowsDisplayIdentityStatus.Identified, TargetId: { } id } &&
                     WindowsDisplayPreference.IsTargetId( id ) && ids[id].Count( ) == 1 )
                {
                    yield return new( new WindowsDisplayPreference( id, label ).Encode( ), label, id );

                    continue;
                }
            }

            var status = output.WindowsIdentity?.Status ?? WindowsDisplayIdentityStatus.Unavailable;
            if ( status == WindowsDisplayIdentityStatus.Identified )
            {
                status = WindowsDisplayIdentityStatus.Ambiguous;
            }

            yield return new( null, text.WindowsUnselectableDisplay( label, status ), CanSave: false );
        }
    }

    private sealed record DisplayChoice( string? Value, string Caption, string? TargetId = null, bool CanSave = true );
}
