namespace SharpMarker.App;

internal static class CliOutput
{
    internal static string WithNextStep( string message, string next ) => $"{message}{Environment.NewLine}{next}";

    internal static int Fail( string message, int exit, TextWriter? errors = null )
    {
        (errors ?? Console.Error).WriteLine( message );

        return exit;
    }
}
