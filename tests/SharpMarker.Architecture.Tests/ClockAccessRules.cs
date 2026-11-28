using System.Collections.Immutable;
using System.Globalization;
using Microsoft.CodeAnalysis;
using Microsoft.CodeAnalysis.CSharp.Syntax;
using Microsoft.CodeAnalysis.Operations;

namespace SharpMarker.Architecture.Tests;

/// <summary>
/// Time comes from an injected <see cref="TimeProvider"/> (spec 03 §3), so tests can drive it. Production code reads the system clock
/// itself only in a composition root, which hands that clock to what it builds, and in the files that already did so when this rule
/// came. That second list may only shrink: a file is taken off it once it is given a clock, and a new direct read anywhere fails.
/// </summary>
internal static class ClockAccessRules
{
    /// <summary>Where a process starts: the program, and the application it composes.</summary>
    internal static readonly string[] CompositionRoots =
    [
        "src/SharpMarker.App/CommandLine/Program.cs",
        "src/SharpMarker.App/Overlay/ActiveApplication.cs",
        "src/SharpMarker.Configurator/Program.cs"
    ];

    /// <summary>Direct reads that predate this rule, most of them a constructor's default clock; each is still to be given one.</summary>
    internal static readonly string[] Remaining =
    [
        "src/SharpMarker.Config/Settings/ConfigBackups.cs",
        "src/SharpMarker.Config/Settings/ConfigurationWatcher.cs",
        "src/SharpMarker.Configurator/Settings/Spotlight/SpotlightClock.cs",
        "src/SharpMarker.Configurator/Settings/Fields/CaptureTemplateField.cs",
        "src/SharpMarker.Domain/Documents/Documents.cs",
        "src/SharpMarker.Platform.Wayland/Frames/CadenceTrace.cs",
        "src/SharpMarker.Platform.Wayland/Input/DialogKeyboardClaim.cs",
        "src/SharpMarker.Platform.Wayland/Shell/OverlaySurface.cs",
        "src/SharpMarker.Services/Capture/CaptureDeliveryService.cs",
        "src/SharpMarker.Services/Capture/PortalCaptureService.cs",
        "src/SharpMarker.Services/Capture/PortalColorPicker.cs",
        "src/SharpMarker.Services/Capture/ReplayExportService.cs",
        "src/SharpMarker.Services/Capture/ZoomCaptureService.cs",
        "src/SharpMarker.Services/Diagnostics/DoctorReadings.cs",
        "src/SharpMarker.Services/Diagnostics/DoctorSystem.cs",
        "src/SharpMarker.Services/Images/PortalFileChooser.cs",
        "src/SharpMarker.Services/Images/SanitizedCopyService.cs",
        "src/SharpMarker.Services/Persistence/SessionLibrary.cs",
        "src/SharpMarker.Services/Persistence/SessionOperations.cs",
        "src/SharpMarker.Services/Persistence/SessionStore.cs",
        "src/SharpMarker.Services/Portals/PortalFolderOpener.cs",
        "src/SharpMarker.Services/Previews/StylePreviewRenderer.Pills.cs",
        "src/SharpMarker.Services/Recording/ScreenRecording.cs",
        "src/SharpMarker.Services/Shortcuts/GlobalShortcuts.cs",
        "src/SharpMarker.Services/Styles/StyleLibraryWatcher.cs"
    ];

    /// <summary>
    /// Waits and timeouts on the system clock, whatever clock the code was given: the files that started one when this rule came. Like
    /// <see cref="Remaining"/>, the list may only shrink. Most of these time a real process, socket, bus or compositor, which a test clock
    /// cannot drive; Settings' dispatcher timers have no injected clock yet; the decode slot's semaphore waits are synchronous and have no
    /// clocked form; and the shutdown wait keeps its last budget off the thread pool's timers on purpose.
    /// </summary>
    internal static readonly string[] RemainingTimers =
    [
        "src/SharpMarker.App/Overlay/ActiveApplication.Effects.cs",
        "src/SharpMarker.App/Work/ImageDecodeSlot.cs",
        "src/SharpMarker.Foundation/Time/ShutdownWait.cs",
        "src/SharpMarker.Config/Storage/NativeFiles.Locking.cs",
        "src/SharpMarker.Configurator/About/AboutWindow.Layout.cs",
        "src/SharpMarker.Configurator/Settings/Controls/ChromePreviewRow.cs",
        "src/SharpMarker.Configurator/Settings/Window/EditorWindow.Pages.cs",
        "src/SharpMarker.Configurator/Settings/Pages/Diagnostics/DiagnosticsPage.Performance.cs",
        "src/SharpMarker.Configurator/Settings/Pages/Diagnostics/DiagnosticsPage.Rows.cs",
        "src/SharpMarker.Configurator/Settings/Pages/ShortcutSettingsActions.cs",
        "src/SharpMarker.Configurator/Settings/Spotlight/SpotlightClock.cs",
        "src/SharpMarker.Platform.Mac/MacRecordingFinalization.cs",
        "src/SharpMarker.Platform.Mac/MacScreenCaptureBackend.RecordingStream.cs",
        "src/SharpMarker.Platform.Wayland/Interop/PosixInterop.cs",
        "src/SharpMarker.Services/ActivationListener.cs",
        "src/SharpMarker.Services/ActivationListener.Diagnostics.cs",
        "src/SharpMarker.Services/Portals/PortalMotionPreference.Appearance.cs",
        "src/SharpMarker.Services/Portals/PortalMotionPreference.cs",
        "src/SharpMarker.Services/Portals/PortalRequest.cs",
        "src/SharpMarker.Services/Processes/DesktopHelper.cs",
        "src/SharpMarker.Services/Processes/ProcessRunner.cs",
        "src/SharpMarker.Services/Recording/ScreenRecording.cs",
        "src/SharpMarker.Services/Shortcuts/GlobalShortcuts.cs",
        "src/SharpMarker.Services/Shortcuts/HyprlandBinds.cs",
        "src/SharpMarker.Services/Shortcuts/HyprlandEvents.cs",
        "src/SharpMarker.Services/Shortcuts/SessionLockWatch.cs",
        "src/SharpMarker.Services/Tray/StatusNotifierTray.cs",
        "src/SharpMarker.Services/Updates/ReleaseFeedClient.cs"
    ];

    /// <summary>The ways to read the system clock directly, as source text, for finding entries that no longer read it.</summary>
    internal static readonly string[] Reads = ["TimeProvider.System", "DateTime.Now", "DateTime.UtcNow", "DateTimeOffset.Now", "DateTimeOffset.UtcNow"];

    /// <summary>Words that mark a length parameter as a wait, matched in any case anywhere in its name.</summary>
    private static readonly string[] WaitWords = ["timeout", "delay", "dueTime", "period", "interval"];

    /// <summary><c>DateTime.Now</c>, <c>DateTime.UtcNow</c>, <c>DateTimeOffset.Now</c>, <c>DateTimeOffset.UtcNow</c> or <c>TimeProvider.System</c>.</summary>
    internal static bool IsClockRead( ISymbol symbol ) => symbol is IPropertySymbol { IsStatic: true } property && IsClockProperty( property );

    internal static bool MayReadTheClock( string path )
    {
        var normalized = path.Replace( '\\', '/' );

        return CompositionRoots
            .Concat( Remaining )
            .Any( allowed => normalized == allowed || normalized.EndsWith( "/" + allowed, StringComparison.Ordinal ) );
    }

    /// <summary>
    /// The method a call at <paramref name="node"/> waits or times out with on the system clock, or <c>null</c>. That is a method of
    /// <c>System.Threading</c>, <c>System.Threading.Tasks</c> or <c>Avalonia.Threading</c>, or a native import, given a timeout, delay,
    /// due time, period or interval: <c>Task.Delay</c>, <c>CancelAfter</c>, a timed <c>WaitAsync</c>, <c>Wait</c> or <c>WaitOne</c>, a
    /// timer, <c>Thread.Sleep</c>, <c>DispatcherTimer.RunOnce</c>, <c>poll</c> and the rest; and making any system timer. A
    /// call that also takes a <see cref="TimeProvider"/> waits on that clock, and a constant infinite or zero wait starts no timer, except
    /// where <see cref="IsZeroAWait"/> says zero still waits. <c>CancelAfter</c> counts on any source, since the call cannot tell which clock its source
    /// has: Foundation's <c>Deadline</c> restarts a budget on the injected clock.
    /// </summary>
    internal static IMethodSymbol? SystemTimer( SemanticModel model, SyntaxNode node )
    {
        if ( node is not (InvocationExpressionSyntax or BaseObjectCreationExpressionSyntax) )
        {
            return null;
        }

        var operation = model.GetOperation( node );
        if ( operation is IInvocationOperation call && IsSystemWait( call.TargetMethod, call.Arguments ) )
        {
            return call.TargetMethod;
        }

        if ( operation is IObjectCreationOperation { Constructor: { } constructor } creation && IsSystemWait( constructor, creation.Arguments ) )
        {
            return constructor;
        }

        return null;
    }

    internal static bool MayUseASystemTimer( string path )
    {
        var normalized = path.Replace( '\\', '/' );

        return RemainingTimers.Any( allowed => normalized == allowed || normalized.EndsWith( "/" + allowed, StringComparison.Ordinal ) );
    }

    /// <summary>Whether <paramref name="tree"/> starts a wait or timeout on the system clock anywhere.</summary>
    internal static bool UsesASystemTimer( Compilation compilation, SyntaxTree tree )
    {
        var model = compilation.GetSemanticModel( tree );

        return tree
            .GetRoot( )
            .DescendantNodes( )
            .Any( node => SystemTimer( model, node ) is not null );
    }

    private static bool IsSystemWait( IMethodSymbol method, ImmutableArray<IArgumentOperation> arguments )
    {
        if ( IsWaitingTimer( method ) )
        {
            return true;
        }

        if ( !(IsThreadingType( method.ContainingType ) || IsNativeImport( method )) || TakesAClock( method ) || IsClockedTimer( method ) )
        {
            return false;
        }

        return IsTimedWait( arguments, IsZeroAWait( method ) );
    }

    /// <summary>An <c>ITimer</c>'s own methods: the clock that made the timer runs it, so changing it waits on that clock.</summary>
    private static bool IsClockedTimer( IMethodSymbol method ) => method.ContainingType.ToDisplayString( ) == "System.Threading.ITimer";

    /// <summary>
    /// Where zero still goes through the system's timer queue: <c>CancelAfter</c> on a source built without a clock cancels later, on the
    /// thread pool; a registered wait with a zero timeout, unsafe or not, keeps timing out; and a system timer's <c>Change</c> queues its
    /// callback even when it is due at once. Elsewhere zero does not wait.
    /// </summary>
    private static bool IsZeroAWait( IMethodSymbol method ) =>
        method.Name is "CancelAfter" or "RegisterWaitForSingleObject" or "UnsafeRegisterWaitForSingleObject"
        || method.ContainingType.ToDisplayString( ) == "System.Threading.Timer";

    /// <summary>
    /// A timer of the system clock being made: <c>System.Threading.Timer</c>, <c>System.Timers.Timer</c> or Avalonia's
    /// <c>DispatcherTimer</c>. Making one counts whatever its first due time, since it can be started later, through <c>ITimer</c> too.
    /// </summary>
    private static bool IsWaitingTimer( IMethodSymbol method ) =>
        method.MethodKind == MethodKind.Constructor
        && method.ContainingType.ToDisplayString( ) is "System.Threading.Timer" or "System.Timers.Timer" or "Avalonia.Threading.DispatcherTimer";

    private static bool IsThreadingType( INamedTypeSymbol type ) =>
        type.ContainingNamespace.ToDisplayString( ) is "System.Threading" or "System.Threading.Tasks" or "Avalonia.Threading";

    private static bool IsNativeImport( IMethodSymbol method ) =>
        method.GetDllImportData( ) is not null || method.GetAttributes( ).Any( IsLibraryImport );

    private static bool IsLibraryImport( AttributeData attribute ) =>
        attribute.AttributeClass?.ToDisplayString( ) == "System.Runtime.InteropServices.LibraryImportAttribute";

    private static bool TakesAClock( IMethodSymbol method ) => method.Parameters.Any( parameter => parameter.Type.ToDisplayString( ) == "System.TimeProvider" );

    /// <summary>
    /// Whether the call waits a finite time. A timer's due time decides alone: an infinite one leaves the timer stopped whatever its period,
    /// and a finite one arms it, as zero does where <see cref="IsZeroAWait"/> says so.
    /// </summary>
    private static bool IsTimedWait( ImmutableArray<IArgumentOperation> arguments, bool zeroIsAWait )
    {
        var due = LengthOf( arguments, "dueTime" );
        if ( due is not null )
        {
            return IsWaiting( due.Value, zeroIsAWait );
        }

        return arguments.Any( argument => IsWaitArgument( argument ) && IsWaiting( LengthOf( argument.Value ), zeroIsAWait ) );
    }

    private static bool IsWaitArgument( IArgumentOperation argument ) => argument.Parameter is { } parameter && IsWaitLength( parameter );

    private static bool IsWaiting( WaitLength length, bool zeroIsAWait ) => length == WaitLength.Finite || zeroIsAWait && length == WaitLength.Zero;

    private static WaitLength? LengthOf( ImmutableArray<IArgumentOperation> arguments, string name )
    {
        var named = arguments.FirstOrDefault( candidate => IsLengthArgument( candidate, name ) );

        return named is null ? null : LengthOf( named.Value );
    }

    private static bool IsLengthArgument( IArgumentOperation argument, string name ) =>
        argument.Parameter is { } parameter && parameter.Name == name && IsLengthType( parameter.Type );

    /// <summary>
    /// A length parameter whose name says it is a wait: one that names a timeout, delay, due time, period or interval, as
    /// <c>millisecondsTimeout</c>, <c>millisecondsTimeOutInterval</c> or a native <c>timeoutMilliseconds</c> do.
    /// </summary>
    private static bool IsWaitLength( IParameterSymbol parameter ) =>
        IsLengthType( parameter.Type ) && WaitWords.Any( word => parameter.Name.Contains( word, StringComparison.OrdinalIgnoreCase ) );

    private static bool IsLengthType( ITypeSymbol type ) =>
        type.SpecialType is SpecialType.System_Int32 or SpecialType.System_UInt32 or SpecialType.System_Int64 or SpecialType.System_Double
        || type.ToDisplayString( ) == "System.TimeSpan";

    /// <summary>
    /// How long a wait's value is: <c>-1</c>, <c>Timeout.Infinite</c>, <c>Timeout.UnsignedInfinite</c> and <c>Timeout.InfiniteTimeSpan</c>
    /// are infinite, <c>0</c>, <c>default</c> and <c>TimeSpan.Zero</c> are zero, and anything else is finite. Conversions are looked
    /// through until a constant shows, so a constant the compiler folded keeps its folded value.
    /// </summary>
    private static WaitLength LengthOf( IOperation value )
    {
        var current = value;
        while ( current is IConversionOperation conversion && !current.ConstantValue.HasValue )
        {
            current = conversion.Operand;
        }

        if ( current.ConstantValue is { HasValue: true, Value: { } constant } )
        {
            return LengthOf( Convert.ToDouble( constant, CultureInfo.InvariantCulture ) );
        }

        return current switch
        {
            IDefaultValueOperation => WaitLength.Zero,
            IFieldReferenceOperation { Field: var field } => LengthOf( field ),
            _ => WaitLength.Finite
        };
    }

    private static WaitLength LengthOf( double milliseconds ) => milliseconds switch
    {
        -1 or uint.MaxValue => WaitLength.Infinite,
        0 => WaitLength.Zero,
        _ => WaitLength.Finite
    };

    private static WaitLength LengthOf( IFieldSymbol field )
    {
        var name = field.ContainingType.ToDisplayString( ) + "." + field.Name;

        return name switch
        {
            "System.Threading.Timeout.InfiniteTimeSpan" => WaitLength.Infinite,
            "System.TimeSpan.Zero" => WaitLength.Zero,
            _ => WaitLength.Finite
        };
    }

    private static bool IsClockProperty( IPropertySymbol property ) => property.ContainingType.ToDisplayString( ) switch
    {
        "System.DateTime" or "System.DateTimeOffset" => property.Name is "Now" or "UtcNow",
        "System.TimeProvider" => property.Name == "System",
        _ => false
    };

    /// <summary>How long a wait is, as far as the source shows.</summary>
    private enum WaitLength
    {
        Finite,
        Zero,
        Infinite
    }
}
