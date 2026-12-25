using SharpMarker.Config.Storage;
using SharpMarker.Domain;
using SharpMarker.Platform.Wayland;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>What a failed save says to the user in each language, and the name that the log keeps for it.</summary>
public sealed class SessionFailureTextTests
{
    [Theory]
    [InlineData( SaveError.Conflict, StorageFailureCause.Other, "Conflict", "the session changed on disk; reopen it before saving", "磁盘上的会话已更改；请重新打开后再保存" )]
    [InlineData( null, StorageFailureCause.Other, "SaveFailed", "the session could not be saved", "无法保存会话" )]
    [InlineData( SaveError.Io, StorageFailureCause.DiskFull, "DiskFull", "the disk is full; free some space", "磁盘已满；请删除一些文件" )]
    [InlineData( SaveError.Io, StorageFailureCause.NotPermitted, "NotPermitted",
        "Wayscriber has no permission to use the session's file or folder", "Wayscriber 没有权限使用会话的文件或文件夹" )]
    [InlineData( SaveError.Io, StorageFailureCause.FolderMissing, "FolderMissing", "the session's folder no longer exists", "会话所在的文件夹已不存在" )]
    public void AutosaveFailuresSayTheirReasonInTheCompletionLanguageAndTheLogKeepsItsName( SaveError? error, StorageFailureCause cause, string name,
        string english, string chinese )
    {
        using var directory = new SessionDiskFullTests.SessionTestDirectory( );
        using var queue = new OwnerCompletionQueue<OwnerResult>( result => result.Dispose( ) );
        using var owner = new SessionPersistence( directory.Path, TimeProvider.System, result => queue.Post( result ) )
        {
            SaveFailureNotice = static result => new SessionFailureText.SaveFailureNotice( SessionFailureReason.Of( result ) )
        };
        owner.Start( Session.Create( ) );
        var failure = new StorageFailure( cause, directory.Path, new IOException( ) );
        using var completion = new SaveCompleted( 0, new( null, SessionOperationError.SaveFailed ) { SaveError = error, Failure = failure } );

        var notice = owner.Accept( completion );

        Assert.NotNull( notice );
        Assert.Equal( $"Session save failed: {english}", notice.Format( UiText.English ) );
        Assert.Equal( $"会话保存失败：{chinese}", notice.Format( UiText.SimplifiedChinese ) );
        Assert.Equal( $"Session save failed: {name}", notice.Diagnostic );
    }

    /// <summary>The log names exactly the storage causes that have a sentence of their own in each language.</summary>
    [Fact]
    public void TheLogNamesTheStorageCausesThatHaveTheirOwnSentence( )
    {
        var english = new EnglishSessionFailureText( );
        var chinese = new SimplifiedChineseSessionFailureText( );

        foreach ( var cause in Enum.GetValues<StorageFailureCause>( ) )
        {
            var reason = new SessionFailureReason( SessionOperationError.SaveFailed, SaveError.Io, null, cause );
            var named = reason.Name == cause.ToString( );

            Assert.Equal( english.StorageCauses.ContainsKey( cause ), named );
            Assert.Equal( chinese.StorageCauses.ContainsKey( cause ), named );
        }
    }
}
