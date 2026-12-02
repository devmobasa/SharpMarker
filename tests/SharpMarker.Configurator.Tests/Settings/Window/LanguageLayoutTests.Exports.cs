using Avalonia.Headless.XUnit;

namespace SharpMarker.Configurator.Tests;

public sealed partial class LanguageLayoutTests
{
    private List<string>? _exportNames;

    [AvaloniaFact]
    [Trait( "Category", "MacKnownFailure" )]
    public async Task EveryLayoutAuditScenarioExportsUniqueImageNames( )
    {
        _exportNames = [];

        foreach ( var minimum in new[] { false, true } )
        {
            foreach ( var pseudo in new bool?[] { false, true, null } )
            {
                await EverySectionAndSearchRendersWithoutTextOverlap( pseudo, minimum );
                await AboutAndBothPickersFitTheirWindow( pseudo, minimum );
            }

            await ChineseEditorsPromptsAndFooterStatesFitAtBothSizes( minimum );
        }

        await LengthenedSaveAndCloseActionsWrapAtMinimumSize( );
        Assert.NotEmpty( _exportNames );
        var unique = new HashSet<string>( StringComparer.Ordinal );
        foreach ( var name in _exportNames )
        {
            Assert.True( unique.Add( name ), "Duplicate audit export: " + name );
        }
    }
}
