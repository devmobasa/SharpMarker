using System.Collections.Immutable;
using SharpMarker.Config;
using SharpMarker.Domain;
using SharpMarker.Interaction;
using SharpMarker.Services.Images;
using SharpMarker.Services.Persistence;

namespace SharpMarker.Desktop;

internal sealed partial class PreviewSessionFiles
{
    internal string? ClearRefusal( string? requestedPath, string? displayedPath )
    {
        if ( !SessionStore.PathComparer.Equals( requestedPath, ActivePath ) )
        {
            return "The active file changed while saving. Choose Clear again to clear the new file.";
        }

        if ( !SessionStore.PathComparer.Equals( displayedPath ?? DefaultPath, ActivePath ) )
        {
            return "The active file does not match the displayed drawing. Reopen the drawing you want to clear.";
        }

        if ( IsRecoveredNamed )
        {
            return "To clear the saved drawing, reopen it first. Your recovered changes are still available.";
        }

        return null;
    }

    private static SessionOperationResult RunAdditionalAction( SessionOperations operations, SessionStore? source, StoredSession snapshot,
        SessionFileAction action, string destination, Session? initial, CancellationToken stop, Size2? canvas,
        IReadOnlyDictionary<AssetId, byte[]> pending )
    {
        if ( action == SessionFileAction.Info )
        {
            return new( null );
        }

        if ( action == SessionFileAction.Home )
        {
            var opened = operations.Open( destination );
            if ( opened.LoadError == LoadError.NotFound )
            {
                return operations.Create( destination, initial: initial );
            }

            return opened;
        }

        if ( action == SessionFileAction.Sanitized )
        {
            var size = canvas ?? new Size2( PreviewSizes.Width, PreviewSizes.Height );
            using var assets = new PreviewAssetSnapshot( snapshot.Retain( ), pending.ToImmutableDictionary( ) );
            var copy = SanitizedCopyService.Prepare( snapshot.Session, size, id => assets.Read( id, stop ), stop );
            stop.ThrowIfCancellationRequested( );

            return operations.Create( destination, initial: copy.Session, newAssets: copy.Assets );
        }

        if ( source is null )
        {
            throw new InvalidOperationException( "This operation requires the active drawing file." );
        }

        var saved = operations.SaveOrConflict( source, snapshot, pending );
        if ( !saved.Success || saved.ConflictCopy )
        {
            return saved with { Error = saved.Error ?? SessionOperationError.SourceChanged };
        }

        var active = saved.Active!;
        if ( action == SessionFileAction.Rename )
        {
            var renamed = operations.Rename( source, active.Value, destination );
            if ( renamed.Success )
            {
                active.Value.Dispose( );

                return renamed;
            }

            renamed.Active?.Value.Dispose( );

            return renamed with { Active = active };
        }

        return SessionClearing.ClearInPlace( source, saved, initial, operations, operations ).Result;
    }

    private static SessionFileSummary InspectSession( string path )
    {
        using var store = new SessionStore( path );
        using var inspection = store.InspectSaved( );
        var summary = new SessionFileSummary( Path.GetFileNameWithoutExtension( path ), inspection.PrimaryBytes, inspection.BackupBytes )
        {
            State = FileState( inspection.State ),
            RootMissing = inspection.Primary.Error == LoadError.NotFound,
            Reason = inspection.Error?.ToString( ) ?? "",
            ImageBytes = inspection.ImageBytes,
            MissingImages = inspection.MissingImages
        };

        if ( inspection.Summary is not { } stored )
        {
            return summary;
        }

        var document = stored.Session.Document;

        return summary with
        {
            Boards = document.Boards.Length,
            Pages = document.Scenes.Length,
            Shapes = document.Scenes.Sum( page => page.Shapes.Length ),
            History = stored.Session.Histories.Values.Any( history => !history.Undo.IsEmpty || !history.Redo.IsEmpty ),
            SavedAtUtc = stored.SavedAtUtc
        };
    }

    private static SavedFileState FileState( SavedSessionState state ) => state switch
    {
        SavedSessionState.Saved => SavedFileState.Saved,
        SavedSessionState.BackupOnly => SavedFileState.BackupOnly,
        SavedSessionState.Unreadable => SavedFileState.Unreadable,
        _ => SavedFileState.NoFile
    };

    private string Destination( SessionFileAction? action, string? target, string activePath, string defaultPath )
    {
        if ( action is SessionFileAction.ForgetRecent or SessionFileAction.Info or SessionFileAction.Clear or SessionFileAction.RemoveDamagedCopies )
        {
            return activePath;
        }

        if ( action == SessionFileAction.Home )
        {
            return defaultPath;
        }

        if ( action is null or SessionFileAction.Open )
        {
            return SessionStore.ResolvePath( target ?? activePath );
        }

        if ( !IsValidName( target ) )
        {
            throw new ArgumentException( $"Enter a session name of 1–{MaximumNameCharacters} characters without path separators or control characters." );
        }

        return SessionStore.ResolvePath( Path.Combine( Paths.SessionsDirectory, $"{target}.{PreviewSessionFileNames.Extension}" ) );
    }

    private const int MaximumNameCharacters = 64;

    private static bool IsValidName( string? name ) => name is { Length: >= 1 and <= MaximumNameCharacters } &&
        name is not (StorageNames.CurrentDirectory or PreviewSessionFileNames.ParentDirectory) && !name.Any( char.IsControl ) &&
        name.IndexOfAny( ['/', '\\'] ) < 0;

    internal static ImmutableArray<RecentSessionItem> Recent( SessionCatalogue catalogue ) => catalogue
        .Load( ).Entries
        .Select( item => new RecentSessionItem( item.Entry.DisplayName, item.Entry.Path, item.Missing ) )
        .ToImmutableArray( );

    internal static string? DrawingPathAfter( string? activePath, string? currentPath, string defaultPath )
    {
        if ( OperatingSystem.IsWindows( ) && SessionStore.PathComparer.Equals( activePath, defaultPath ) )
        {
            return null;
        }

        return activePath ?? currentPath;
    }

    private sealed class NoopLease : IDisposable
    {
        internal static readonly NoopLease Instance = new( );

        public void Dispose( )
        {
        }
    }
}
