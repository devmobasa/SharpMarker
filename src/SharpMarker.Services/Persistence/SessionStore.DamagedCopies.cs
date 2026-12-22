using System.Collections.Immutable;
using SharpMarker.Config.Storage;
using SharpMarker.Interaction.Sessions;
using ConfigTokens = global::SharpMarker.Config;

namespace SharpMarker.Services.Persistence;

public sealed partial class SessionStore
{
    private const int DamagedCopyIdCharacters = 32;

    /// <summary>Worker-side inspection that reports constructor or path failures without losing the warning.</summary>
    public static DamagedSessionCopies InspectDamagedCopies( string path )
    {
        try
        {
            using var store = new SessionStore( path, policy: SessionStorePolicy.Default );

            return store.InspectDamagedCopies( );
        }
        catch ( Exception error ) when ( IsIo( error ) || error is ArgumentException )
        {
            return new( path, [], ReadFailed: true );
        }
    }

    /// <summary>Lists only regular files with the exact names quarantine creates; look-alikes, links and directories stay outside the offer.</summary>
    public DamagedSessionCopies InspectDamagedCopies( )
    {
        lock ( Gate )
        {
            try
            {
                var copies = ImmutableArray.CreateBuilder<DamagedSessionCopy>( );
                var unverified = false;
                foreach ( var path in Files.DamagedCopies( ).Order( StringComparer.Ordinal ) )
                {
                    if ( IsDamagedCopyPath( path ) && NativeFiles.Identity( path ) is { } identity )
                    {
                        copies.Add( new( path, identity ) );
                        unverified |= !identity.CanTrust;
                    }
                }

                return new( Path, copies.ToImmutable( ), unverified );
            }
            catch ( DirectoryNotFoundException )
            {
                return new( Path, [] );
            }
            catch ( Exception error ) when ( IsIo( error ) || error is ArgumentException )
            {
                return new( Path, [], ReadFailed: true );
            }
        }
    }

    /// <summary>Checks every approved identity before deleting any; new or unapproved copies are left alone.</summary>
    internal (SessionOperationError? Error, StorageFailure? Failure) DeleteDamagedCopies( StoredSession saved, DamagedSessionCopies confirmed )
    {
        lock ( Gate )
        {
            try
            {
                using var lease = _operations.TryLock( Files.WriterLock );
                if ( lease is null )
                {
                    return (SessionOperationError.Locked, null);
                }

                if ( confirmed.ReadFailed || confirmed.SessionPath != Path || confirmed.Copies.IsDefaultOrEmpty || _roots.ReadPublished( saved ) is null )
                {
                    return (SessionOperationError.SourceChanged, null);
                }

                foreach ( var copy in confirmed.Copies )
                {
                    if ( !IsDamagedCopyPath( copy.Path ) || !copy.Identity.CanTrust || NativeFiles.Identity( copy.Path ) != copy.Identity )
                    {
                        return (SessionOperationError.SourceChanged, null);
                    }
                }

                // The current root must be durable before the last recovery bytes can go, even if an outside writer touched it.
                _operations.FlushDirectory( Files.Directory );
                foreach ( var copy in confirmed.Copies )
                {
                    if ( NativeFiles.Identity( copy.Path ) != copy.Identity )
                    {
                        return (SessionOperationError.SourceChanged, null);
                    }

                    _operations.Delete( copy.Path );
                }

                return ConfirmDamagedCopyDeletion( );
            }
            catch ( Exception error ) when ( IsIo( error ) || error is InvalidDataException or ArgumentException )
            {
                return (SessionOperationError.Io, StorageFailure.From( Path, error ));
            }
        }
    }

    private (SessionOperationError? Error, StorageFailure? Failure) ConfirmDamagedCopyDeletion( )
    {
        try
        {
            _operations.FlushDirectory( Files.Directory );

            return (null, null);
        }
        catch ( Exception error ) when ( IsIo( error ) )
        {
            return (SessionOperationError.SavedNotFlushed, StorageFailure.From( Path, error ));
        }
    }

    private bool IsDamagedCopyPath( string path ) => HasDamagedCopyName( path, Path ) || HasDamagedCopyName( path, Files.Backup );

    private static bool HasDamagedCopyName( string path, string root )
    {
        var prefix = root + StorageNames.Damaged;
        if ( path.Length != prefix.Length + DamagedCopyIdCharacters || !path.StartsWith( prefix, StringComparison.Ordinal ) )
        {
            return false;
        }

        return Guid.TryParseExact( path.AsSpan( prefix.Length ), ConfigTokens.GuidFormats.Compact, out _ );
    }
}
