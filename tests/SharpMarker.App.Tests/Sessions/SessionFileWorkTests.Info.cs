using SharpMarker.App;
using SharpMarker.Domain;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App.Tests;

/// <summary>
/// Session info reports each saved state as <c>--session-info</c> classifies it, in English and Chinese: nothing saved yet, a readable
/// root, only the backup readable, nothing readable, and a readable root with an image missing. An unreadable file is never shown as an
/// empty session.
/// </summary>
public sealed partial class SessionFileWorkTests
{
    [System.Runtime.Versioning.SupportedOSPlatform( "linux" )]
    [Fact]
    public void InfoKeepsTheSavedSummaryWhenTheImageFolderCannotBeRead( )
    {
        Assert.SkipWhen( Environment.UserName == "root", "Root ignores directory permissions." );

        var root = Directory.CreateTempSubdirectory( "sm-session-info-permissions-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var (session, image) = Layered( path );
            var folder = Path.GetDirectoryName( image )!;
            using var snapshot = new StoredSession( session, 2, "Lecture.assets", DateTimeOffset.UtcNow );
            File.SetUnixFileMode( folder, UnixFileMode.UserExecute );
            try
            {
                using var delivered = SessionFileWork.Run( Input( root, SessionFileAction.Info, path, snapshot ), TestContext.Current.CancellationToken );

                Assert.True( delivered.Result.Success );
                var summary = Assert.IsType<SessionFileSummary>( delivered.Summary );
                Assert.Equal( SavedFileState.Saved, summary.State );
                Assert.Null( summary.MissingImages );
                Assert.Null( summary.ImageBytes );

                var english = SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) );

                var chinese = SessionFailureText.FormatOperation( delivered, UiText.SimplifiedChinese, new SimplifiedChineseSessionFailureText( ) );
                AssertDetail( InfoCase.Saved, english, chinese );

                var saved = summary.SavedAtUtc!.Value.ToLocalTime( ).ToString( "d MMM, HH:mm", System.Globalization.CultureInfo.InvariantCulture );
                Assert.EndsWith( " · saved " + saved, english, StringComparison.Ordinal );

                Assert.DoesNotContain( "图像", chinese, StringComparison.Ordinal );
                Assert.DoesNotContain( "of images", english, StringComparison.Ordinal );
            }
            finally
            {
                File.SetUnixFileMode( folder, UnixFileMode.UserRead | UnixFileMode.UserWrite | UnixFileMode.UserExecute );
            }
        }
        finally
        {
            root.Delete( true );
        }
    }

    public enum InfoCase
    {
        NoFile, Saved, BackupOnly, Unreadable, MissingImage
    }

    private static readonly string EnglishReason = new EnglishSessionFailureText( ).LoadErrors[LoadError.InvalidJson];

    private static readonly string ChineseReason = new SimplifiedChineseSessionFailureText( ).LoadErrors[LoadError.InvalidJson];

    [Theory]
    [InlineData( InfoCase.NoFile, "Session Lecture: no saved file yet", "会话 Lecture：尚无已保存文件" )]
    [InlineData( InfoCase.Saved, "Session Lecture: ", "会话 Lecture：" )]
    [InlineData( InfoCase.BackupOnly, "Session Lecture: primary file unreadable (", "会话 Lecture：主文件无法读取（" )]
    [InlineData( InfoCase.Unreadable, "Session Lecture: saved file unreadable (", "会话 Lecture：已保存文件无法读取（" )]
    [InlineData( InfoCase.MissingImage, "Session Lecture: ", "会话 Lecture：" )]
    public void InfoReportsEachSavedStateInBothLanguages( InfoCase state, string english, string chinese )
    {
        var root = Directory.CreateTempSubdirectory( "sm-session-info-state-" );
        try
        {
            var path = Path.Combine( root.FullName, "Lecture.wayscriber" );
            var session = Prepare( state, path );
            using var snapshot = new StoredSession( session, 2, "Lecture.assets", DateTimeOffset.UtcNow );

            using var delivered = SessionFileWork.Run( Input( root, SessionFileAction.Info, path, snapshot ), TestContext.Current.CancellationToken );

            var inEnglish = SessionFailureText.FormatOperation( delivered, UiText.English, new EnglishSessionFailureText( ) );
            var inChinese = SessionFailureText.FormatOperation( delivered, UiText.SimplifiedChinese, new SimplifiedChineseSessionFailureText( ) );
            Assert.StartsWith( english, inEnglish, StringComparison.Ordinal );
            Assert.StartsWith( chinese, inChinese, StringComparison.Ordinal );
            AssertDetail( state, inEnglish, inChinese );
        }
        finally
        {
            root.Delete( true );
        }
    }

    /// <summary>The saved files for <paramref name="state"/>: a root showing an image over a backup, the revision before, that does not.</summary>
    private static Session Prepare( InfoCase state, string path )
    {
        if ( state == InfoCase.NoFile )
        {
            return Session.Create( "Lecture" );
        }

        var (session, image) = Layered( path );
        var damage = state switch
        {
            InfoCase.BackupOnly => InfoDamage.BadJson,
            InfoCase.Unreadable => InfoDamage.BothBad,
            InfoCase.MissingImage => InfoDamage.MissingAsset,
            _ => ( InfoDamage? ) null
        };

        if ( damage is { } applied )
        {
            Damage( applied, path, image );
        }

        return session;
    }

    private static void AssertDetail( InfoCase state, string english, string chinese )
    {
        switch ( state )
        {
            case InfoCase.Saved:
                Assert.Contains( " boards · 2 pages · 0 shapes · ", english, StringComparison.Ordinal );
                Assert.Contains( " · saved ", english, StringComparison.Ordinal );
                Assert.DoesNotContain( "missing", english, StringComparison.Ordinal );
                Assert.Contains( " 个画板 · 2 个页面 · 0 个形状 · ", chinese, StringComparison.Ordinal );
                Assert.DoesNotContain( "缺失", chinese, StringComparison.Ordinal );

                break;
            case InfoCase.BackupOnly:
                Assert.StartsWith( "Session Lecture: primary file unreadable (" + EnglishReason + "), backup ", english, StringComparison.Ordinal );
                Assert.Contains( " · no history · saved ", english, StringComparison.Ordinal );
                Assert.StartsWith( "会话 Lecture：主文件无法读取（" + ChineseReason + "），备份 ", chinese, StringComparison.Ordinal );

                break;
            case InfoCase.Unreadable:
                Assert.Equal( "Session Lecture: saved file unreadable (" + EnglishReason + "), no readable backup", english );
                Assert.Equal( "会话 Lecture：已保存文件无法读取（" + ChineseReason + "），没有可读的备份", chinese );

                break;
            case InfoCase.MissingImage:
                Assert.EndsWith( " · 1 image missing", english, StringComparison.Ordinal );
                Assert.EndsWith( " · 缺失 1 张图像", chinese, StringComparison.Ordinal );

                break;
        }
    }
}
