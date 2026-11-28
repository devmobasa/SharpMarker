using Avalonia.Automation;
using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless;
using Avalonia.Headless.XUnit;
using Avalonia.Input;
using Avalonia.VisualTree;
using SharpMarker.Config;
using SharpMarker.Services.Shortcuts;
using static SharpMarker.Configurator.Tests.HyprlandTestBinds;
using static SharpMarker.Configurator.Tests.KeybindingEditorHyprlandTests;
using static SharpMarker.Configurator.Tests.KeybindingEditorTests;

namespace SharpMarker.Configurator.Tests;

/// <summary>The Keybindings page inside Hyprland, with a stand-in bind source: the filter, the badges, the recording warning and finding.</summary>
public sealed partial class KeybindingsPageTests
{
    private static readonly string TakenFilter = KeybindingNames.Filter( KeybindingFilter.TakenByHyprland );

    private static string Badge( CommandId id ) => KeybindingNames.Of( KeybindingNames.Hyprland, id );

    private static string BadgeText( Host host, CommandId id ) => host
        .Find<Border>( Badge( id ) )
        .GetVisualDescendants( )
        .OfType<TextBlock>( )
        .Single( ).Text!;

    [AvaloniaTheory]
    [InlineData( false )]
    [InlineData( true )]
    public async Task OutsideHyprlandNothingNewShows( bool withSource )
    {
        var source = withSource ? Source( HyprlandBindsReading.NotHyprland ) : null;
        await Run( async host =>
        {
            Assert.False( host.Shows( TakenFilter ) );
            Assert.False( host.Shows( KeybindingNames.HyprlandRefresh ) );
            Assert.False( host.Shows( KeybindingNames.HyprlandStatus ) );
            Assert.False( host.Shows( Badge( ContextMenuCommand ) ) );
            Assert.False( host.Shows( Badge( Passthrough ) ) );

            host.Click( KeybindingNames.Find );
            host.Press( Key.F10, RawInputModifiers.Shift, PhysicalKey.F10 );
            Assert.False( host.Shows( KeybindingNames.HyprlandFind ) );
            await Task.CompletedTask;
        }, hyprland: source );
    }

    [AvaloniaFact]
    public async Task TakenShortcutsGetAFilterWithACountAndABadgeNamingTheBind( )
    {
        await Run( async host =>
        {
            var filter = host.Find<ToggleButton>( TakenFilter );
            Assert.True( filter.IsEffectivelyVisible );
            Assert.Equal( "Taken by Hyprland, 2", AutomationProperties.GetName( filter ) );
            Assert.True( host.Shows( KeybindingNames.HyprlandRefresh ) );
            Assert.False( host.Shows( KeybindingNames.HyprlandStatus ) );

            Assert.Equal( "Hyprland: Copy current passage", BadgeText( host, ContextMenuCommand ) );
            Assert.Equal( "Hyprland takes Shift+F10 first for Copy current passage; the overlay never receives it.\nHyprland runs: __lua 120",
                ToolTip.GetTip( host.Find<Border>( Badge( ContextMenuCommand ) ) ) );
            Assert.Equal( "Hyprland takes Shift+F10 first for Copy current passage; the overlay never receives it.",
                AutomationProperties.GetName( host.Find<Border>( Badge( ContextMenuCommand ) ) ) );
            Assert.Equal( "Hyprland: Toggle Wayscriber passthrough", BadgeText( host, Passthrough ) );
            Assert.Equal( "Hyprland runs Wayscriber for F6: Toggle Wayscriber passthrough. This binding is yours, not a conflict.",
                AutomationProperties.GetName( host.Find<Border>( Badge( Passthrough ) ) ) );

            host.Click( TakenFilter );

            Assert.Equal( [Row( ContextMenuCommand ), Row( DeletePage )], host.VisibleRows( ) );
            await Task.CompletedTask;
        }, hyprland: Source( Reading( [.. All] ) ) );
    }

    [AvaloniaFact]
    public async Task ABindWithoutADescriptionIsNamedByItsDispatcher( )
    {
        await Run( async host =>
        {
            Assert.Equal( "Hyprland: killactive", BadgeText( host, Pen ) );
            Assert.Equal( "Hyprland takes Ctrl+Alt+K first for killactive; the overlay never receives it.",
                ToolTip.GetTip( host.Find<Border>( Badge( Pen ) ) ) );
            await Task.CompletedTask;
        }, With( (Pen, ["F", "Ctrl+Alt+K"]) ), Source( Reading( CtrlAltK ) ) );
    }

    [AvaloniaFact]
    public async Task RecordingAChordHyprlandTakesWarnsAndKeepAnywayKeepsIt( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.K, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.K );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.HyprlandWarning, CommandIds.ToolPen ) ) );
            Assert.Contains( host.Window.GetVisualDescendants( ).OfType<TextBlock>( ),
                block => block.Text == "Hyprland uses Ctrl+Alt+K for killactive; the overlay never receives it." );
            Assert.Equal( ["<default>"], host.Chords( Pen ) );
            Assert.Equal( KeybindingNames.Of( KeybindingNames.HyprlandKeep, CommandIds.ToolPen ), FocusedName( host ) );

            host.Click( KeybindingNames.Of( KeybindingNames.HyprlandKeep, CommandIds.ToolPen ) );

            Assert.Equal( ["F", "Ctrl+Alt+K"], host.Chords( Pen ) );
            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.HyprlandWarning, CommandIds.ToolPen ) ) );
            Assert.True( host.Shows( Badge( Pen ) ) );
            Assert.Equal( "Taken by Hyprland, 1", AutomationProperties.GetName( host.Find<ToggleButton>( TakenFilter ) ) );
            await Task.CompletedTask;
        }, hyprland: Source( Reading( CtrlAltK ) ) );
    }

    [AvaloniaFact]
    public async Task CancelOrEscapeLeavesTheShortcutsAsTheyWere( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.K, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.K );
            host.Click( KeybindingNames.Of( KeybindingNames.HyprlandCancel, CommandIds.ToolPen ) );

            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.HyprlandWarning, CommandIds.ToolPen ) ) );
            Assert.Equal( ["<default>"], host.Chords( Pen ) );

            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.K, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.K );
            host.Press( Key.Escape, RawInputModifiers.None, PhysicalKey.Escape );

            Assert.False( host.Shows( KeybindingNames.Of( KeybindingNames.HyprlandWarning, CommandIds.ToolPen ) ) );
            Assert.Equal( ["<default>"], host.Chords( Pen ) );
            Assert.Equal( 0, host.Changes );
            await Task.CompletedTask;
        }, hyprland: Source( Reading( CtrlAltK ) ) );
    }

    [AvaloniaFact]
    public async Task KeepingAChordAnotherCommandHoldsStillAsksAboutThatConflict( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.Add, CommandIds.ToolPen ) );
            host.Press( Key.Delete, RawInputModifiers.Control | RawInputModifiers.Alt, PhysicalKey.Delete );
            host.Click( KeybindingNames.Of( KeybindingNames.HyprlandKeep, CommandIds.ToolPen ) );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.ConflictPanel, CommandIds.ToolPen ) ) );
            Assert.Equal( ["<default>"], host.Chords( Pen ) );
            await Task.CompletedTask;
        }, hyprland: Source( Reading( CtrlAltDelete ) ) );
    }

    [AvaloniaFact]
    public async Task TypedChordsHyprlandTakesWarnToo( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Of( KeybindingNames.EditText, CommandIds.ToolPen ) );
            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Of( KeybindingNames.TextEditor, CommandIds.ToolPen ) ), "F, ctrl+alt+k" );
            host.Click( KeybindingNames.Of( KeybindingNames.TextApply, CommandIds.ToolPen ) );

            Assert.True( host.Shows( KeybindingNames.Of( KeybindingNames.HyprlandWarning, CommandIds.ToolPen ) ) );
            Assert.Equal( ["<default>"], host.Chords( Pen ) );

            host.Click( KeybindingNames.Of( KeybindingNames.HyprlandKeep, CommandIds.ToolPen ) );

            Assert.Equal( ["F", "Ctrl+Alt+K"], host.Chords( Pen ) );
            await Task.CompletedTask;
        }, hyprland: Source( Reading( CtrlAltK ) ) );
    }

    [AvaloniaFact]
    public async Task FindingAShortcutHyprlandTakesShowsWhatHyprlandDoesAboveTheCommands( )
    {
        await Run( async host =>
        {
            host.Click( KeybindingNames.Find );
            host.Press( Key.F10, RawInputModifiers.Shift, PhysicalKey.F10 );

            Assert.True( host.Shows( KeybindingNames.HyprlandFind ) );
            var lines = FindLines( host );
            Assert.Equal( "Hyprland: Copy current passage", lines[0] );
            Assert.Equal( "Hyprland runs this when you press Shift+F10; the overlay commands below never receive it.", lines[1] );
            Assert.Equal( "Hyprland runs: __lua 120", lines[2] );
            Assert.Equal( [Row( ContextMenuCommand )], host.VisibleRows( ) );

            host.Click( KeybindingNames.FindClear );
            Assert.False( host.Shows( KeybindingNames.HyprlandFind ) );

            SettingsWindowTests.Type( host.Find<TextBox>( KeybindingNames.Search ), "f6" );
            Assert.Equal( "Hyprland runs Wayscriber when you press F6; this binding is yours.", FindLines( host )[1] );
            await Task.CompletedTask;
        }, hyprland: Source( Reading( [.. All] ) ) );
    }

    [AvaloniaFact]
    public async Task RefreshReadsTheBindsAgainAndAnUnreadableAnswerSaysSo( )
    {
        var readings = new Queue<HyprlandBindsReading>( [Reading( [.. All] ), Reading( ), HyprlandBindsReading.Unavailable( "timeout" )] );
        var source = new HyprlandKeySource( _ => Task.FromResult( readings.Dequeue( ) ) );
        await Run( async host =>
        {
            Assert.True( host.Shows( Badge( ContextMenuCommand ) ) );

            host.Click( KeybindingNames.HyprlandRefresh );

            Assert.False( host.Shows( Badge( ContextMenuCommand ) ) );
            Assert.False( host.Shows( TakenFilter ) );
            Assert.True( host.Shows( KeybindingNames.HyprlandRefresh ) );
            Assert.False( host.Shows( KeybindingNames.HyprlandStatus ) );

            host.Click( KeybindingNames.HyprlandRefresh );

            Assert.True( host.Shows( KeybindingNames.HyprlandStatus ) );
            Assert.Equal( "Hyprland's binds could not be read.", host.Find<TextBlock>( KeybindingNames.HyprlandStatus ).Text );
            await Task.CompletedTask;
        }, hyprland: source );
    }

    [AvaloniaFact]
    public async Task TheChosenFilterStaysUntilLeftOnceNothingIsTaken( )
    {
        await Run( async host =>
        {
            host.Click( TakenFilter );
            host.Click( KeybindingNames.Of( KeybindingNames.RemoveChip, CommandIds.ToolPen, 1 ) );

            Assert.True( host.Shows( TakenFilter ) );
            Assert.Equal( "Hyprland takes none of the overlay's shortcuts first.", host.Find<TextBlock>( KeybindingNames.SearchEmpty ).Text );

            host.Click( KeybindingNames.Filter( KeybindingFilter.All ) );

            Assert.False( host.Shows( TakenFilter ) );
            await Task.CompletedTask;
        }, With( (Pen, ["F", "Ctrl+Alt+K"]) ), Source( Reading( CtrlAltK ) ) );
    }

    private static string[] FindLines( Host host ) =>
    [
        .. host
            .Find<Border>( KeybindingNames.HyprlandFind )
            .GetVisualDescendants( )
            .OfType<TextBlock>( )
            .Select( block => block.Text! )
    ];

    private static string? FocusedName( Host host ) => (host.Window.FocusManager!.GetFocusedElement( ) as Control)?.Name;
}
