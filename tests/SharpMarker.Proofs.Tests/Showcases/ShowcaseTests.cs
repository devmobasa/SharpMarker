namespace SharpMarker.Proofs.Tests;

public sealed class ShowcaseTests
{
    [Theory]
    [InlineData( "board-peek" )]
    [InlineData( "controls-dodge" )]
    [InlineData( "stroke-halo" )]
    [InlineData( "font-picker" )]
    [InlineData( "capture-review" )]
    [InlineData( "command-palette" )]
    [InlineData( "markdown-lists" )]
    [InlineData( "rtl-text" )]
    public async Task EveryShowcaseRefusesExistingFramesBeforeLaunchingAnything( string name )
    {
        var root = Directory.CreateTempSubdirectory( "sm-showcase-refusal-" ).FullName;

        try
        {
            var frames = Directory.CreateDirectory( Path.Combine( root, "frames" ) ).FullName;

            var evidence = Path.Combine( frames, "original.png" );
            await File.WriteAllTextAsync( evidence, "keep this", TestContext.Current.CancellationToken );

            // An unusable application must never be launched: admission fails before compositor setup too.
            Assert.Equal( 1, await Program.Main( ["showcase", name, "--output", root, "--app", "missing-application"] ) );
            Assert.Equal( "keep this", await File.ReadAllTextAsync( evidence, TestContext.Current.CancellationToken ) );
            Assert.Single( Directory.GetDirectories( root ) );
            Assert.Empty( Directory.GetFiles( root ) );
        }
        finally
        {
            Directory.Delete( root, recursive: true );
        }
    }
}
