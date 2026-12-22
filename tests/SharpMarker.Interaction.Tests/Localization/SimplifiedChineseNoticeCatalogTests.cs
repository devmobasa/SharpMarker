using System.Collections;
using System.Reflection;
using SharpMarker.Config;

namespace SharpMarker.Interaction.Tests;

public sealed class SimplifiedChineseNoticeCatalogTests
{
    [Theory]
    [InlineData( typeof( EnglishWorkerNoticesText ), typeof( SimplifiedChineseWorkerNoticesText ) )]
    [InlineData( typeof( EnglishRuntimeNoticesText ), typeof( SimplifiedChineseRuntimeNoticesText ) )]
    [InlineData( typeof( EnglishRefusalsText ), typeof( SimplifiedChineseRefusalsText ) )]
    [InlineData( typeof( EnglishStyleNoticesText ), typeof( SimplifiedChineseStyleNoticesText ) )]
    [InlineData( typeof( EnglishChromeNoticesText ), typeof( SimplifiedChineseChromeNoticesText ) )]
    [InlineData( typeof( EnglishSceneNoticesText ), typeof( SimplifiedChineseSceneNoticesText ) )]
    [InlineData( typeof( EnglishAppNoticesText ), typeof( SimplifiedChineseAppNoticesText ) )]
    [InlineData( typeof( EnglishCanvasNoticesText ), typeof( SimplifiedChineseCanvasNoticesText ) )]
    [InlineData( typeof( EnglishToolbarNoticesText ), typeof( SimplifiedChineseToolbarNoticesText ) )]
    [InlineData( typeof( EnglishPlatformNoticesText ), typeof( SimplifiedChinesePlatformNoticesText ) )]
    [InlineData( typeof( EnglishConfigurationNoticesText ), typeof( SimplifiedChineseConfigurationNoticesText ) )]
    [InlineData( typeof( EnglishFeedbackText ), typeof( SimplifiedChineseFeedbackText ) )]
    [InlineData( typeof( EnglishActivityText ), typeof( SimplifiedChineseActivityText ) )]
    [InlineData( typeof( EnglishOperationText ), typeof( SimplifiedChineseOperationText ) )]
    [InlineData( typeof( EnglishSessionsText ), typeof( SimplifiedChineseSessionsText ) )]
    [InlineData( typeof( EnglishSessionActionsText ), typeof( SimplifiedChineseSessionActionsText ) )]
    [InlineData( typeof( EnglishHostNoticesText ), typeof( SimplifiedChineseHostNoticesText ) )]
    [InlineData( typeof( EnglishHostRecoveryText ), typeof( SimplifiedChineseHostRecoveryText ) )]
    [InlineData( typeof( EnglishHostFilesText ), typeof( SimplifiedChineseHostFilesText ) )]
    [InlineData( typeof( EnglishHostProfileText ), typeof( SimplifiedChineseHostProfileText ) )]
    public void EveryNoticeMemberIsTranslatedAndTablesHaveExactlyTheEnglishKeys( Type englishType, Type chineseType )
    {
        var contract = englishType.BaseType!;
        Assert.Equal( contract, chineseType.BaseType );
        var english = Create( englishType );
        var chinese = Create( chineseType );
        foreach ( var property in contract.GetProperties( ) )
        {
            Compare( contract, property.Name, property.GetValue( english ), property.GetValue( chinese ) );
        }

        var methods = contract
            .GetMethods( )
            .Where( method => !method.IsSpecialName && method.DeclaringType != typeof( object ) );
        foreach ( var method in methods )
        {
            foreach ( var arguments in Arguments( method.GetParameters( ) ) )
            {
                Compare( contract, method.Name, method.Invoke( english, arguments ), method.Invoke( chinese, arguments ) );
            }
        }
    }

    private static object Create( Type type )
    {
        var constructor = Assert.Single( type.GetConstructors( ) );
        var arguments = constructor
            .GetParameters( )
            .Select( parameter => parameter.DefaultValue )
            .ToArray( );

        return constructor.Invoke( arguments );
    }

    private static void Compare( Type contract, string member, object? english, object? chinese )
    {
        if ( english is null )
        {
            // OperationText.BusyLabels deliberately has no notice for slots that may run concurrently.
            Assert.Equal( typeof( OperationText ), contract );
            Assert.Equal( nameof( OperationText.BusyLabels ), member );
            Assert.Null( chinese );

            return;
        }

        if ( english is string source )
        {
            CompareCaption( contract, member, source, Assert.IsType<string>( chinese ) );

            return;
        }

        var sourceEntries = Entries( Assert.IsAssignableFrom<IEnumerable>( english ) );
        var targetEntries = Entries( Assert.IsAssignableFrom<IEnumerable>( chinese ) );
        Assert.Equal( sourceEntries.Count, targetEntries.Count );
        foreach ( var (key, value) in sourceEntries )
        {
            Assert.True( targetEntries.TryGetValue( key, out var translated ), $"{contract.Name}.{member}: missing {key}" );
            Compare( contract, member, value, translated );
        }
    }

    private static void CompareCaption( Type contract, string member, string english, string chinese )
    {
        if ( MayStayIdentical( contract, member, english ) )
        {
            Assert.Equal( english, chinese );

            return;
        }

        Assert.False( string.IsNullOrWhiteSpace( chinese ), $"{contract.Name}.{member} is empty" );
        Assert.NotEqual( english, chinese );
    }

    private static bool MayStayIdentical( Type contract, string member, string english )
    {
        // This method joins two messages that have already been formatted. Neither argument is translated again.
        if ( contract == typeof( AppNoticesText ) && member == nameof( AppNoticesText.NoticeAndWarning ) )
        {
            return true;
        }

        // No error and no undo chord produce no caption, rather than a translated empty message.
        if ( english.Length == 0 )
        {
            return (contract == typeof( ConfigurationNoticesText ) && member == nameof( ConfigurationNoticesText.Error )) ||
                   (contract == typeof( CanvasNoticesText ) && member == nameof( CanvasNoticesText.UndoSuffix ));
        }

        // Every other area has an empty identical-value allow-list.
        return false;
    }

    private static Dictionary<object, object?> Entries( IEnumerable entries )
    {
        var result = new Dictionary<object, object?>( );
        foreach ( var entry in entries )
        {
            var type = entry.GetType( );
            var key = type.GetProperty( LocalNames.KeyProperty )!.GetValue( entry );
            Assert.NotNull( key );
            result.Add( key, type.GetProperty( LocalNames.ValueProperty )!.GetValue( entry ) );
        }

        return result;
    }

    private static IEnumerable<object?[]> Arguments( ParameterInfo[] parameters )
    {
        var arguments = new List<object?[]> { Array.Empty<object?>( ) };
        foreach ( var parameter in parameters )
        {
            var next = new List<object?[]>( );
            foreach ( var prior in arguments )
            {
                foreach ( var sample in Samples( parameter.ParameterType ) )
                {
                    next.Add( [.. prior, sample] );
                }
            }

            arguments = next;
        }

        return arguments;
    }

    private static object?[] Samples( Type type )
    {
        var underlying = Nullable.GetUnderlyingType( type );
        if ( underlying is not null )
        {
            return [null, .. Samples( underlying )];
        }

        if ( type.IsEnum )
        {
            return Enum.GetValues( type )
                .Cast<object?>( )
                .ToArray( );
        }

        if ( type == typeof( ConfigIssue ) )
        {
            return Enum.GetValues<SettingsError>( )
                .Select( error => ( object? ) new ConfigIssue( LocalNames.PreservedArgument, error, LocalNames.PreservedArgument ) )
                .ToArray( );
        }

        if ( type == typeof( DateTimeOffset ) )
        {
            return [DateTimeOffset.UnixEpoch];
        }

        if ( type == typeof( SessionFileSummary ) )
        {
            return
            [
                new SessionFileSummary( LocalNames.PreservedArgument, null, null ),
                new SessionFileSummary( LocalNames.PreservedArgument, null, 2048 ) { State = SavedFileState.BackupOnly, RootMissing = true, MissingImages = 1 },
                new SessionFileSummary( LocalNames.PreservedArgument, 512, 2048 ) { State = SavedFileState.BackupOnly, Reason = LocalNames.PreservedArgument },
                new SessionFileSummary( LocalNames.PreservedArgument, 512, null ) { State = SavedFileState.Unreadable, Reason = LocalNames.PreservedArgument },
                new SessionFileSummary( LocalNames.PreservedArgument, 3 * 1024 * 1024, null )
                {
                    State = SavedFileState.Saved,
                    Boards = 1,
                    Pages = 2,
                    Shapes = 3,
                    History = true,
                    MissingImages = 2
                }
            ];
        }

        return PrimitiveSamples( type );
    }

    private static object?[] PrimitiveSamples( Type type ) => Type.GetTypeCode( type ) switch
    {
        TypeCode.String => [LocalNames.PreservedArgument, ""],
        TypeCode.Boolean => [false, true],
        TypeCode.Int32 => [0, 1, 2],
        TypeCode.UInt32 => [0u, 1u, 2u],
        TypeCode.Int64 => [0L, 1L, 2L],
        TypeCode.Single => [1f, 1.25f],
        _ => throw new InvalidOperationException( $"Add explicit catalogue samples for {type.FullName}." )
    };

    private static class LocalNames
    {
        internal const string PreservedArgument = "/tmp/原稿 Page 2 Ctrl+Shift+T.png";

        internal const string KeyProperty = "Key";

        internal const string ValueProperty = "Value";
    }
}
