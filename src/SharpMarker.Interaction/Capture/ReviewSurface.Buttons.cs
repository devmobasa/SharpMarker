using SharpMarker.Domain;

namespace SharpMarker.Interaction.Capture;

/// <summary>Where the review's buttons stand and which of them a point is on, act or are the default.</summary>
internal sealed partial class ReviewSurface
{
    private Rect2 ButtonBounds( int index )
    {
        if ( image.Region is not null )
        {
            var column = index < RegionControls.SecondRow ? index : index - RegionControls.SecondRow;
            var columns = index < RegionControls.SecondRow ? RegionControls.SecondRow : ButtonNames.Length - RegionControls.SecondRow;
            var cell = MathF.Min( index < RegionControls.SecondRow ? 96 : 180, app.Size.Width / columns - 8 );
            var x = (app.Size.Width - cell * columns - (columns - 1) * 8) / 2 + column * (cell + 8);
            var y = MathF.Min( app.Size.Height - 94, Fit.Bottom + 6 ) + (index < RegionControls.SecondRow ? 0 : 34);

            return new( x, y, x + cell, y + 28 );
        }

        var width = MathF.Min( 96, app.Size.Width / 4 - 8 );
        var left = (app.Size.Width - width * 4 - 24) / 2 + index * (width + 8);
        var top = MathF.Min( app.Size.Height - 28, Fit.Bottom + 6 );

        return new( left, top, left + width, top + 28 );
    }

    private int? ButtonAt( Point2 point )
    {
        for ( var index = 0; index < ButtonNames.Length; index++ )
        {
            if ( ButtonBounds( index ).Contains( point ) )
            {
                return index;
            }
        }

        return null;
    }

    private bool IsDefault( int index ) => index == (image.Region is null ? ExportControls.Copy : RegionControls.Both);

    private static class ExportControls
    {
        internal const int Reset = 0;

        internal const int Copy = 1;

        internal const int Close = 3;
    }
}
