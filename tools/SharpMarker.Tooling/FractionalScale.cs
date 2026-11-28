using System.Numerics;

namespace SharpMarker.Tooling;

public static class FractionalScale
{
    public static long Dimension( long logical, long units )
    {
        var product = new BigInteger( logical ) * units;
        var magnitude = (BigInteger.Abs( product ) + 60) / 120;

        return checked(( long ) (product.Sign < 0 ? -magnitude : magnitude));
    }
}
