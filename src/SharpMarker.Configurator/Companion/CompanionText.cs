namespace SharpMarker.Configurator;

public abstract class CompanionText
{
    public abstract string AboutTitle { get; }

    /// <summary>The About tagline for the desktop this build runs on: Windows, macOS, or else Wayland.</summary>
    public string AboutTagline => OperatingSystem.IsWindows( ) ? WindowsTagline : OperatingSystem.IsMacOS( ) ? MacTagline : WaylandTagline;

    /// <summary>The About tagline on a Wayland desktop.</summary>
    public abstract string WaylandTagline { get; }

    /// <summary>The About tagline on Windows.</summary>
    public abstract string WindowsTagline { get; }

    /// <summary>The About tagline on macOS.</summary>
    public abstract string MacTagline { get; }

    public abstract string OpenSession { get; }

    public abstract string ChooseImage { get; }

    public abstract string SessionPickerTitle { get; }

    public abstract string ImagePickerTitle { get; }

    public abstract string SessionFilter { get; }

    public abstract string ImageFilter { get; }

    public abstract string ChooseOneFile { get; }

    public abstract string NonLocalFile { get; }
}

public sealed class EnglishCompanionText : CompanionText
{
    public EnglishCompanionText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        AboutTitle = transform( "About Wayscriber" );
        WaylandTagline = transform( "Screen annotation for Wayland" );
        WindowsTagline = transform( "Screen annotation for Windows" );
        MacTagline = transform( "Screen annotation for macOS" );
        OpenSession = transform( "Open Wayscriber session" );
        ChooseImage = transform( "Choose image" );
        SessionPickerTitle = transform( "Wayscriber session picker" );
        ImagePickerTitle = transform( "Wayscriber PNG picker" );
        SessionFilter = transform( "Wayscriber sessions" );
        ImageFilter = transform( "PNG and JPEG images" );
        ChooseOneFile = transform( "Choose exactly one local file" );
        NonLocalFile = transform( "The selected file is not local" );
    }

    public override string AboutTitle { get; }

    public override string WaylandTagline { get; }

    public override string WindowsTagline { get; }

    public override string MacTagline { get; }

    public override string OpenSession { get; }

    public override string ChooseImage { get; }

    public override string SessionPickerTitle { get; }

    public override string ImagePickerTitle { get; }

    public override string SessionFilter { get; }

    public override string ImageFilter { get; }

    public override string ChooseOneFile { get; }

    public override string NonLocalFile { get; }
}
