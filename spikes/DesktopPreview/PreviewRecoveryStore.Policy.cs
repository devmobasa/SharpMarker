using SharpMarker.Domain;
using SharpMarker.Domain.Kinds;
using SharpMarker.Services.Persistence;

namespace SharpMarker.DesktopPreview;

internal sealed partial class PreviewRecoveryStore
{
    private static PreviewRecoverySnapshot PrepareForCheckpoint( PreviewRecoverySnapshot snapshot, SessionStorePolicy? historyPolicy,
        out bool excludedBoards )
    {
        var windows = OperatingSystem.IsWindows( );
        var drawing = windows ? BoardEdits.Saved( snapshot.Drawing, stableOverlayPage: true ) : snapshot.Drawing;
        excludedBoards = !ReferenceEquals( drawing, snapshot.Drawing );

        return windows || historyPolicy is not null
            ? WithReferencedImages( snapshot, historyPolicy?.LimitHistory( drawing ) ?? drawing )
            : snapshot;
    }

    private PreviewRecoverySnapshot? PrepareForRestore( PreviewRecoverySnapshot? original, SessionStorePolicy? historyPolicy )
    {
        if ( original is null || historyPolicy is null )
        {
            return original;
        }

        var restored = WithReferencedImages( original, historyPolicy.LimitHistory( original.Drawing ) );
        if ( ReferenceEquals( restored, original ) )
        {
            return original;
        }

        StoredSession? retained = null;
        if ( original.Retained is { } stored && !restored.Drawing.Document.Assets.IsEmpty )
        {
            retained = RetainCheckpointAssets( restored.Drawing, stored );
            _recoveryAssets.Add( retained );
        }

        return restored with { Retained = retained, ArchiveSource = original };
    }

    private static PreviewRecoverySnapshot WithReferencedImages( PreviewRecoverySnapshot snapshot, Session drawing )
    {
        if ( !drawing.Document.Assets.IsEmpty )
        {
            var referenced = ImageSceneEdits.ReferencedAssets( drawing, KindCatalog.Create( ) );
            var assets = drawing.Document.Assets.RemoveRange( drawing.Document.Assets.Keys.Where( id => !referenced.Contains( id ) ) );
            if ( !ReferenceEquals( assets, drawing.Document.Assets ) )
            {
                drawing = drawing with { Document = drawing.Document with { Assets = assets } };
            }
        }

        return ReferenceEquals( drawing, snapshot.Drawing ) ? snapshot : snapshot with { Drawing = drawing };
    }

    private static StoredSession RetainCheckpointAssets( Session drawing, StoredSession stored ) => stored with
    {
        Session = drawing,
        RetainedAssets = stored.RetainedAssets.RemoveRange( stored.RetainedAssets.Keys.Where( id => !drawing.Document.Assets.ContainsKey( id ) ) ),
        MissingAssets = stored.MissingAssets.Intersect( drawing.Document.Assets.Keys )
    };
}
