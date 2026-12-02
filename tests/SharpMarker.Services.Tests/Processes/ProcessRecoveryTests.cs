using System.Diagnostics;
using System.Security;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Services.Tests;

[Trait( "Category", "MacKnownFailure" )]
public sealed class ProcessRecoveryTests
{
    [Fact]
    public async Task KilledCopyCanRetryAndAnotherProcessCleanupCannotLoseLiveAssetBytes( )
    {
        var root = Directory.CreateTempSubdirectory( "sm-process-proof-" ).FullName;

        try
        {
            var source = Path.Combine( root, "Source.wayscriber" );
            var destination = Path.Combine( root, "Copy.wayscriber" );
            var (session, id, bytes) = SessionStoreTests.ImageSession( );
            using var store = new SessionStore( source );
            using var state = store.Save( session, 0, new Dictionary<SharpMarker.Domain.AssetId, byte[]> { [id] = bytes } ).Value!;

            var references = new[] { typeof( SessionStore ).Assembly, typeof( FileOperations ).Assembly, typeof( SharpMarker.Domain.Session ).Assembly };
            var project = "<Project Sdk=\"Microsoft.NET.Sdk\"><PropertyGroup><OutputType>Exe</OutputType>" +
                          "<TargetFramework>net11.0</TargetFramework><ImplicitUsings>enable</ImplicitUsings></PropertyGroup><ItemGroup>" +
                          string.Concat( references.Select( assembly => $"<Reference Include=\"{assembly.GetName( ).Name}\"><HintPath>" +
                                                                        $"{SecurityElement.Escape( assembly.Location )}</HintPath></Reference>" ) ) +
                          "</ItemGroup></Project>";

            var fixture = Path.Combine( root, "Worker.csproj" );
            await File.WriteAllTextAsync( fixture, project, TestContext.Current.CancellationToken );
            await File.WriteAllTextAsync( Path.Combine( root, "Program.cs" ), """
                                                                              using System.Collections.Immutable;
                                                                              using SharpMarker.Domain;
                                                                              using SharpMarker.Config.Storage;
                                                                              using SharpMarker.Services.Persistence;
                                                                              var source = new SessionStore(args[1]);
                                                                              var state = source.Load().Value!;
                                                                              if (args[0] == "cleanup")
                                                                              {
                                                                                  var cleared = state.Session with { Document = state.Session.Document with
                                                                                  {
                                                                                      Scenes = state.Session.Document.Scenes.SetItem( 0, state.Session.Document.Scenes[0] with { Background = new InheritBackground() } ),
                                                                                      Assets = ImmutableDictionary<AssetId, AssetInfo>.Empty
                                                                                  }};
                                                                                  var first = source.Save(cleared, state.Revision);
                                                                                  var second = source.Save(cleared, first.Value!.Revision);
                                                                                  return second.Success ? 0 : 1;
                                                                              }
                                                                              var durable = FileOperations.Durable;
                                                                              var files = durable with { Move = (from, to, replace) =>
                                                                              {
                                                                                  if (to == args[2])
                                                                                  {
                                                                                      Console.WriteLine("ready-to-publish");
                                                                                      Console.Out.Flush();
                                                                                      Thread.Sleep(Timeout.Infinite);
                                                                                  }

                                                                                  durable.Move(from, to, replace);
                                                                              }};
                                                                              return new SessionOperations(files).SaveAs(source, state, args[2], destinationId: null).Success ? 0 : 1;
                                                                              """, TestContext.Current.CancellationToken );

            // One process, with no build server left behind: in a sandbox an MSBuild worker node aborts while it binds /tmp/MSBuild{pid}.
            using ( var build = Start( "build", fixture, "-c", "Release", "--nologo", "-v:q", "-m:1", "--disable-build-servers",
                       "-p:UseSharedCompilation=false" ) )
            {
                var output = await build.StandardOutput.ReadToEndAsync( TestContext.Current.CancellationToken );
                var error = await build.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
                await build.WaitForExitAsync( TestContext.Current.CancellationToken );
                Assert.True( build.ExitCode == 0, output + error );
            }

            var worker = Path.Combine( root, "bin", "Release", "net11.0", "Worker.dll" );
            using ( var copy = Start( worker, "copy", source, destination ) )
            {
                try
                {
                    using var deadline = CancellationTokenSource.CreateLinkedTokenSource( TestContext.Current.CancellationToken );
                    deadline.CancelAfter( TimeSpan.FromSeconds( 10 ) );
                    Assert.Equal( "ready-to-publish", await copy.StandardOutput.ReadLineAsync( deadline.Token ) );
                    Assert.True( Directory.Exists( Path.ChangeExtension( destination, ".assets" ) ) );
                    Assert.False( File.Exists( destination ) );
                }
                finally
                {
                    if ( !copy.HasExited )
                    {
                        copy.Kill( entireProcessTree: true );
                    }

                    await copy.WaitForExitAsync( TestContext.Current.CancellationToken );
                }
            }

            Assert.True( new SessionOperations( ).SaveAs( store, state, destination )
                .Success );

            using ( var cleanup = Start( worker, "cleanup", source ) )
            {
                var error = await cleanup.StandardError.ReadToEndAsync( TestContext.Current.CancellationToken );
                await cleanup.WaitForExitAsync( TestContext.Current.CancellationToken );
                Assert.True( cleanup.ExitCode == 0, error );
            }

            Assert.False( File.Exists( Path.Combine( root, "Source.assets", id.Sha256Hex ) ) );
            var rescued = new SessionOperations( ).SaveOrConflict( store, state );
            Assert.True( rescued.Success );
            Assert.True( rescued.ConflictCopy );
            Assert.Equal( bytes, File.ReadAllBytes( Path.Combine( root, rescued.Active!.Value.AssetsDir, id.Sha256Hex ) ) );
        }
        finally
        {
            Directory.Delete( root, true );
        }
    }

    private static Process Start( params string[] arguments )
    {
        var info = new ProcessStartInfo( "dotnet" ) { RedirectStandardOutput = true, RedirectStandardError = true, UseShellExecute = false };
        foreach ( var argument in arguments )
        {
            info.ArgumentList.Add( argument );
        }

        return Process.Start( info )!;
    }
}
