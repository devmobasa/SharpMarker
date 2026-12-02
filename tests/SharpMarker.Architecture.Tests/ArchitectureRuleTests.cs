using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp;

namespace SharpMarker.Architecture.Tests;

public sealed class ArchitectureRuleTests
{
    private static readonly string[] RuntimeAssemblies = (( string ) AppContext.GetData( "TRUSTED_PLATFORM_ASSEMBLIES" )!).Split( Path.PathSeparator );

    private static readonly MetadataReference[] RuntimeReferences = RuntimeAssemblies
        .Select( path => MetadataReference.CreateFromFile( path ) )
        .ToArray( );

    private static readonly string[] ReferenceArguments = RuntimeAssemblies
        .Select( path => "/reference:" + path )
        .ToArray( );

    // Compiled negative controls establish that aliases and fully-qualified calls cannot bypass the layer rules.
    [Fact]
    public void PlatformCannotObtainDomainClassesThroughAnInferredProperty( )
    {
        var bridge = CSharpSyntaxTree.ParseText(
            "namespace SharpMarker.Domain { public class Scene {} } " + "public class Bridge { public SharpMarker.Domain.Scene Current => new(); }",
            path: "Bridge.cs", cancellationToken: TestContext.Current.CancellationToken );

        var probe = CSharpSyntaxTree.ParseText( "class Probe { object Read(Bridge bridge) { return bridge.Current; } }", path: "Probe.cs",
            cancellationToken: TestContext.Current.CancellationToken );

        var compilation = CSharpCompilation.Create( "ImplicitReference", [bridge, probe], RuntimeReferences,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );

        Assert.Contains( ArchitectureRules.SourceViolations( "Platform.Wayland", compilation, probe ),
            error => error.Contains( "SharpMarker.Domain.Scene", StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( "Domain", "using F = System.IO.File; class Probe { string Read() => F.ReadAllText(\"x\"); }", "System.IO.File" )]
    [InlineData( "Interaction", "class Probe { void Run() => System.Diagnostics.Process.Start(\"true\"); }", "System.Diagnostics.Process" )]
    [InlineData( "Domain", "class Probe { long Now() => System.Diagnostics.Stopwatch.GetTimestamp(); }", "System.Diagnostics.Stopwatch" )]
    [InlineData( "Interaction", "namespace SkiaSharp { class SKPaint { } } class Probe { SkiaSharp.SKPaint Paint = new(); }", "SkiaSharp" )]
    [InlineData( "Interaction", "namespace HarfBuzzSharp { class Buffer { } } class Probe { HarfBuzzSharp.Buffer Value = new(); }", "HarfBuzzSharp" )]
    [InlineData( "Rendering", "namespace Wayland { class WlSurface { } } class Probe { Wayland.WlSurface Surface = new(); }", "Wayland" )]
    [InlineData( "Domain", "[System.Text.Json.Serialization.JsonSerializable(typeof(string))] class Probe { }", "System.Text.Json.Serialization" )]
    [InlineData( "Interaction", "abstract class Shape { } class BoxShape : Shape { } class Probe { bool Match(Shape shape) => shape is BoxShape; }",
        "shape classification" )]
    [InlineData( "Platform.Wayland", "namespace SharpMarker.Domain { class Scene {} } class Probe { SharpMarker.Domain.Scene Value = new(); }",
        "SharpMarker.Domain.Scene" )]
    [InlineData( "Platform.Wayland", "namespace SharpMarker.Domain.Helpers { class Cache {} } class Probe { SharpMarker.Domain.Helpers.Cache Value = new(); }",
        "SharpMarker.Domain.Helpers.Cache" )]
    [InlineData( "Platform.Wayland",
        "namespace SharpMarker.Config { static class CommandNames { public const string Next = \"n\"; } } " +
        "class Probe { string Name = SharpMarker.Config.CommandNames.Next; }", "SharpMarker.Config.CommandNames" )]
    [InlineData( "Rendering",
        "using C = global::SharpMarker.Config; namespace SharpMarker.Config { static class Keys { public const string Pen = \"p\"; } } " +
        "class Probe { string Key = C.Keys.Pen; }", "SharpMarker.Config.Keys" )]
    [InlineData( "Interaction", "namespace SharpMarker.Configurator { class Page { } } class Probe { SharpMarker.Configurator.Page Value = new(); }",
        "SharpMarker.Configurator.Page" )]
    [InlineData( "Configurator", "namespace SharpMarker.Interaction.Tools { class Tool { } } class Probe { SharpMarker.Interaction.Tools.Tool Value = new(); }",
        "SharpMarker.Interaction.Tools.Tool" )]
    [InlineData( "Services", "class Probe { System.DateTimeOffset Stamp() => System.DateTimeOffset.UtcNow; }", "System.DateTimeOffset.UtcNow" )]
    [InlineData( "Config", "class Probe { System.DateTime Stamp() => System.DateTime.Now; }", "System.DateTime.Now" )]
    [InlineData( "App", "using Clock = System.TimeProvider; class Probe { long Stamp() => Clock.System.GetTimestamp(); }", "System.TimeProvider.System" )]
    [InlineData( "Foundation", "class Probe { object Methods() => typeof(string).GetMethods(); }", "System.Type" )]
    [InlineData( "Foundation", "class Probe { object Make() => System.Activator.CreateInstance(typeof(string))!; }", "System.Activator" )]
    [InlineData( "Foundation", "class Probe { long Now() => System.Diagnostics.Stopwatch.GetTimestamp(); }", "System.Diagnostics.Stopwatch" )]
    [InlineData( "Foundation", "class Probe { object Kind(object value) => value.GetType(); }", "object.GetType" )]
    [InlineData( "Foundation", "class Probe { bool Marked() => System.Attribute.IsDefined(typeof(string), typeof(System.SerializableAttribute)); }",
        "attribute lookup" )]
    [InlineData( "Services", "using System.Threading; class Probe { void Budget(CancellationTokenSource source) => source.CancelAfter(1000); }",
        "CancelAfter" )]
    [InlineData( "Config", "using System.Threading; class Probe { object Budget() => new CancellationTokenSource(System.TimeSpan.FromSeconds(5)); }",
        "CancellationTokenSource(System.TimeSpan)" )]
    [InlineData( "App", "using System.Threading.Tasks; class Probe { Task Pause() => Task.Delay(System.TimeSpan.FromSeconds(1)); }", "Task.Delay" )]
    [InlineData( "Interaction", "using System.Threading.Tasks; class Probe { Task Bound(Task task) => task.WaitAsync(System.TimeSpan.FromSeconds(1)); }",
        "WaitAsync" )]
    [InlineData( "Domain", "class Probe { void Pause() => System.Threading.Thread.Sleep(10); }", "Thread.Sleep" )]
    [InlineData( "App", "using System; using System.Threading; class Probe { object Admit(SemaphoreSlim gate) => gate.WaitAsync(TimeSpan.FromSeconds(1)); }",
        "SemaphoreSlim.WaitAsync" )]
    [InlineData( "App", "using System.Threading.Tasks; class Probe { bool Bound(Task task) => task.Wait(3000); }", "Task.Wait(int)" )]
    [InlineData( "Platform.Wayland", "using System.Threading; class Probe { bool Settle(WaitHandle handle) => handle.WaitOne(250); }", "WaitHandle.WaitOne" )]
    [InlineData( "Platform.Wayland",
        "class Probe { [System.Runtime.InteropServices.DllImport(\"libc\")] static extern int poll(System.IntPtr fds, nuint count, int timeout); " +
        "int Wait(int milliseconds) => poll(default, 0, milliseconds); }", "Probe.poll" )]
    [InlineData( "Services", "using System.Threading; class Probe { object Tick(TimerCallback tick) => new Timer(tick, null, 0, 1000); }", "Timer.Timer" )]
    [InlineData( "Services",
        "using System.Threading; class Probe { object Watch(WaitHandle handle, WaitOrTimerCallback done) => " +
        "ThreadPool.RegisterWaitForSingleObject(handle, done, null, 1000, true); }",
        "RegisterWaitForSingleObject" )]
    [InlineData( "Services", "using System.Threading; class Probe { void Soon(CancellationTokenSource source) => source.CancelAfter(0); }", "CancelAfter" )]
    [InlineData( "Platform.Wayland",
        "class Probe { [System.Runtime.InteropServices.DllImport(\"libc\")] static extern int poll(System.IntPtr fds, nuint count, int timeoutMilliseconds); " +
        "int Wait(int milliseconds) => poll(default, 0, milliseconds); }", "Probe.poll" )]
    [InlineData( "Services", "using System.Threading; class Probe { object Once(TimerCallback tick) => new Timer(tick, null, 0, Timeout.Infinite); }",
        "Timer.Timer" )]
    [InlineData( "Services", "using System.Threading; class Probe { object Stopped(TimerCallback tick) => new Timer(tick, null, Timeout.Infinite, 1000); }",
        "Timer.Timer" )]
    [InlineData( "Services",
        "using System.Threading; class Probe { object Watch(WaitHandle handle, WaitOrTimerCallback done) => " +
        "ThreadPool.RegisterWaitForSingleObject(handle, done, null, 0, false); }",
        "RegisterWaitForSingleObject" )]
    [InlineData( "Services",
        "using System.Threading; class Probe { object Watch(WaitHandle handle, WaitOrTimerCallback done) => " +
        "ThreadPool.UnsafeRegisterWaitForSingleObject(handle, done, null, 0, false); }",
        "UnsafeRegisterWaitForSingleObject" )]
    [InlineData( "Services", "using System.Threading; class Probe { bool Later(Timer timer) => timer.Change(1000, Timeout.Infinite); }", "Timer.Change" )]
    [InlineData( "Services", "using System.Threading; class Probe { bool Now(Timer timer) => timer.Change(0, Timeout.Infinite); }", "Timer.Change" )]
    [InlineData( "Services", "using System.Threading; class Probe { bool Tick(Timer timer) => timer.Change(0, 1000); }", "Timer.Change" )]
    public void ForbiddenUseIsRejected( string project, string source, string expected )
    {
        var (compilation, tree) = Compile( source, "Probe.cs" );
        Assert.Contains( ArchitectureRules.SourceViolations( project, compilation, tree ), error => error.Contains( expected, StringComparison.Ordinal ) );
    }

    [Theory]
    [InlineData( "Configurator", "SharpMarker.Domain" )]
    [InlineData( "Configurator", "SharpMarker.Services" )]
    [InlineData( "Configurator", "SharpMarker.Config" )]
    public void ConfiguratorMayReferenceItsAllowedProjects( string project, string reference ) =>
        Assert.Empty( ArchitectureRules.ReferenceViolations( project, [reference] ) );

    [Theory]
    [InlineData( "Domain", "SharpMarker.Config" )]
    [InlineData( "Config", "SharpMarker.Domain" )]
    [InlineData( "Interaction", "SharpMarker.Rendering" )]
    [InlineData( "Rendering", "SharpMarker.Services" )]
    [InlineData( "Services", "SharpMarker.Platform.Wayland" )]
    [InlineData( "Platform.Wayland", "SharpMarker.Services" )]
    [InlineData( "Configurator", "SharpMarker.Interaction" )]
    [InlineData( "Configurator", "SharpMarker.Platform.Wayland" )]
    [InlineData( "App", "SharpMarker.Configurator" )]
    [InlineData( "Services", "Avalonia.Unicode" )]
    [InlineData( "Configurator", "Avalonia.Unicode" )]
    [InlineData( "Services", "Tessera" )]
    [InlineData( "App", "Tessera" )]
    [InlineData( "Domain", "Tessera.Tokens" )]
    [InlineData( "Config", "Tessera.Tokens" )]
    [InlineData( "Interaction", "Tessera.Tokens" )]
    [InlineData( "Services", "Tessera.Tokens" )]
    [InlineData( "Configurator", "Tessera.Tokens" )]
    [InlineData( "Platform.Wayland", "Tessera.Tokens" )]
    [InlineData( "App", "Tessera.Tokens" )]
    public void ForbiddenProjectEdgeIsRejected( string project, string reference ) =>
        Assert.Contains( ArchitectureRules.ReferenceViolations( project, [reference] ), error => error.Contains( reference, StringComparison.Ordinal ) );

    [Theory]
    [InlineData( "Rendering", "Avalonia.Unicode" )]
    [InlineData( "Rendering", "SkiaSharp" )]
    [InlineData( "Configurator", "Tessera" )]
    [InlineData( "Rendering", "Tessera.Tokens" )]
    public void ListedVendoredLibrariesAndPackagesAreAccepted( string project, string reference ) =>
        Assert.Empty( ArchitectureRules.ReferenceViolations( project, [reference] ) );

    [Theory]
    [InlineData( "Rendering", "spikes/Avalonia.Unicode/Avalonia.Unicode.csproj" )]
    [InlineData( "Services", "tools/SharpMarker.Tooling/SharpMarker.Tooling.csproj" )]
    [InlineData( "Rendering", "vendor/Unlisted/Unlisted.csproj" )]
    public void AProjectOutsideSrcAndVendorIsRejected( string project, string path ) =>
        Assert.Contains( ArchitectureRules.ProjectPathViolations( project, [path] ), error => error.Contains( path, StringComparison.Ordinal ) );

    [Theory]
    [InlineData( "Interaction", "src/SharpMarker.Domain/SharpMarker.Domain.csproj" )]
    [InlineData( "Rendering", "vendor/Avalonia.Unicode/Avalonia.Unicode.csproj" )]
    [InlineData( "Configurator", "vendor/Tessera/Tessera.csproj" )]
    [InlineData( "Rendering", "vendor/Tessera.Tokens/Tessera.Tokens.csproj" )]
    public void SourceAndListedVendorProjectsAreAccepted( string project, string path ) =>
        Assert.Empty( ArchitectureRules.ProjectPathViolations( project, [path] ) );

    [Theory]
    [InlineData( "Config", "SharpMarker.Services" )]
    [InlineData( "Domain", "SharpMarker.Interaction" )]
    [InlineData( "Platform.Wayland", "SharpMarker.Platform.Wayland.Tests" )]
    [InlineData( "Services", "smproof" )]
    [InlineData( "Platform.Mac", "SharpMarker.Services" )]
    public void InternalsShownToAnotherAssemblyAreRejected( string project, string grant ) =>
        Assert.Contains( ArchitectureRules.InternalsViolations( project, [grant] ), error => error.Contains( grant, StringComparison.Ordinal ) );

    [Theory]
    [InlineData( "Config", "SharpMarker.Config.Tests" )]
    [InlineData( "Platform.Wayland", "SharpMarker.Platform.Tests" )]
    [InlineData( "Rendering", "smproof" )]
    [InlineData( "Platform.Mac", "SharpMarker.DesktopPreview.Mac.Tests" )]
    public void InternalsShownToTheProjectsTestsAreAccepted( string project, string grant ) =>
        Assert.Empty( ArchitectureRules.InternalsViolations( project, [grant] ) );

    [Theory]
    [InlineData( "Services", "class Probe { string Read() => System.IO.File.ReadAllText(\"x\"); }", "Probe.cs" )]
    [InlineData( "Config", "class Probe { string Read() => System.IO.File.ReadAllText(\"x\"); }", "Probe.cs" )]
    [InlineData( "Domain", "class Probe { string Text = \"System.IO.File.ReadAllText\"; /* System.Diagnostics.Process */ }", "Probe.cs" )]
    [InlineData( "Domain", "abstract class Shape { } class BoxShape : Shape { } class Probe { bool Match(Shape shape) => shape is BoxShape; }",
        "Kinds/BoxKind.cs" )]
    [InlineData( "Rendering",
        "namespace SharpMarker.Interaction { static class Keys { public const string Pen = \"p\"; } } " +
        "class Probe { string Key = SharpMarker.Interaction.Keys.Pen; }", "Probe.cs" )]
    [InlineData( "App", "class Probe { System.TimeProvider Clock = System.TimeProvider.System; }", "src/SharpMarker.App/Overlay/ActiveApplication.cs" )]
    [InlineData( "Services", "class Probe { System.DateTimeOffset Stamp(System.TimeProvider time) => time.GetUtcNow(); }", "Probe.cs" )]
    [InlineData( "Foundation", "class Probe { System.TimeSpan Since(System.TimeProvider time, long start) => time.GetElapsedTime(start); }", "Probe.cs" )]
    [InlineData( "Services",
        "using System; using System.Threading; class Probe { object Budget(TimeProvider time) => new CancellationTokenSource(TimeSpan.Zero, time); }",
        "Probe.cs" )]
    [InlineData( "App", "using System; using System.Threading.Tasks; class Probe { Task Pause(TimeProvider time) => Task.Delay(TimeSpan.Zero, time); }",
        "Probe.cs" )]
    [InlineData( "Interaction",
        "using System; using System.Threading.Tasks; class Probe { Task Bound(Task task, TimeProvider time) => task.WaitAsync(TimeSpan.Zero, time); }",
        "Probe.cs" )]
    [InlineData( "Interaction",
        "using System.Threading; using System.Threading.Tasks; class Probe { Task Bound(Task task, CancellationToken stop) => task.WaitAsync(stop); }",
        "Probe.cs" )]
    [InlineData( "App",
        "using System.Threading; using System.Threading.Tasks; class Probe { Task Park(CancellationToken stop) => Task.Delay(Timeout.Infinite, stop); }",
        "Probe.cs" )]
    [InlineData( "Services", "using System.Threading; class Probe { bool Poll(WaitHandle handle) => handle.WaitOne(System.TimeSpan.Zero); }", "Probe.cs" )]
    [InlineData( "Platform.Wayland",
        "class Probe { [System.Runtime.InteropServices.DllImport(\"libc\")] static extern int poll(System.IntPtr fds, nuint count, int timeout); " +
        "int Block() => poll(default, 0, -1); }", "Probe.cs" )]
    [InlineData( "Services", "using System.Threading; class Probe { bool Stop(Timer timer) => timer.Change(Timeout.Infinite, Timeout.Infinite); }",
        "Probe.cs" )]
    [InlineData( "Services", "using System.Threading; class Probe { bool Paused(Timer timer) => timer.Change(Timeout.Infinite, 1000); }", "Probe.cs" )]
    [InlineData( "App", "using System; using System.Threading.Tasks; class Probe { Task Yield() => Task.Delay(default(TimeSpan)); }", "Probe.cs" )]
    [InlineData( "App",
        "using System; using System.Threading; class Probe { bool Rearm(ITimer timer) => timer.Change(TimeSpan.FromSeconds(1), Timeout.InfiniteTimeSpan); }",
        "Probe.cs" )]
    public void AllowedUsesAndNonCodeTextAreAccepted( string project, string source, string path )
    {
        var (compilation, tree) = Compile( source, path );
        Assert.Empty( ArchitectureRules.SourceViolations( project, compilation, tree ) );
    }

    [Fact]
    public void SdkImplicitUsingsCannotHideAForbiddenFileCall( )
    {
        var directory = Directory.CreateTempSubdirectory( "architecture-global-usings-" );
        try
        {
            File.WriteAllText( Path.Combine( directory.FullName, "Probe.cs" ), "class Probe { string Read()=>File.ReadAllText(\"x\"); }" );
            var generated = Directory.CreateDirectory( Path.Combine( directory.FullName, "obj", "Release", "net11.0" ) );
            File.WriteAllText( Path.Combine( generated.FullName, "Probe.GlobalUsings.g.cs" ), "global using System.IO;" );

            string[] arguments = ["/target:library", "/nostdlib+", "Probe.cs", "obj/Release/net11.0/Probe.GlobalUsings.g.cs", .. ReferenceArguments];
            var compilation = ProjectModel.Create( "Domain", directory.FullName, arguments );
            var errors = compilation.SyntaxTrees.SelectMany( tree => ArchitectureRules.SourceViolations( "Domain", compilation, tree ) );

            Assert.Contains( errors, error => error.Contains( "System.IO.File", StringComparison.Ordinal ) );
        }
        finally
        {
            directory.Delete( true );
        }
    }

    internal static (Compilation, SyntaxTree) Compile( string source, string path )
    {
        var tree = CSharpSyntaxTree.ParseText( source, path: path );
        var compilation = CSharpCompilation.Create( "ArchitectureFixture", [tree], RuntimeReferences,
            new CSharpCompilationOptions( OutputKind.DynamicallyLinkedLibrary ) );

        Assert.Empty( compilation
            .GetDiagnostics( )
            .Where( diagnostic => diagnostic.Severity == DiagnosticSeverity.Error ) );

        return (compilation, tree);
    }
}
