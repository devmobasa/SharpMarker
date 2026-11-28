using Avalonia.Controls;
using Avalonia.Controls.Primitives;
using Avalonia.Headless.XUnit;
using Avalonia.VisualTree;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

/// <summary>A number field's last spinner button follows the field's rounded right corners instead of overrunning its border.</summary>
public sealed class SpinnerEdgeTests
{
    [AvaloniaFact]
    public async Task TheLastSpinnerButtonHasRoundedRightCorners( )
    {
        await SettingsWindowTests.With( async ( window, _, _ ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var number = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "defaultThickness" ) );
            var last = number
                .GetVisualDescendants( )
                .OfType<RepeatButton>( )
                .Single( button => button.Name == "PART_DecreaseButton" );

            Assert.True( last.CornerRadius.TopRight > 0 );
            Assert.True( last.CornerRadius.BottomRight > 0 );
            Assert.Equal( 0, last.CornerRadius.TopLeft );
            await Task.CompletedTask;
        } );
    }
}
