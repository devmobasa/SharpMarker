using System.Globalization;
using SharpMarker.Config;

namespace SharpMarker.Configurator;

/// <summary>Selected text for structured configuration and style-library document statuses.</summary>
public abstract partial class DocumentText
{
    public abstract string Loading { get; }

    public abstract string Loaded { get; }

    public abstract string Unsaved { get; }

    public abstract string Saved { get; }

    public abstract string SavedSnapshot { get; }

    public abstract string ReloadBlocked { get; }

    public abstract string ReloadSuperseded { get; }

    public abstract string ConfigLoadRequired { get; }

    public abstract string StylesLoadRequired { get; }

    public abstract string StylesUnsupportedRead { get; }

    public abstract string StylesUnsupportedWrite { get; }

    public abstract string UnsupportedLibrary { get; }

    public abstract string InvalidPreset { get; }

    public abstract string InvalidPalette { get; }

    public abstract string InvalidSlot { get; }

    public abstract string InvalidPolygonDefaults { get; }

    public abstract string InvalidToolSnapshot { get; }
}

public sealed partial class EnglishDocumentText : DocumentText
{
    public EnglishDocumentText( Func<string, string>? transform = null )
    {
        transform ??= static value => value;
        Loading = transform( "Loading" );
        Loaded = transform( "Loaded" );
        Unsaved = transform( "Unsaved edits" );
        Saved = transform( "Saved" );
        SavedSnapshot = transform( "Saved snapshot · newer edits remain" );
        ReloadBlocked = transform( "Save or discard edits before reloading" );
        ReloadSuperseded = transform( "Reload left newer edits untouched" );
        ConfigLoadRequired = transform( "Load the configuration before saving" );
        StylesLoadRequired = transform( "Load the style library before saving" );
        StylesUnsupportedRead = transform( "Cannot read the style library · use a compatible app version" );
        StylesUnsupportedWrite = transform( "Cannot replace the style library with a newer schema; use a compatible app version" );
        UnsupportedLibrary = transform( "Unsupported or empty style library." );
        InvalidPreset = transform( "Invalid style preset." );
        InvalidPalette = transform( "Invalid colour palette." );
        InvalidSlot = transform( "Invalid preset slot." );
        InvalidPolygonDefaults = transform( "Invalid polygon defaults. (Parameter 'Polygon')" );
        InvalidToolSnapshot = transform( "Invalid tool snapshot." );
        InitializeMessages( transform );
        _issueSeparator = transform( "; " );
        Notices = new EnglishConfigurationNoticesText( transform );
    }

    public override string Loading { get; }

    public override string Loaded { get; }

    public override string Unsaved { get; }

    public override string Saved { get; }

    public override string SavedSnapshot { get; }

    public override string ReloadBlocked { get; }

    public override string ReloadSuperseded { get; }

    public override string ConfigLoadRequired { get; }

    public override string StylesLoadRequired { get; }

    public override string StylesUnsupportedRead { get; }

    public override string StylesUnsupportedWrite { get; }

    public override string UnsupportedLibrary { get; }

    public override string InvalidPreset { get; }

    public override string InvalidPalette { get; }

    public override string InvalidSlot { get; }

    public override string InvalidPolygonDefaults { get; }

    public override string InvalidToolSnapshot { get; }
}
