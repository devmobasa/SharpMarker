using SharpMarker.Tooling;

namespace SharpMarker.Tooling.Tests;

public sealed class ElfNeedsTests
{
    /// <summary>The shape of <c>readelf --dynamic --version-info --wide</c> for the published libSkiaSharp.so, shortened.</summary>
    internal const string SkiaOutput = """

                                       Dynamic section at offset 0xb98e48 contains 33 entries:
                                         Tag        Type                         Name/Value
                                        0x0000000000000001 (NEEDED)             Shared library: [libstdc++.so.6]
                                        0x0000000000000001 (NEEDED)             Shared library: [libfontconfig.so.1]
                                        0x0000000000000001 (NEEDED)             Shared library: [libc.so.6]
                                        0x000000000000000e (SONAME)             Library soname: [libSkiaSharp.so]

                                       Version symbols section '.gnu.version' contains 3 entries:
                                        Addr: 0x0000000000003d48  Offset: 0x00003d48  Link: 1 (.dynsym)
                                         000:   0 (*local*)       3 (GLIBC_2.99)    4 (GLIBCXX_3.4)

                                       Version needs section '.gnu.version_r' contains 2 entries:
                                        Addr: 0x000000000000426c  Offset: 0x0000426c  Link: 6 (.dynstr)
                                         000000: Version: 1  File: libstdc++.so.6  Cnt: 2
                                         0x0010:   Name: GLIBCXX_3.4.22  Flags: none  Version: 5
                                         0x0020:   Name: CXXABI_1.3.9  Flags: none  Version: 7
                                         0x0030: Version: 1  File: libc.so.6  Cnt: 3
                                         0x0040:   Name: GLIBC_2.17  Flags: none  Version: 8
                                         0x0050:   Name: GLIBC_2.2.5  Flags: none  Version: 3
                                         0x0060:   Name: GLIBC_PRIVATE  Flags: none  Version: 9
                                       """;

    [Fact]
    public void ReadsTheNeededLibrariesAndTheVersionsTheyMustProvide( )
    {
        var needs = ElfNeeds.Parse( SkiaOutput );

        Assert.Equal( ["libstdc++.so.6", "libfontconfig.so.1", "libc.so.6"], needs.Libraries );
        Assert.Equal(
        [
            new VersionNeed( "libstdc++.so.6", "GLIBCXX_3.4.22" ), new VersionNeed( "libstdc++.so.6", "CXXABI_1.3.9" ),
            new VersionNeed( "libc.so.6", "GLIBC_2.17" ), new VersionNeed( "libc.so.6", "GLIBC_2.2.5" ), new VersionNeed( "libc.so.6", "GLIBC_PRIVATE" )
        ], needs.Versions );
    }

    [Fact]
    public void TheHighestGlibcIgnoresTheSymbolTableNamedVersionsAndLibstdcpp( )
    {
        var skia = ElfNeeds.Parse( SkiaOutput );
        var app = new ElfNeeds( ["libc.so.6"], [new VersionNeed( "libm.so.6", "GLIBC_2.29" ), new VersionNeed( "libc.so.6", "GLIBC_2.3.4" )] );

        Assert.Equal( new Version( 2, 29 ), ElfNeeds.Highest( [skia, app], "GLIBC_" ) );
        Assert.Equal( new Version( 3, 4, 22 ), ElfNeeds.Highest( [skia], "GLIBCXX_" ) );
        Assert.Null( ElfNeeds.Highest( [new ElfNeeds( [], [] )], "GLIBC_" ) );
    }

    [Fact]
    public async Task OnlyElfFilesAreScanned( )
    {
        using var folder = new Workspace( );
        folder.Write( "lib/notes.txt", "not an executable" );
        folder.Write( "lib/short", "EL" );

        Assert.Empty( await ElfNeeds.Scan( folder.Root ) );
        Assert.False( ElfNeeds.IsElf( Path.Combine( folder.Root, "lib/short" ) ) );
    }
}
