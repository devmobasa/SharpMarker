using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

/// <summary>
/// The names a session root has beside it, made in one place: its rotation backup, its writer and live-session locks, a copy's admission
/// journal, the copies set aside as damaged, unfinished writes, and the image folders with what they hold. The recognizers accept exactly the
/// names the writers make.
/// </summary>
internal readonly record struct SessionFiles( string Root )
{
    /// <summary>An image's file name is its SHA-256 in hexadecimal, as <see cref="Domain.AssetId"/> holds it.</summary>
    private const int AssetNameCharacters = 64;

    /// <summary>The unique part of a temporary name: a GUID in its compact format.</summary>
    private const int TemporaryIdCharacters = 32;

    /// <summary>The session directory the root, its backup and its image folders are in.</summary>
    public string Directory => Path.GetDirectoryName( Root )!;

    public string Name => Path.GetFileName( Root );

    public string Backup => Root + StorageNames.BackupSuffix;

    /// <summary>The lock a reader or writer holds for one short transaction.</summary>
    public string WriterLock => Root + ConfigTokens.PathNames.Lock;

    /// <summary>The lock a live session or an offline mutation holds for as long as it owns the session.</summary>
    public string LiveLock => Root + LocalNames.LiveLock;

    public string CopyJournal => Root + LocalNames.CopyJournal;

    /// <summary>The image folder a root names when it names none of its own: the root's name with the folder extension.</summary>
    public string DefaultAssetsDir => Path.GetFileNameWithoutExtension( Root ) + ConfigTokens.StorageNames.Assets;

    /// <summary>
    /// An image folder only the session <paramref name="id"/> uses, for a root whose usual folder belongs to another file: the start of the
    /// root's name with the id.
    /// </summary>
    public string OwnAssetsDir( Guid id )
    {
        var stem = DocumentNames.Prefix( Path.GetFileNameWithoutExtension( Root ), LocalNames.OwnFolderStemCharacters );

        return $"{stem}-{id.ToString( ConfigTokens.GuidFormats.Compact )}{ConfigTokens.StorageNames.Assets}";
    }

    /// <summary>The copies of the root and of its backup set aside as damaged.</summary>
    public string DamagedPattern => Name + LocalNames.Any + StorageNames.Damaged + LocalNames.Any;

    /// <summary>The unfinished writes named after the root, as publication and the backup link name them.</summary>
    public string TemporaryPattern => Name + ConfigTokens.StorageNames.Tmp + LocalNames.Any;

    public string AssetFolder( string assetsDir ) => Path.Combine( Directory, assetsDir );

    /// <summary>Whether the root or its backup is present, as any kind of file.</summary>
    public bool RootOrBackupExists( ) => NativeFiles.Exists( Root ) || NativeFiles.Exists( Backup );

    public bool HasDamagedCopies( ) => DamagedCopies( ).Length > 0;

    public string[] DamagedCopies( ) => System.IO.Directory.GetFiles( Directory, DamagedPattern );

    /// <summary>Whether <paramref name="name"/> is an unfinished write of the root, as publication names it.</summary>
    public bool IsTemporary( string name ) => IsTemporary( name, Name );

    /// <summary>A new name to set the file at <paramref name="path"/> aside under, beside it, when it does not read.</summary>
    public static string DamagedCopy( string path ) => path +
                                                       StorageNames.Damaged +
                                                       Guid
                                                           .NewGuid( )
                                                           .ToString( ConfigTokens.GuidFormats.Compact );

    /// <summary>The marker that names the session an image folder belongs to.</summary>
    public static string OwnerMarker( string folder ) => Path.Combine( folder, ConfigTokens.PathNames.Owner );

    public static bool IsOwnerMarker( string name ) => name == ConfigTokens.PathNames.Owner;

    public static bool IsAssetFile( string name ) => name.Length == AssetNameCharacters && name.All( char.IsAsciiHexDigit );

    /// <summary>An image still being written: its hash, the temporary token and any hexadecimal rest.</summary>
    public static bool IsAssetTemporary( string name ) => name.Length > AssetNameCharacters + ConfigTokens.StorageNames.Tmp.Length &&
                                                          name[AssetNameCharacters..]
                                                              .StartsWith( ConfigTokens.StorageNames.Tmp, StringComparison.Ordinal ) &&
                                                          name[..AssetNameCharacters]
                                                              .All( char.IsAsciiHexDigit ) &&
                                                          name[(AssetNameCharacters + ConfigTokens.StorageNames.Tmp.Length)..]
                                                              .All( char.IsAsciiHexDigit );

    public static bool IsOwnerTemporary( string name ) => IsTemporary( name, ConfigTokens.PathNames.Owner );

    /// <summary>Whether <paramref name="name"/> is an unfinished write of the file named <paramref name="stem"/>.</summary>
    private static bool IsTemporary( string name, string stem ) =>
        name.StartsWith( stem + ConfigTokens.StorageNames.Tmp, StringComparison.Ordinal ) &&
        name.Length == stem.Length + ConfigTokens.StorageNames.Tmp.Length + TemporaryIdCharacters &&
        name[(stem.Length + ConfigTokens.StorageNames.Tmp.Length)..]
            .All( char.IsAsciiHexDigit );
}

file static class LocalNames
{
    internal const int OwnFolderStemCharacters = 20;

    internal const string Any = "*";

    internal const string CopyJournal = ".copy";

    internal const string LiveLock = ".active.lock";
}
