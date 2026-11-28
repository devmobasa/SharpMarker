using System.Text.Json.Nodes;
using SharpMarker.Proofs.Demos;

namespace SharpMarker.Proofs.Tests;

public sealed class FontPickerTests
{
    [Theory]
    [InlineData( "No installed fonts were found; using generic font fallbacks.", false )]
    [InlineData( "Font catalogue unavailable; using generic font fallbacks. Forced enumeration failure.", true )]
    [InlineData( "Loading installed fonts…", true )]
    [InlineData( "↑↓ Choose · Tab Monospace · Enter Apply · Esc Cancel", false )]
    public void AFailedLoadingOrFallbackOnlyCatalogueCannotCertifyTheProof( string hint, bool concreteFamily )
    {
        var ui = Catalogue( hint, concreteFamily );

        Assert.Null( FontPicker.CatalogueFamily( ui ) );
    }

    [Fact]
    public void ALoadedCatalogueCertifiesAConcreteFamilyInsteadOfAnInjectedAlias( )
    {
        var ui = Catalogue( "↑↓ Choose · Tab Monospace · Enter Apply · Esc Cancel", true );

        Assert.Equal( "Installed Face", FontPicker.CatalogueFamily( ui ) );
    }

    private static JsonArray Catalogue( string hint, bool concreteFamily )
    {
        var ui = new JsonArray
        {
            new JsonObject { ["Key"] = "fonts:hint", ["Label"] = hint },
            new JsonObject { ["Key"] = "fonts:row", ["Label"] = "Monospace" },
            new JsonObject { ["Key"] = "fonts:row", ["Label"] = "Sans" },
            new JsonObject { ["Key"] = "fonts:row", ["Label"] = "Serif" }
        };

        if ( concreteFamily )
        {
            ui.Add( new JsonObject { ["Key"] = "fonts:row", ["Label"] = "Installed Face" } );
        }

        return ui;
    }
}
