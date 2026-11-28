using System.Reflection;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Services.Integration;
using SharpMarker.Services.Persistence;
using RecordingFacts = SharpMarker.Interaction.Runtime.Core.RecordingFacts;
using TokenNames = SharpMarker.Config.TokenNames;

namespace SharpMarker.Architecture.Tests;

public sealed partial class SimplifiedChineseGlossaryTests
{
    // Samples describe a fixed local wall time: catalogue output must not depend on the runner's time zone.
    private static DateTimeOffset SampleLocalDate => new( new DateTime( 1970, 1, 2, 12, 0, 0, DateTimeKind.Local ) );

    public static IEnumerable<object[]> EnglishAreas( )
    {
        foreach ( var assemblyName in LocalNames.Assemblies )
        {
            var areas = Assembly.Load( assemblyName )
                .GetTypes( )
                .Where( type => IsTextArea( type, LocalNames.EnglishPrefix ) );
            foreach ( var area in areas )
            {
                yield return [assemblyName, area.FullName!];
            }
        }
    }

    [Theory]
    [MemberData( nameof( EnglishAreas ) )]
    public void EnglishAreasHaveOnlyRequiredChineseCounterparts( string assemblyName, string typeName )
    {
        var assembly = Assembly.Load( assemblyName );
        var english = assembly.GetType( typeName, throwOnError: true )!;
        var chineseName = typeName.Replace( LocalNames.EnglishPrefix, LocalNames.ChinesePrefix, StringComparison.Ordinal );
        var chinese = assembly.GetType( chineseName );
        if ( english == typeof( EnglishInterfaceFontNoticeText ) )
        {
            // Missing CJK fonts require readable English guidance. This area is deliberately English-only, with no dead translation.
            Assert.Null( chinese );

            return;
        }

        Assert.NotNull( chinese );
        Assert.Equal( english.BaseType, chinese.BaseType );
    }

    [Theory]
    [MemberData( nameof( EnglishAreas ) )]
    public void SamplerInvokesEveryEnglishAreaMember( string assemblyName, string typeName )
    {
        // Discover every English contract, including the bundles' areas and standalone Config, Services and Domain areas.
        // This includes the English-only missing-CJK-font notice, which deliberately has no Chinese counterpart.
        // The Chinese comparison's traversal makes unsupported inputs fail before a translator adds an area.
        var type = Assembly.Load( assemblyName ).GetType( typeName, throwOnError: true )!;
        var values = AreaValues( type.BaseType!, Create( type ) ).ToArray( );
        Assert.NotEmpty( values );
        Assert.All( values, value => Assert.NotNull( value.Value ) );
    }

    private static IEnumerable<(string Member, object? Value)> AreaValues( Type contract, object area )
    {
        foreach ( var property in contract.GetProperties( LocalNames.InstanceMembers ) )
        {
            Assert.Empty( property.GetIndexParameters( ) );

            if ( property.PropertyType.IsAbstract && property.PropertyType.Name.EndsWith( LocalNames.TextSuffix, StringComparison.Ordinal ) )
            {
                // Referenced text areas have their own discovery and comparison; they may still be English in an isolated batch.
                continue;
            }

            yield return (contract.FullName + "." + property.Name, property.GetValue( area ));
        }

        var methods = contract
            .GetMethods( LocalNames.InstanceMembers )
            .Where( method => !method.IsSpecialName && (method.IsPublic || method.IsAbstract) && method.DeclaringType != typeof( object ) );
        foreach ( var method in methods )
        {
            foreach ( var arguments in Arguments( method, area.GetType( ) ) )
            {
                yield return (contract.FullName + "." + method.Name, method.Invoke( area, arguments ));
            }
        }
    }

    private static object?[] StructuredSamples( Type type )
    {
        if ( type == typeof( RecordingFacts ) )
        {
            return
            [
                new RecordingFacts( LocalNames.Argument, 1, SampleLocalDate, TimeSpan.FromMinutes( 8 ), 124000000 ),
                new RecordingFacts( LocalNames.Argument, 2, SampleLocalDate, TimeSpan.FromMinutes( 15 ), 230000000 ),
                new RecordingFacts( LocalNames.Argument, 1, null, TimeSpan.Zero, 0 )
            ];
        }

        if ( type == typeof( DragBinding ) )
        {
            return Enum.GetValues<DragTool>( )
                .SelectMany( tool => new object?[] { new DragBinding( tool, null ), new DragBinding( tool, TokenNames.Red ) } )
                .ToArray( );
        }

        if ( type == typeof( DragShortcutBinding ) )
        {
            var buttons = new[] { DragSettingNames.Left, DragSettingNames.Right, DragSettingNames.Middle };

            return [.. buttons.SelectMany( button => Enum.GetValues<DragModifier>( ).Select( modifier =>
                ( object? ) new DragShortcutBinding( button, modifier, null ) ) )];
        }

        if ( type == typeof( Rgba ) )
        {
            return [new Rgba( 0, 0, 0 ), new Rgba( 0, 0, 0, 0 )];
        }

        if ( type == typeof( BuildInfo ) )
        {
            return [BuildInfo.Parse( null ), BuildInfo.Parse( SampleNames.Version + "+" + new string( 'a', BuildInfo.RevisionLength ) )];
        }

        if ( type == typeof( PresetSlot ) )
        {
            return [null, SamplePresetSlot( )];
        }

        if ( type == typeof( PropertySpec ) )
        {
            return [new PropertySpec( new PropertyId( LocalNames.Argument ), LocalNames.Argument, new PropertyValue.Number( 1 ), Choices: [] )];
        }

        return SettingsSamples( type );
    }

    private static object?[] SettingsSamples( Type type )
    {
        if ( type == typeof( ConnectedOutput ) )
        {
            var output = new ConnectedOutput( 1, "DP-1", null, "Dell", "U2720Q", new( -1920, 0, 1920, 1080 ), 1.5, null, true );

            return [output, output with { Make = null, Model = null, Logical = null }];
        }

        if ( type == typeof( DocumentStatus ) )
        {
            return Enum.GetValues<DocumentStatusKind>( )
                .Select( kind => ( object? ) new DocumentStatus( kind ) )
                .ToArray( );
        }

        if ( type == typeof( BindingProblem ) )
        {
            return Enum.GetValues<BindingProblemKind>( )
                .Select( kind => ( object? ) new BindingProblem( kind, LocalNames.Argument ) )
                .ToArray( );
        }

        if ( type == typeof( BindingIssue ) )
        {
            return Enum.GetValues<BindingIssueKind>( )
                .Select( kind => ( object? ) new BindingIssue( kind, SampleCommandId( kind ), LocalNames.Argument,
                    new CommandId( CommandIds.EditRedo ) ) )
                .ToArray( );
        }

        if ( type == typeof( IReadOnlyList<CommandId> ) )
        {
            var undo = new CommandId( CommandIds.EditUndo );
            var redo = new CommandId( CommandIds.EditRedo );

            return [new[] { undo }, new[] { undo, redo }];
        }

        if ( type == typeof( TimeSpan ) )
        {
            return [TimeSpan.FromSeconds( 83 )];
        }

        return SetupSamples( type );
    }

    private static CommandId SampleCommandId( BindingIssueKind kind ) =>
        new( kind == BindingIssueKind.UnknownCommand ? SampleNames.UnknownCommand : CommandIds.EditUndo );

    private static PresetSlot SamplePresetSlot( )
    {
        var settings = ToolSettings.Create( );

        return new PresetSlot( Tool.Pen, settings.Styles[Tool.Pen], settings.Text );
    }

    private static object?[] SetupSamples( Type type )
    {
        if ( type == typeof( SetupResult ) )
        {
            // Status is rendered separately by the caller and has no BackgroundText.Result caption.
            return Enum.GetValues<SetupResultKind>( )
                .Where( kind => kind != SetupResultKind.Status )
                .Select( kind => ( object? ) new SetupResult( kind, LocalNames.Argument ) )
                .ToArray( );
        }

        if ( type == typeof( SetupIssue ) )
        {
            return Enum.GetValues<SetupFailureKind>( )
                .Select( kind => ( object? ) new SetupIssue( kind, LocalNames.Argument ) )
                .ToArray( );
        }

        return SessionSamples( type );
    }

    private static object?[] SessionSamples( Type type )
    {
        if ( type == typeof( SharpMarker.Interaction.Sessions.SessionFileSummary ) )
        {
            return
            [
                new SharpMarker.Interaction.Sessions.SessionFileSummary( LocalNames.Argument, null, null ),
                new SharpMarker.Interaction.Sessions.SessionFileSummary( LocalNames.Argument, null, 2048 )
                {
                    State = SharpMarker.Interaction.Sessions.SavedFileState.BackupOnly,
                    RootMissing = true,
                    MissingImages = 1
                },
                new SharpMarker.Interaction.Sessions.SessionFileSummary( LocalNames.Argument, 512, 2048 )
                {
                    State = SharpMarker.Interaction.Sessions.SavedFileState.BackupOnly,
                    Reason = LocalNames.Argument,
                    MissingImages = 2
                },
                new SharpMarker.Interaction.Sessions.SessionFileSummary( LocalNames.Argument, 512, null )
                {
                    State = SharpMarker.Interaction.Sessions.SavedFileState.Unreadable,
                    Reason = LocalNames.Argument
                },
                new SharpMarker.Interaction.Sessions.SessionFileSummary( LocalNames.Argument, 3 * 1024 * 1024, 2048 )
                {
                    State = SharpMarker.Interaction.Sessions.SavedFileState.Saved,
                    Boards = 2,
                    Pages = 3,
                    Shapes = 1,
                    History = true,
                    SavedAtUtc = SampleLocalDate,
                    ImageBytes = 4096
                }
            ];
        }

        if ( type == typeof( SessionArtifacts ) )
        {
            return [new SessionArtifacts( false, false, false, false, 0 ), new SessionArtifacts( true, true, true, true, 5 * 1024 )];
        }

        throw new InvalidOperationException( $"Add explicit glossary argument samples for {type.FullName}." );
    }

    private static class SampleNames
    {
        internal const string UnknownCommand = "sample.command";

        internal const string Version = "1.2.3";
    }
}
