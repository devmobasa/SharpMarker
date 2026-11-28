using Avalonia.Controls;
using Avalonia.Headless.XUnit;
using SharpMarker.Config;

namespace SharpMarker.Configurator.Tests;

public sealed class ArrowSettingsTests
{
    [AvaloniaFact]
    public async Task DrawingArrowControlsSaveAndResetTheFourDefaults( )
    {
        await SettingsWindowTests.With( async ( window, document, paths ) =>
        {
            EditorTests.SelectSection( window, SettingsCatalogNames.Drawing );
            var length = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "arrowHeadLength" ) );
            var angle = AboutWindowTests.Find<NumericUpDown>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "arrowHeadAngle" ) );
            var style = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "arrowStyle" ) );
            var heads = AboutWindowTests.Find<ComboBox>( window, FieldNames.Of( SettingsCatalogNames.Drawing, "arrowHeads" ) );

            Assert.Equal( 1, length.Minimum );
            Assert.Equal( 500, length.Maximum );
            Assert.Equal( 15, angle.Minimum );
            Assert.Equal( 60, angle.Maximum );
            length.Value = 47;
            angle.Value = 39;
            style.SelectedItem = "Curved";
            heads.SelectedItem = "Both";

            Assert.True( await document.SaveAsync( ) );
            var saved = new ConfigurationStore( paths ).Load( );
            Assert.Empty( saved.Issues );
            Assert.Equal( 47, saved.Config.Drawing.ArrowHeadLength );
            Assert.Equal( 39, saved.Config.Drawing.ArrowHeadAngle );
            Assert.Equal( DefaultArrowStyle.Curved, saved.Config.Drawing.ArrowStyle );
            Assert.Equal( DefaultArrowHeads.Both, saved.Config.Drawing.ArrowHeads );

            AboutWindowTests.Click(
                AboutWindowTests.Find<Button>( window, FieldNames.Reset( FieldNames.Of( SettingsCatalogNames.Drawing, "arrowHeadAngle" ) ) ) );

            Assert.Equal( 28, angle.Value );
            Assert.Equal( 47, length.Value );
            Assert.Equal( "Curved", style.SelectedItem );
            Assert.Equal( "Both", heads.SelectedItem );
        } );
    }
}
