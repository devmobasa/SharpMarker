using System.Collections.Immutable;

namespace SharpMarker.Services.Diagnostics;

public enum DoctorFix
{
    None,
    Keybindings,
    Background
}

public sealed record DoctorIssue( DoctorSectionId Section, int Row, string Label, DoctorFix Fix );

/// <summary>The same attention count and destinations for the text report and Settings banner.</summary>
public sealed record DoctorSummary( string Line, ImmutableArray<DoctorIssue> Issues )
{
    public static DoctorSummary Build( DoctorReport report, DoctorText text )
    {
        var issues = ImmutableArray.CreateBuilder<DoctorIssue>( );
        foreach ( var section in DoctorRows.Build( report, text ) )
        {
            for ( var index = 0; index < section.Rows.Length; index++ )
            {
                var row = section.Rows[index];
                if ( row.Status is DoctorStatus.Warning or DoctorStatus.Missing )
                {
                    issues.Add( new( section.Id, index, row.Label, row.Fix ) );
                }
            }
        }

        return new( text.HealthSummary( issues.Count ), issues.ToImmutable( ) );
    }
}
