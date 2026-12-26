using Wayscriber.Domain;
using Wayscriber.Domain.Kinds;

namespace Wayscriber.Domain.Tests;

public sealed class DocumentCoordinateValidationTests
{

    [Fact]
    public void ValidatorRefusesCoordinatesOutsideTheSafeEditingRange( )
    {
        var session = Session.Create( );
        var scene = session.Document.Scenes[0] with { Shapes = [DocumentContractTests.Box( ) with { Placement = new( new( 1e38f, 1e38f ), 0.5f ) }] };
        var document = session.Document with { Scenes = [scene] };
        Assert.Contains( DocumentValidator.Validate( document, KindCatalog.Create( ) ), error => error.Code == ValidationCode.NonFinitePlacement );
    }
}
