namespace SharpMarker.WindowsLauncher;

/// <summary>
/// The installer's arguments: its command words and the installation folder <c>--root</c> names, given once anywhere among the words. Any
/// other option is refused. Parsing calls no Windows API, so it is checked on any host.
/// </summary>
public sealed record WindowsInstallOptions( string[] Command, string? Root )
{
    public const string RootOption = "--root";

    public static WindowsInstallOptions Parse( IReadOnlyList<string> arguments )
    {
        var command = new List<string>( );
        string? root = null;
        for ( var index = 0; index < arguments.Count; index++ )
        {
            switch ( arguments[index] )
            {
                case RootOption:
                    root = Value( arguments, ref index, root );
                    break;
                case var option when option.StartsWith( OptionPrefix, StringComparison.Ordinal ):
                    throw new ArgumentException( $"Unknown option {option}." );
                default:
                    command.Add( arguments[index] );
                    break;
            }
        }

        return new( [.. command], root );
    }

    private static string Value( IReadOnlyList<string> arguments, ref int index, string? given )
    {
        var option = arguments[index];
        if ( given is not null )
        {
            throw new ArgumentException( $"Give {option} once." );
        }

        if ( index + 1 >= arguments.Count || arguments[index + 1].Length == 0 || arguments[index + 1].StartsWith( OptionPrefix, StringComparison.Ordinal ) )
        {
            throw new ArgumentException( $"{option} needs a folder." );
        }

        return arguments[++index];
    }

    private const string OptionPrefix = "--";
}
