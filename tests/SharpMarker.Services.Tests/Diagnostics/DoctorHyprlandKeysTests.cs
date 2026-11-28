using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Shortcuts;

namespace SharpMarker.Services.Tests;

/// <summary>The report's "Keys Hyprland takes first" section: what the binds and the effective configuration give, and how it reads.</summary>
public sealed class DoctorHyprlandKeysTests
{
    private static readonly EnglishDoctorText Text = new( );

    [Fact]
    public void TakenShortcutsCarryTheCommandTheChordAndTheBindAndMarkYourOwnBinds( )
    {
        HyprlandBind[] binds =
        [
            new( ) { Key = "F1", Dispatcher = "exec", Arg = "kitty" },
            new( ) { Key = "F11", Dispatcher = "exec", Arg = "wayscriber --toggle", HasDescription = true, Description = "Overlay" },
            new( ) { Key = "F2", Dispatcher = "exec", Arg = "foot", NonConsuming = true }
        ];

        var keys = HyprlandKeysProbe.From( new( HyprlandBindsStatus.Read, [.. binds] ), new AppConfig( ) );

        Assert.Equal( DoctorHyprlandState.Read, keys.State );
        Assert.Equal( [new( "present.toggle-help", "F1", "exec kitty", false ), new DoctorTakenKey( "app.open-configurator", "F11", "Overlay", true )],
            keys.Keys );
    }

    [Fact]
    public void ARebindingInTheEffectiveConfigurationMovesTheConflict( )
    {
        var help = ImmutableDictionary<CommandId, ImmutableArray<string>>.Empty.Add( new( CommandIds.PresentToggleHelp ), ["F2"] );
        var config = new AppConfig( ) with { Keybindings = help };

        var keys = HyprlandKeysProbe.From( new( HyprlandBindsStatus.Read, [new( ) { Key = "F1", Dispatcher = "exec", Arg = "kitty" }] ), config );

        Assert.Empty( keys.Keys );
        Assert.Equal( [new DoctorRow( "Overlay shortcuts", "Hyprland takes none of the overlay's shortcuts first.", DoctorStatus.Ok )], Rows( keys ) );
    }

    [Fact]
    public void OutsideHyprlandTheSectionIsInformationAndAnUnreadableSocketIsAWarning( )
    {
        var outside = HyprlandKeysProbe.From( HyprlandBindsReading.NotHyprland, new AppConfig( ) );
        var unreadable = HyprlandKeysProbe.From( HyprlandBindsReading.Unavailable( "timed out" ), new AppConfig( ) );

        Assert.Equal( [new DoctorRow( "Hyprland", "not Hyprland", DoctorStatus.Info )], Rows( outside ) );
        Assert.Equal( [new DoctorRow( "Hyprland", "failed: timed out", DoctorStatus.Warning )], Rows( unreadable ) );
    }

    [Fact]
    public void OnlyBindsThatAreNotYoursAreWorthALook( )
    {
        var rows = Rows( DoctorSamples
            .Report( )
            .HyprlandKeys );

        Assert.Equal(
        [
            new DoctorRow( "Help", "F1", DoctorStatus.Warning, "exec kitty" ) { Fix = DoctorFix.Keybindings },
            new DoctorRow( "Copy text from screen", "Ctrl+Shift+X", DoctorStatus.Info, "Wayscriber: copy text · runs Wayscriber" )
        ], rows );
    }

    [Fact]
    public void ChineseShowsTheChineseCommandLabels( )
    {
        var section = DoctorRows
            .Build( DoctorSamples.Report( ), new SimplifiedChineseDoctorText( ) )
            .Single( section => section.Id == DoctorSectionId.HyprlandKeys );

        Assert.Equal( "Hyprland 先占用的按键", section.Title );
        Assert.Equal( ["帮助", "复制屏幕文字"], section.Rows.Select( row => row.Label ) );
        Assert.Equal( "Wayscriber: copy text · 运行 Wayscriber", section.Rows[1].Detail );
    }

    private static DoctorRow[] Rows( DoctorHyprlandKeys keys ) =>
    [
        .. DoctorRows
            .Build( DoctorSamples.Report( ) with { HyprlandKeys = keys }, Text )
            .Single( section => section.Id == DoctorSectionId.HyprlandKeys )
            .Rows
    ];
}
