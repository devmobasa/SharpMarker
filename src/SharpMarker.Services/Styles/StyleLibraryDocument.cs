using SharpMarker.Config;

namespace SharpMarker.Services.Styles;

/// <summary>
/// The editable style library of the Configurator, without any UI. Edits are compared by value, saves carry the version that was
/// loaded, and a failed save keeps every edit. Validation problems are reported through <see cref="StatusInfo"/>, never thrown. It is the
/// style library's <see cref="SettingsDocument{T}"/>.
/// </summary>
public sealed class StyleLibraryDocument( StyleLibraryStore store )
{
    private readonly SettingsDocument<StyleLibrary> _document = new( new StyleLibraryDocumentPolicy( store ) );

    /// <summary>The file changed since it was loaded, so the last save was refused; the edits are retained.</summary>
    public bool SaveConflict => _document.SaveConflict;

    /// <summary>The file exists but cannot be read; saving needs an explicit replacement.</summary>
    public bool BrokenFile => _document.BrokenFile;

    /// <summary>
    /// How many times the document took its content from the file: each load, reload and discard, counted in the step that replaces the
    /// library, so a control made for the library before can tell that it no longer shows what the document holds.
    /// </summary>
    public long Loads => _document.Loads;

    public StyleLibrary Library => _document.Value;

    /// <summary>Whether the edited library differs by value from the last loaded or saved one; an edit undone by hand is clean again.</summary>
    public bool Dirty => _document.Dirty;

    public DocumentStatus StatusInfo => _document.Status;

    public string WritePath { get; } = store.WritePath;

    public Task LoadAsync( ) => ReloadAsync( );

    /// <summary>Reads the file again. Unsaved edits are kept unless <paramref name="discard"/> is set.</summary>
    public Task<bool> ReloadAsync( bool discard = false ) => _document.ReloadAsync( discard );

    public void Update( Func<StyleLibrary, StyleLibrary> change ) => _document.Update( change );

    public Task<bool> SaveAsync( bool overwrite = false, bool replaceBrokenFile = false ) => _document.SaveAsync( overwrite, replaceBrokenFile );
}

/// <summary>
/// How the style library document reads, checks and writes its file. A missing file loads the built-in library; a file that cannot be read
/// is broken unless it has a newer schema, which no save replaces. A save checks the library as the store would refuse it. Every status is
/// marked as the style library's.
/// </summary>
file sealed class StyleLibraryDocumentPolicy( StyleLibraryStore store ) : ISettingsDocumentPolicy<StyleLibrary>
{
    public StyleLibrary Initial => StyleLibrary.BuiltIns;

    public byte[] Canonical( StyleLibrary value ) => StyleLibraryFingerprint.Canonical( value );

    public StyleLibrary Normalize( StyleLibrary edited ) => edited;

    public Task<DocumentFile<StyleLibrary>> LoadAsync( ) => Task.Run( ( ) => Taken( store.Load( ) ) );

    public DocumentStatus? Validate( StyleLibrary value )
    {
        var problem = StyleLibraryStore.Problem( value );

        if ( problem is null )
        {
            return null;
        }

        return State( DocumentStatusKind.ValidationFailed, SettingsError.InvalidValue ) with
        {
            Validation = problem.Kind,
            ExpectedSlots = problem.ExpectedSlots
        };
    }

    public SettingsWriteResult Save( StyleLibrary value, SettingsVersion expected ) => store.Save( value, expected );

    public DocumentStatus Status( DocumentStatusKind kind, SettingsError? error = null ) => State( kind, error );

    private static DocumentFile<StyleLibrary> Taken( SettingsReadResult<StyleLibrary> read )
    {
        var library = read.Value ?? StyleLibrary.BuiltIns;

        return new( library, read.Version, LoadedStatus( read ) ) { Unsupported = UnsupportedRefusal( read ), Broken = BrokenRefusal( read ) };
    }

    private static DocumentStatus LoadedStatus( SettingsReadResult<StyleLibrary> read ) => read.Error switch
    {
        null or SettingsError.NotFound => State( DocumentStatusKind.Loaded ),
        SettingsError.UnsupportedSchema => State( DocumentStatusKind.UnsupportedSchema, read.Error ),
        _ => State( DocumentStatusKind.ReadFailed, read.Error )
    };

    private static DocumentStatus? UnsupportedRefusal( SettingsReadResult<StyleLibrary> read ) => read.Error switch
    {
        SettingsError.UnsupportedSchema => State( DocumentStatusKind.UnsupportedSchema, read.Error ) with { IsWrite = true },
        _ => null
    };

    private static DocumentStatus? BrokenRefusal( SettingsReadResult<StyleLibrary> read ) => read.Error switch
    {
        null or SettingsError.NotFound or SettingsError.UnsupportedSchema => null,
        _ => State( DocumentStatusKind.WriteBlocked, read.Error ) with { IsWrite = true }
    };

    private static DocumentStatus State( DocumentStatusKind kind, SettingsError? error = null ) =>
        new( kind, error ) { IsStyleLibrary = true };
}
