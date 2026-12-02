using System.Runtime.Versioning;
using SharpMarker.Services.Diagnostics;
using SharpMarker.Services.Processes;
using SharpMarker.TestSupport;

namespace SharpMarker.Services.Tests;

[SupportedOSPlatform( "linux" )]
[Trait( "Category", "Linux" )]
public sealed class ToolStartFailureTests
{
    [Theory]
    [InlineData( "notify-send", "--version", DoctorFeature.DesktopNotifications, false )]
    [InlineData( "notify-send", "--version", DoctorFeature.DesktopNotifications, true )]
    [InlineData( "pdfinfo", "-v", DoctorFeature.PdfImport, false )]
    [InlineData( "pdfinfo", "-v", DoctorFeature.PdfImport, true )]
    public async Task OnlyAnAbsentHelperIsMissingAndAnInstalledNonExecutableReportsItsStartError(
        string name, string argument, DoctorFeature feature, bool absent )
    {
        using var helper = new StandInTool( "exit 0\n", name );
        if ( absent )
        {
            File.Delete( helper.Path );
        }
        else
        {
            File.SetUnixFileMode( helper.Path, UnixFileMode.UserRead | UnixFileMode.UserWrite );
        }

        var runner = new ProcessRunner( );
        var deadline = TimeSpan.FromSeconds( 5 );
        var stop = TestContext.Current.CancellationToken;
        var process = await runner.RunAsync( helper.Path, [argument], new( deadline, 1024 ), cancellationToken: stop );
        Assert.Equal( ProcessFailure.Start, process.Failure );
        Assert.Equal( absent, process.ExecutableMissing );
        var tool = await ToolProbe.OptionalAsync( runner, helper.Path, argument, [feature], deadline, stop );

        Assert.Equal( absent ? DoctorToolState.Missing : DoctorToolState.Failed, tool.State );
        Assert.Equal( absent ? null : process.Error.Trim( ), tool.Detail );
        Assert.Equal( [feature], tool.Features );
    }
}
