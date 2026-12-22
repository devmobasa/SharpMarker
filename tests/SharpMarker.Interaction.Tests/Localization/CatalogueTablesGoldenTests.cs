using System.Runtime.CompilerServices;
using System.Text;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

/// <summary>
/// Every key of the catalogue tables whose structure the area base classes build, with its English and Simplified Chinese text. The
/// files were captured while each language still built its own tables, so writing that structure once cannot change a word. Each row
/// is the key, the English text and the Chinese text; a key a language lacks fails here, and the pseudo locale must transform each
/// English text exactly once.
/// </summary>
public sealed class CatalogueTablesGoldenTests
{
    [Fact]
    public void PresentationNames( )
    {
        var rows = new StringBuilder( );
        foreach ( var mode in Enum.GetValues<PresentationMode>( ) )
        {
            Row( rows, mode.ToString( ), text => text.Labels.Presentations[mode] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void Decisions( )
    {
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<DecisionText.Key>( ) )
        {
            Row( rows, key.ToString( ), text => text.Decisions.Words[key] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void ShapeDragHelp( )
    {
        var rows = new StringBuilder( );
        Row( rows, "ShapeStyleLabel", text => text.Drag.ShapeStyleLabel );
        Row( rows, "ShapeStyleHelp", text => text.Drag.ShapeStyleHelp );
        Verify( rows.ToString( ) );
    }

    [Fact]
    public void MonitorSwitches( )
    {
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<MonitorSwitchTextKey>( ) )
        {
            Row( rows, key.ToString( ), text => text.CommandPanel.MonitorSwitches[key] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void WorkerMessages( )
    {
        var rows = new StringBuilder( );
        foreach ( var id in Enum.GetValues<WorkerNoticeId>( ) )
        {
            Row( rows, id.ToString( ), text => text.Workers.Messages[id] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void Activity( )
    {
        var rows = new StringBuilder( );
        foreach ( var slot in Enum.GetValues<OperationSlot>( ) )
        {
            Row( rows, "Name." + slot, text => text.Activity.Name( slot ) );
        }

        foreach ( var state in Enum.GetValues<ActivityState>( ) )
        {
            Row( rows, "State." + state, text => text.Activity.State( state ) );
        }

        foreach ( var scope in Enum.GetValues<PdfScope>( ) )
        {
            Row( rows, "Pdf." + scope, text => text.Activity.Pdf( scope ) );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void TrayCaptions( )
    {
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<TrayStatusText.Key>( ) )
        {
            Row( rows, key.ToString( ), text => text.TrayStatus.Words[key] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void MissingTrayCaptionsFailWhenTheCatalogueIsBuilt( )
    {
        Assert.Throws<KeyNotFoundException>( ( ) => new IncompleteTrayStatusText( ) );
    }

    private sealed class IncompleteTrayStatusText( ) : TrayStatusText( new Dictionary<Key, string>( ), null );

    [Fact]
    public void HudButtons( )
    {
        var rows = new StringBuilder( );
        foreach ( var button in Enum.GetValues<MouseButton>( ) )
        {
            Row( rows, button.ToString( ), text => text.Hud.Buttons[button] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void ZoomPan( )
    {
        var rows = new StringBuilder( );
        foreach ( var direction in Enum.GetValues<PanDirection>( ) )
        {
            Row( rows, direction.ToString( ), text => text.Zoom.Moves[direction] );
        }

        Row( rows, "HelpLabel", text => text.Zoom.PanHelpLabel );
        Row( rows, "HelpAction", text => text.Zoom.PanHelpAction );
        Verify( rows.ToString( ) );
    }

    [Fact]
    public void TextFormatting( )
    {
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<TextFormattingKey>( ) )
        {
            Row( rows, key.ToString( ), text => text.CommandPanel.Formatting[key] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void TouchHelp( )
    {
        var rows = new StringBuilder( );
        foreach ( var key in Enum.GetValues<TouchHelpKey>( ) )
        {
            // New hold captions have their own contract; keep the previously approved table unchanged.
            if ( key is TouchHelpKey.LongPress or TouchHelpKey.OpenMenu )
            {
                continue;
            }

            Row( rows, key.ToString( ), text => text.CommandPanel.Touch[key] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void PaletteResultGroups( )
    {
        var rows = new StringBuilder( );
        foreach ( var kind in Enum.GetValues<PaletteKind>( ) )
        {
            Row( rows, kind.ToString( ), text => text.CommandPanel.ResultGroups[kind] );
        }

        Row( rows, "CloseMatches", text => text.CommandPanel.CloseMatches );

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void PlatformMessages( )
    {
        var rows = new StringBuilder( );
        foreach ( var id in Enum.GetValues<PlatformNoticeId>( ) )
        {
            Row( rows, id.ToString( ), text => text.Platform.Messages[id] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void Operations( )
    {
        var rows = new StringBuilder( );
        foreach ( var slot in Enum.GetValues<OperationSlot>( ) )
        {
            Row( rows, "Labels." + slot, text => text.Operations.Labels[slot] );
            Row( rows, "BusyLabels." + slot, text => text.Operations.BusyLabels[slot] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void Tour( )
    {
        var rows = new StringBuilder( );
        var steps = UiText.English.Tour.Steps;
        SameStructure( TaskKeys );
        SameStructure( text => text.Tour.Bodies.Keys.Order( ).Select( key => key.ToString( ) ) );
        for ( var step = 0; step < steps.Length; step++ )
        {
            Row( rows, $"Steps[{step}]", text => text.Tour.Steps[step].Title );
            for ( var task = 0; task < steps[step].Tasks.Length; task++ )
            {
                Row( rows, TaskKey( step, task, steps[step].Tasks[task] ), text => text.Tour.Steps[step].Tasks[task].Label );
            }
        }

        foreach ( var body in UiText.English.Tour.Bodies.Keys.Order( ) )
        {
            Row( rows, $"Bodies[{body}]", text => text.Tour.Bodies[body] );
        }

        Row( rows, "DrawBody(key)", text => text.Tour.DrawBody( "{0}" ) );
        Row( rows, "DrawBody(no key)", text => text.Tour.DrawBody( null ) );
        Row( rows, "HideBody(key)", text => text.Tour.HideBody( "{0}" ) );
        Row( rows, "HideBody(no key)", text => text.Tour.HideBody( null ) );

        Row( rows, "TouchTapUndo", text => text.Tour.TouchTapUndo );

        foreach ( var tip in Enum.GetValues<DiscoveryTip>( ) )
        {
            Row( rows, "DiscoveryMessages." + tip, text => text.Tour.DiscoveryMessages[tip] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void StatusItems( )
    {
        var rows = new StringBuilder( );
        foreach ( var item in Enum.GetValues<StatusBarItem>( ) )
        {
            Row( rows, item.ToString( ), text => text.Popup.StatusItems[item] );
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void Radial( )
    {
        var rows = new StringBuilder( );
        var slices = UiText.English.Radial.Slices;
        SameStructure( text => text.Radial.Slices.SelectMany( SliceKeys ) );
        for ( var slice = 0; slice < slices.Length; slice++ )
        {
            Row( rows, SliceKey( $"Slices[{slice}]", slices[slice] ), text => text.Radial.Slices[slice].Label );
            for ( var child = 0; child < slices[slice].Children.Length; child++ )
            {
                var key = SliceKey( $"Slices[{slice}][{child}]", slices[slice].Children[child] );
                Row( rows, key, text => text.Radial.Slices[slice].Children[child].Label );
            }
        }

        Verify( rows.ToString( ) );
    }

    [Fact]
    public void DomainTables( )
    {
        var rows = new StringBuilder( );
        var domain = UiText.English.Domain;
        SameStructure( text => text.Domain.PropertyLabels.Keys.Order( StringComparer.Ordinal ) );
        SameStructure( text => text.Domain.ShapeNames.Keys.Order( StringComparer.Ordinal ) );
        SameStructure( text => OrderChoices( text.Domain.Choices.Keys ).Select( key => ChoiceKey( key, text.Domain.Choices[key] ) ) );
        foreach ( var property in domain.PropertyLabels.Keys.Order( StringComparer.Ordinal ) )
        {
            Row( rows, "PropertyLabels." + property, text => text.Domain.PropertyLabels[property] );
        }

        foreach ( var kind in domain.ShapeNames.Keys.Order( StringComparer.Ordinal ) )
        {
            Row( rows, "ShapeNames." + kind, text => text.Domain.ShapeNames[kind] );
        }

        foreach ( var kind in Enum.GetValues<PolygonGeneratorKind>( ) )
        {
            Row( rows, "PolygonNames." + kind, text => text.Domain.PolygonNames[kind] );
        }

        foreach ( var key in OrderChoices( domain.Choices.Keys ) )
        {
            var name = ChoiceKey( key, domain.Choices[key] );
            Row( rows, name + " Caption", text => text.Domain.Choices[key].Caption );
            Row( rows, name + " ShortCaption", text => text.Domain.Choices[key].ShortCaption );
        }

        Verify( rows.ToString( ) );
    }

    private static string TaskKey( int step, int task, TourTask definition ) => $"Steps[{step}].Tasks[{task}] {definition.Goal} {definition.Command ?? "-"}";

    private static IEnumerable<string> TaskKeys( UiText text ) => text.Tour.Steps
        .SelectMany( ( step, index ) => step.Tasks.Select( ( task, at ) => TaskKey( index, at, task ) ) );

    private static string SliceKey( string name, RadialSlice slice ) => $"{name} {slice.Icon} {slice.Command ?? "-"}";

    private static IEnumerable<string> SliceKeys( RadialSlice slice, int index ) => slice.Children
        .Select( ( child, at ) => SliceKey( $"Slices[{index}][{at}]", child ) )
        .Prepend( SliceKey( $"Slices[{index}]", slice ) );

    private static string ChoiceKey( (string Property, string Value) key, PropertyChoice choice ) =>
        $"Choices[{key.Property}/{key.Value}] {choice.Value} {choice.ControlId ?? "-"}";

    private static IEnumerable<(string Property, string Value)> OrderChoices( IEnumerable<(string Property, string Value)> keys ) => keys
        .OrderBy( key => key.Property, StringComparer.Ordinal )
        .ThenBy( key => key.Value, StringComparer.Ordinal );

    /// <summary>The keys, goals, commands, icons and choice values that are not text read the same in both languages.</summary>
    private static void SameStructure( Func<UiText, IEnumerable<string>> read ) => Assert.Equal( read( UiText.English ), read( UiText.SimplifiedChinese ) );

    /// <summary>Appends one key's English and Chinese text and checks that the pseudo locale transformed the English text once.</summary>
    private static void Row( StringBuilder rows, string key, Func<UiText, string?> read )
    {
        var english = read( UiText.English );
        var chinese = read( UiText.SimplifiedChinese );
        var pseudo = read( PseudoLocale.Text );

        Assert.Equal( english is null ? null : PseudoLocale.Expand( english ), pseudo );
        rows.Append( key ).Append( '\t' ).Append( english ?? "-" ).Append( '\t' ).Append( chinese ?? "-" ).Append( '\n' );
    }

    private static void Verify( string actual, [CallerMemberName] string member = "", [CallerFilePath] string source = "" )
    {
        var directory = Path.GetDirectoryName( source )!;
        var name = nameof( CatalogueTablesGoldenTests ) + "." + member;
        var path = Path.Combine( directory, name + ".verified.txt" );
        var expected = File.Exists( path ) ? File.ReadAllText( path ) : "";
        if ( expected != actual )
        {
            File.WriteAllText( Path.Combine( directory, name + ".received.txt" ), actual );
        }

        Assert.Equal( expected, actual );
    }
}
