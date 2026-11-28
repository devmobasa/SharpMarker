using System.Collections.Immutable;
using CsCheck;
using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;

namespace SharpMarker.Domain.Tests;

public sealed class ArrowHeadDefaultsTests
{

    private static readonly Style S = new( new Rgba( 255, 0, 0 ), 2, null, 1, LineCap.Round, LineJoin.Round );

    [Fact]
    public void P10_ArrowHeadDefault( )
    {
        var a = new ArrowShape { Id = ShapeId.New( ), Placement = default, Style = S };
        Assert.Equal( 32, a.HeadLength );
        Assert.Equal( 28, a.HeadAngle );
    }
}
