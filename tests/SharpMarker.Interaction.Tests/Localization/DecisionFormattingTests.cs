using System.Globalization;
using SharpMarker.Interaction.Runtime.Core;

namespace SharpMarker.Interaction.Tests;

public sealed class DecisionFormattingTests
{
    [Fact]
    public void AnOpenedBackupNamesItsFileItsTimeAndWhatIsMissing( )
    {
        var local = new DateTimeOffset( new DateTime( 2026, 11, 14, 15, 30, 0, DateTimeKind.Local ) );
        var unreadable = new OpenedBackupNotice( "a.wayscriber", local, Missing: false, "a.wayscriber.damaged-1", UndoLost: true );
        var missing = new OpenedBackupNotice( "a.wayscriber", local, Missing: true, null, UndoLost: false );

        Assert.Equal( "a.wayscriber · Opened the backup saved 2026-11-14 15:30 · The newer file could not be read · " +
                      "Kept as a.wayscriber.damaged-1 · Some undo steps could not be restored", unreadable.Format( UiText.English ) );
        Assert.Equal( "a.wayscriber · 已打开 2026-11-14 15:30 保存的备份 · 较新的文件缺失", missing.Format( UiText.SimplifiedChinese ) );
    }

    [Fact]
    public void RecordingDatesAndSizesUseExplicitFormatsInBothLanguages( )
    {
        var original = CultureInfo.CurrentCulture;
        var culture = ( CultureInfo ) CultureInfo.InvariantCulture.Clone( );
        culture.DateTimeFormat.ShortDatePattern = "yyyy~MM~dd";
        culture.DateTimeFormat.ShortTimePattern = "HH:mm\u202f";
        culture.NumberFormat.NumberDecimalSeparator = ",";
        try
        {
            CultureInfo.CurrentCulture = culture;
            var local = new DateTimeOffset( new DateTime( 2026, 11, 14, 15, 30, 0, DateTimeKind.Local ) );
            var facts = new RecordingFacts( "take", 1, local, TimeSpan.FromMinutes( 8 ), 124500000 );

            Assert.Equal( "Unfinished screen recording · 2026-11-14 15:30 · 8 min · 124.5 MB", new EnglishDecisionText( ).Recording( facts ) );
            Assert.Equal( "未完成的屏幕录制 · 2026-11-14 15:30 · 8 分钟 · 124.5 MB", new SimplifiedChineseDecisionText( ).Recording( facts ) );
        }
        finally
        {
            CultureInfo.CurrentCulture = original;
        }
    }
}
