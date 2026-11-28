using SharpMarker.Config;
using SharpMarker.Interaction.Notices;
using SharpMarker.Interaction.Operations;

namespace SharpMarker.Interaction.Runtime.Host;

internal sealed partial class DecisionBoard
{
    private FontCoverage? _interfaceFontCoverage;

    internal void ReportInterfaceFontCoverage( Func<int, bool> containsGlyph )
    {
        _interfaceFontCoverage ??= new( containsGlyph, null );
        if ( owner.UiText.Language == UiLanguageNames.SimplifiedChinese && _interfaceFontCoverage.Missing is null )
        {
            _interfaceFontCoverage = _interfaceFontCoverage with { Missing = !InterfaceFontNotice.CoversChinese( _interfaceFontCoverage.Probe ) };
        }

        RefreshInterfaceFontCondition( );
    }

    internal void RefreshInterfaceFontCondition( )
    {
        if ( _interfaceFontCoverage?.Missing == true && owner.UiText.Language == UiLanguageNames.SimplifiedChinese )
        {
            ConditionFound( new( DecisionKind.InterfaceFont, UiLanguageNames.SimplifiedChinese,
                new InterfaceFontDecisionNotice( ), DecisionResolution.Settings, ConfiguratorFieldTarget.Language ), null );
        }
        else
        {
            Remove( DecisionKind.InterfaceFont );
        }
    }

    private sealed record FontCoverage( Func<int, bool> Probe, bool? Missing );
}
