namespace SharpMarker.Architecture.Tests;

internal sealed record WorkflowStep( string Name, string Uses, string If, string Path, string Key, string[] Lines, string FullText );

/// <summary>Parses jobs, matrix shard lists and step blocks from <c>.github/workflows/validate.yml</c>.</summary>
internal static class ValidateWorkflowParser
{
    internal static Dictionary<string, string[]> ParseJobs( string[] workflowLines )
    {
        var jobsStart = Array.IndexOf( workflowLines, LocalNames.JobsHeader );
        Assert.True( jobsStart >= 0, "validate.yml has no top-level jobs section." );

        var jobs = new Dictionary<string, string[]>( StringComparer.Ordinal );
        string? currentJob = null;
        var currentLines = new List<string>( );

        for ( var index = jobsStart + 1; index < workflowLines.Length; index++ )
        {
            var line = workflowLines[index];
            if ( TryReadJobName( line, out var jobName ) )
            {
                FlushJob( jobs, currentJob, currentLines );
                currentJob = jobName;
                currentLines = [];
            }
            else if ( currentJob is not null )
            {
                if ( line.Length > 0 && !char.IsWhiteSpace( line[0] ) && line[0] != '#' )
                {
                    FlushJob( jobs, currentJob, currentLines );
                    currentJob = null;
                    break;
                }

                currentLines.Add( line );
            }
        }

        FlushJob( jobs, currentJob, currentLines );

        return jobs;
    }

    internal static string[] ParseMatrixShards( string[] jobLines )
    {
        var inMatrix = false;
        var readingBlockList = false;
        var entries = new List<string>( );

        foreach ( var raw in jobLines )
        {
            if ( raw.StartsWith( LocalNames.StepsPrefix, StringComparison.Ordinal ) )
            {
                break;
            }

            var trimmed = StripComment( raw ).Trim( );
            if ( trimmed.Length == 0 )
            {
                continue;
            }

            if ( trimmed == LocalNames.MatrixHeader )
            {
                inMatrix = true;
                continue;
            }

            if ( !inMatrix )
            {
                continue;
            }

            if ( trimmed.StartsWith( LocalNames.ShardField, StringComparison.Ordinal ) )
            {
                var remainder = trimmed[LocalNames.ShardField.Length..].Trim( );
                if ( remainder.StartsWith( '[' ) && remainder.EndsWith( ']' ) )
                {
                    var items = remainder[1..^1]
                        .Split( ',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries )
                        .Select( ValidateWorkflowCoverageTests.Unquote );

                    entries.AddRange( items );

                    return entries.ToArray( );
                }

                readingBlockList = remainder.Length == 0;
            }
            else if ( readingBlockList && trimmed.StartsWith( "- ", StringComparison.Ordinal ) )
            {
                entries.Add( ValidateWorkflowCoverageTests.Unquote( trimmed[2..] ) );
            }
            else if ( readingBlockList )
            {
                break;
            }
        }

        return entries.ToArray( );
    }

    internal static WorkflowStep[] ParseSteps( string[] jobLines )
    {
        var stepsIndex = Array.FindIndex( jobLines, line => line.StartsWith( LocalNames.StepsPrefix, StringComparison.Ordinal ) );
        if ( stepsIndex < 0 )
        {
            return [];
        }

        var steps = new List<WorkflowStep>( );
        List<string>? current = null;

        for ( var index = stepsIndex + 1; index < jobLines.Length; index++ )
        {
            var line = jobLines[index];
            if ( line.StartsWith( LocalNames.StepItemPrefix, StringComparison.Ordinal ) )
            {
                FlushStep( steps, current );
                current = [line];
            }
            else if ( current is not null )
            {
                current.Add( line );
            }
        }

        FlushStep( steps, current );

        return steps.ToArray( );
    }

    internal static bool IsDisabledCondition( string condition )
    {
        var normalized = condition.Trim( );
        if ( normalized.StartsWith( "${{", StringComparison.Ordinal ) && normalized.EndsWith( "}}", StringComparison.Ordinal ) )
        {
            normalized = normalized[3..^2].Trim( );
        }

        return string.Equals( normalized, LocalNames.FalseLiteral, StringComparison.OrdinalIgnoreCase );
    }

    internal static string StripComment( string line )
    {
        var commentIndex = line.IndexOf( " #", StringComparison.Ordinal );

        return commentIndex >= 0 ? line[..commentIndex] : line;
    }

    private static bool TryReadJobName( string line, out string jobName )
    {
        var cleaned = StripComment( line ).TrimEnd( );
        if ( cleaned.StartsWith( "  ", StringComparison.Ordinal ) &&
             cleaned.Length > 3 &&
             !char.IsWhiteSpace( cleaned[2] ) &&
             cleaned[2] != '#' &&
             cleaned.EndsWith( ':' ) )
        {
            jobName = cleaned[2..^1].TrimEnd( );

            return true;
        }

        jobName = string.Empty;

        return false;
    }

    private static void FlushJob( Dictionary<string, string[]> jobs, string? jobName, List<string> lines )
    {
        if ( jobName is not null )
        {
            jobs[jobName] = lines.ToArray( );
        }
    }

    private static void FlushStep( List<WorkflowStep> steps, List<string>? lines )
    {
        if ( lines is null )
        {
            return;
        }

        var name = string.Empty;
        var uses = string.Empty;
        var condition = string.Empty;
        var path = string.Empty;
        var key = string.Empty;

        for ( var index = 0; index < lines.Count; index++ )
        {
            var raw = lines[index];
            var trimmed = StripComment( raw ).Trim( );
            if ( trimmed.StartsWith( "- ", StringComparison.Ordinal ) )
            {
                trimmed = trimmed[2..].TrimStart( );
            }

            if ( name.Length == 0 && TryReadScalar( trimmed, LocalNames.NameField, out var parsedName ) )
            {
                name = parsedName;
            }
            else if ( uses.Length == 0 && TryReadScalar( trimmed, LocalNames.UsesField, out var parsedUses ) )
            {
                uses = parsedUses;
            }
            else if ( condition.Length == 0 && TryReadScalar( trimmed, LocalNames.IfField, out var parsedIf ) )
            {
                condition = parsedIf;
            }
            else if ( path.Length == 0 && TryReadScalar( trimmed, LocalNames.PathField, out var parsedPath ) )
            {
                path = IsBlockScalar( parsedPath ) ? ReadBlockLines( lines, ref index, LeadingSpaces( raw ) ) : parsedPath;
            }
            else if ( key.Length == 0 && TryReadScalar( trimmed, LocalNames.KeyField, out var parsedKey ) )
            {
                key = parsedKey;
            }
        }

        var array = lines.ToArray( );
        steps.Add( new WorkflowStep( name, uses, condition, path, key, array, string.Join( '\n', array ) ) );
    }

    private static bool IsBlockScalar( string value ) => value.Length == 0 || value.StartsWith( '|' ) || value.StartsWith( '>' );

    private static string ReadBlockLines( List<string> lines, ref int index, int headerIndent )
    {
        var block = new List<string>( );
        while ( index + 1 < lines.Count )
        {
            var next = lines[index + 1];
            if ( string.IsNullOrWhiteSpace( next ) )
            {
                index++;
                continue;
            }

            if ( LeadingSpaces( next ) <= headerIndent )
            {
                break;
            }

            block.Add( next.Trim( ) );
            index++;
        }

        return string.Join( '\n', block );
    }

    private static int LeadingSpaces( string line )
    {
        var count = 0;
        while ( count < line.Length && line[count] == ' ' )
        {
            count++;
        }

        return count;
    }

    private static bool TryReadScalar( string trimmed, string field, out string value )
    {
        if ( trimmed.StartsWith( field, StringComparison.Ordinal ) )
        {
            value = ValidateWorkflowCoverageTests.Unquote( trimmed[field.Length..] );

            return true;
        }

        value = string.Empty;

        return false;
    }

    private static class LocalNames
    {
        public const string FalseLiteral = "false";

        public const string IfField = "if:";

        public const string JobsHeader = "jobs:";

        public const string KeyField = "key:";

        public const string MatrixHeader = "matrix:";

        public const string NameField = "name:";

        public const string PathField = "path:";

        public const string ShardField = "shard:";

        public const string StepItemPrefix = "      - ";

        public const string StepsPrefix = "    steps:";

        public const string UsesField = "uses:";
    }
}
