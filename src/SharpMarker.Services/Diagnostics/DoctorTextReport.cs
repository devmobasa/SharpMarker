using System.Text;

namespace SharpMarker.Services.Diagnostics;

/// <summary>
/// The readable report that <c>wayscriber --doctor</c> prints and Copy debug info copies: a heading, then each section's rows as status,
/// label, value and detail in aligned columns, in the words of <c>text</c>. The command line passes its invariant English.
/// </summary>
public static class DoctorTextReport
{
    private const int Indent = 2;

    private const int ColumnGap = 2;

    public static string Format( DoctorReport report, DoctorText text )
    {
        ArgumentNullException.ThrowIfNull( report );
        ArgumentNullException.ThrowIfNull( text );

        var sections = DoctorRows.Build( report, text );
        var statusWidth = text.Statuses.Values.Max( status => status.Length ) + ColumnGap;
        var output = new StringBuilder( );
        output.Append( DoctorSummary.Build( report, text ).Line );
        output.Append( '\n' );
        output.Append( text.Heading );
        output.Append( text.PartSeparator );
        output.Append( text.Generated( DoctorRows.GeneratedTime( report.Generated ) ) );
        output.Append( '\n' );
        foreach ( var section in sections )
        {
            AppendSection( output, section, text, statusWidth );
        }

        return output.ToString( );
    }

    private static void AppendSection( StringBuilder output, DoctorSection section, DoctorText text, int statusWidth )
    {
        output.Append( '\n' );
        output.Append( section.Title );
        output.Append( '\n' );
        var labelWidth = LongestLabel( section ) + ColumnGap;
        foreach ( var row in section.Rows )
        {
            output.Append( ' ', Indent );
            output.Append( text.Statuses[row.Status].PadRight( statusWidth ) );
            output.Append( row.Label.PadRight( labelWidth ) );
            output.Append( row.Value );
            if ( !string.IsNullOrEmpty( row.Detail ) )
            {
                output.Append( text.PartSeparator );
                output.Append( row.Detail );
            }

            output.Append( '\n' );
        }
    }

    private static int LongestLabel( DoctorSection section ) => section
        .Rows.Select( row => row.Label.Length )
        .DefaultIfEmpty( )
        .Max( );
}
