namespace SharpMarker.Rendering.Tests;

internal static class FrameBudget
{
    private const int MaximumRounds = 3;

    /// <summary>The callback creates a fresh scenario and runs its full warm-up and measurement on every call.</summary>
    internal static void AssertFits( Func<FrameBudgetRound> measure, Action<string>? output = null )
    {
        Action<string> write = output ?? TestContext.Current.TestOutputHelper!.WriteLine;
        var reports = new List<string>( );
        for ( var round = 1; round <= MaximumRounds; round++ )
        {
            // Only the returned timing verdict may retry. Correctness assertions escape immediately.
            var result = measure( );
            var report = $"Round {round}: {result.Details}";
            reports.Add( report );
            write( report );
            if ( result.Fits )
            {
                return;
            }
        }

        Assert.Fail( string.Join( Environment.NewLine, reports ) );
    }
}

internal readonly record struct FrameBudgetRound( bool Fits, string Details );
