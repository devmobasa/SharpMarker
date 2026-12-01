using SharpMarker.Config;

namespace SharpMarker.Config.Tests;

public sealed class DocumentStatusIdentityTests
{
    [Theory]
    [InlineData( DocumentStatusKind.Loaded, true, false )]
    [InlineData( DocumentStatusKind.SaveFailed, false, true )]
    [InlineData( DocumentStatusKind.ReadFailed, false, true )]
    [InlineData( DocumentStatusKind.Loading, true, false )]
    public void StatusPresentationUsesTheKind( DocumentStatusKind kind, bool routine, bool failure )
    {
        var status = new DocumentStatus( kind );

        Assert.Equal( routine, status.IsRoutine );
        Assert.Equal( failure, status.IsFailure );
    }

    [Fact]
    [Trait( "Category", "WindowsKnownFailure" )]
    public async Task ConfigurationStatusCarriesReadAndBindingDiagnostics( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-status-identity-" );
        try
        {
            var paths = new AppPaths( root.FullName, root.FullName, root.FullName, root.FullName );
            var document = new ConfigurationDocument( new( paths ) );
            Assert.Equal( DocumentStatusKind.Loading, document.StatusInfo.Kind );
            await document.LoadAsync( );
            Assert.Equal( DocumentStatusKind.Loaded, document.StatusInfo.Kind );

            document.Update( config => config with { Keybindings = config.Keybindings.Add( new( "unknown.command" ), ["Q"] ) } );
            Assert.False( await document.SaveAsync( ) );
            Assert.Equal( DocumentStatusKind.ValidationFailed, document.StatusInfo.Kind );
            Assert.Equal( BindingIssueKind.UnknownCommand, Assert.Single( document.StatusInfo.BindingIssues ).Kind );
            Assert.Equal( "Unknown command: unknown.command", DocumentDiagnostics.FormatInvariant( document.StatusInfo ) );

            Directory.CreateDirectory( Path.GetDirectoryName( paths.Config )! );
            await File.WriteAllTextAsync( paths.Config, "{broken", TestContext.Current.CancellationToken );
            await document.ReloadAsync( discard: true );
            Assert.Equal( DocumentStatusKind.ReadFailed, document.StatusInfo.Kind );
            Assert.Contains( document.StatusInfo.ConfigIssues, issue => issue.Error == SettingsError.InvalidJson );
            Assert.True( document.StatusInfo.IsFailure );
        }
        finally
        {
            root.Delete( true );
        }
    }

    [Fact]
    public void CategoryCaptionsCanChangeWithoutChangingTheStableKey( )
    {
        var command = CommandSpecifications.All.First( command => command.CategoryId == CommandCategoryId.Style );
        var changed = command with { Category = "Different category" };

        Assert.Equal( "Style", command.Category );
        Assert.Equal( CommandCategoryId.Style, changed.CategoryId );
        Assert.Equal( "style", CommandGroups.Key( changed.CategoryId ) );
    }
}
