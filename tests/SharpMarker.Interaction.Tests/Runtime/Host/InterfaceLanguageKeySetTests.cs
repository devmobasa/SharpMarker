using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.TestSupport;

namespace SharpMarker.Interaction.Tests;

public sealed class InterfaceLanguageKeySetTests
{
    [Fact]
    public void CaptionTablesCoverTheirIdentitySets( )
    {
        var text = PseudoLocale.Text;
        Assert.Equal( Enum.GetValues<StatusBarItem>( ).Order( ), text.Popup.StatusItems.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<PlatformNoticeId>( ).Order( ), text.Platform.Messages.Keys.Order( ) );
        Assert.All( text.Platform.Messages.Values, value => Assert.StartsWith( "[!!", value, StringComparison.Ordinal ) );
        Assert.Equal( Enum.GetValues<WorkerNoticeId>( ).Order( ), text.Workers.Messages.Keys.Order( ) );
        Assert.All( text.Workers.Messages.Values, value => Assert.StartsWith( "[!!", value, StringComparison.Ordinal ) );
        Assert.Equal( Enum.GetValues<SettingsError>( ).Order( ), text.Configuration.Errors.Keys.Order( ) );
        Assert.All( text.Configuration.Errors.Values, value => Assert.StartsWith( "[!!", value, StringComparison.Ordinal ) );
        Assert.Equal( Enum.GetValues<MouseButton>( ).Order( ), text.Hud.Buttons.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<OperationSlot>( ).Order( ), text.Operations.Labels.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<OperationSlot>( ).Order( ), text.Operations.BusyLabels.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<RefusalReason>( ).Order( ), text.Refusals.Reasons.Keys.Order( ) );
        Assert.Equal( new[] { 2, 3 }, text.Tour.Bodies.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<DragTool>( ).Order( ), text.Drag.Tools.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<ArrowStyle>( ).Order( ), text.StyleNotices.ArrowStyles.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<RedactionMode>( ).Order( ), text.StyleNotices.RedactionModes.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<PolygonGeneratorKind>( ).Order( ), text.Domain.PolygonNames.Keys.Order( ) );
        Assert.Equal( Enum.GetValues<ToolbarLayout>( ).Order( ), text.Popup.Layouts.Keys.Order( ) );
        Assert.Equal( new[] { "History", "Tools", "Window" }, text.Popup.Groups.Keys.Order( ) );
        var colors = BoardColors.Presets.Select( item => item.Color )
            .Concat( StickyNotes.Colors.Select( item => item.Color ) )
            .Distinct( )
            .OrderBy( color => color.ToHex( ) );
        Assert.Equal( colors, text.Labels.Colors.Keys.OrderBy( color => color.ToHex( ) ) );
        Assert.Equal( BoardTemplates.Definitions.Select( board => board.Id ).OrderBy( id => id.Value ),
            text.Menus.BoardTemplates.Keys.OrderBy( id => id.Value ) );
        Assert.Equal( UiText.English.Radial.Slices.Select( slice => slice.Command ), text.Radial.Slices.Select( slice => slice.Command ) );
    }

    [Fact]
    public void PropertyAndChoiceKeysKeepTheirCanonicalValuesAndControlIds( )
    {
        var text = PseudoLocale.Text.Domain;
        string[] properties =
        [
            "stroke",
            "width",
            "fill",
            "opacity",
            "rotation",
            "radius",
            "text",
            "fontSize",
            "fontFamily",
            "fontWeight",
            "fontItalic",
            "textHalo",
            "background",
            "strength",
            "redactionMode",
            "redactionArea",
            "arrowStyle",
            "heads",
            "bend",
            "headLength",
            "headAngle",
            "label",
            "sides"
        ];
        string[] kinds = ["stroke", "line", "arrow", "rectangle", "ellipse", "polygon", "callout", "image", "text", "redaction"];
        Assert.Equal( properties.Order( ), text.PropertyLabels.Keys.Order( ) );
        Assert.Equal( kinds.Order( ), text.ShapeNames.Keys.Order( ) );
        Assert.Equal( DomainText.Captions.Choices.Keys.Order( ), text.Choices.Keys.Order( ) );
        foreach ( var (key, choice) in DomainText.Captions.Choices )
        {
            var translated = text.Choices[key];
            Assert.Equal( choice.Value, translated.Value );
            Assert.Equal( choice.ControlId, translated.ControlId );
            Assert.StartsWith( "[!!", translated.Caption, StringComparison.Ordinal );
            if ( translated.ShortCaption is { } shortCaption )
            {
                Assert.StartsWith( "[!!", shortCaption, StringComparison.Ordinal );
            }
        }

        Assert.Equal( "Blur · visual only", text.Choices[("redactionMode", "Blur")].ControlId );
    }

    [Fact]
    public void EveryAreaParticipatesInConstructionTimeTransformation( )
    {
        // Reflection is test-only: adding an area or a simple caption makes this coverage grow automatically.
        var areas = typeof( UiText )
            .GetProperties( System.Reflection.BindingFlags.Public | System.Reflection.BindingFlags.Instance )
            .Where( property => property.PropertyType.Name.EndsWith( "Text", StringComparison.Ordinal ) );
        foreach ( var property in areas )
        {
            var area = property.GetValue( PseudoLocale.Text );
            var english = property.GetValue( UiText.English );
            Assert.NotNull( area );
            Assert.NotNull( english );
            foreach ( var caption in property.PropertyType.GetProperties( ).Where( member => member.PropertyType == typeof( string ) ) )
            {
                var value = Assert.IsType<string>( caption.GetValue( area ) );
                if ( TransformedText.IsPreserved( property.PropertyType, caption.Name ) )
                {
                    Assert.Equal( caption.GetValue( english ), value );

                    continue;
                }

                Assert.StartsWith( "[!!", value, StringComparison.Ordinal );
                Assert.EndsWith( "!!]", value, StringComparison.Ordinal );
            }
        }
    }
}
