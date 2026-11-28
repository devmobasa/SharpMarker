using SharpMarker.Config;
using SharpMarker.Domain;

namespace SharpMarker.Services.Styles;

public sealed partial class StyleLibraryStore
{
    private static void ValidateLabels( ColorPalette palette )
    {
        if ( palette.Labels is not { IsDefaultOrEmpty: false } labels )
        {
            return;
        }

        if ( labels.Length > palette.Colors.Length )
        {
            throw InvalidLabels( );
        }

        foreach ( var label in labels )
        {
            if ( label.Length > StyleLibraryLimits.MaximumLabelLength || label.Any( char.IsControl ) )
            {
                throw InvalidLabels( );
            }
        }
    }

    private static StyleLibraryValidationException InvalidLabels( ) =>
        new( new( DocumentValidationKind.InvalidPalette ), $"Invalid palette labels (maximum {StyleLibraryLimits.MaximumLabelLength} characters)." );
}
