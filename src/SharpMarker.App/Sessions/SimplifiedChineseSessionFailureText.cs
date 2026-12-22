using System.Collections.Frozen;
using System.Globalization;
using SharpMarker.Config.Storage;
using SharpMarker.Services.Persistence;

namespace SharpMarker.App;

internal sealed class SimplifiedChineseSessionFailureText : SessionFailureText
{
    private const long RootMebibytes = StorageLimits.SessionRootBytes / (1024 * 1024);

    internal override IReadOnlyDictionary<LoadError, string> LoadErrors { get; } = new Dictionary<LoadError, string>
    {
        [LoadError.InvalidJson] = "文件不是有效的 JSON",
        [LoadError.WrongKind] = "文件不是 Wayscriber 会话",
        [LoadError.UnsupportedSchema] = "此会话需要更新的版本",
        [LoadError.UnsafeAssetsDirectory] = "会话的图像文件夹不安全",
        [LoadError.InvalidGeometry] = "会话包含无效的绘图数据",
        [LoadError.InvalidDocument] = "会话包含无效的绘图数据",
        [LoadError.MissingAsset] = "会话图像缺失",
        [LoadError.AssetLimit] = "会话图像超出大小上限",
        [LoadError.Locked] = "此会话已在另一个实例中打开",
        [LoadError.NotFound] = "未找到会话文件",
        [LoadError.TooLarge] = string.Format( CultureInfo.InvariantCulture, "会话文件超出 {0} MiB 上限", RootMebibytes ),
        [LoadError.Io] = "无法读取会话文件"
    }.ToFrozenDictionary( );

    internal override IReadOnlyDictionary<SaveError, string> SaveErrors { get; } = new Dictionary<SaveError, string>
    {
        [SaveError.Locked] = "此会话已在另一个实例中打开",
        [SaveError.Conflict] = "磁盘上的会话已更改；请重新打开后再保存",
        [SaveError.InvalidExisting] = "现有会话无效；请使用另存为",
        [SaveError.MissingAsset] = "会话图像缺失；请重试或移除该图像",
        [SaveError.AssetLimit] = "会话图像超出大小上限",
        [SaveError.InvalidDocument] = "绘图包含无效数据",
        [SaveError.TooLarge] = string.Format( CultureInfo.InvariantCulture, "会话将超出 {0} MiB 文件上限；请将部分页面移至另一个会话", RootMebibytes ),
        [SaveError.FileSizeCap] = "会话文件将超出设置中的“最大文件大小”；请调高该值或将部分页面移至另一个会话",
        [SaveError.Io] = "无法写入会话文件"
    }.ToFrozenDictionary( );

    internal override IReadOnlyDictionary<SessionOperationError, string> OperationErrors { get; } = new Dictionary<SessionOperationError, string>
    {
        [SessionOperationError.DestinationExists] = "该名称已存在；请选择其他名称",
        [SessionOperationError.SourceChanged] = "磁盘上的原会话已更改；请重新打开后再重命名",
        [SessionOperationError.Locked] = "此会话已在另一个实例中打开",
        [SessionOperationError.InvalidName] = "请选择有效的会话名称",
        [SessionOperationError.SaveFailed] = "无法保存会话",
        [SessionOperationError.LoadFailed] = "无法打开会话",
        [SessionOperationError.Io] = "无法读取或写入会话文件",
        [SessionOperationError.SavedNotFlushed] = "无法确认保存结果；请在重试前检查已保存的副本"
    }.ToFrozenDictionary( );

    internal override IReadOnlyDictionary<StorageFailureCause, string> StorageCauses { get; } = new Dictionary<StorageFailureCause, string>
    {
        [StorageFailureCause.DiskFull] = "磁盘已满；请删除一些文件",
        [StorageFailureCause.NotPermitted] = "Wayscriber 没有权限使用会话的文件或文件夹",
        [StorageFailureCause.FolderMissing] = "会话所在的文件夹已不存在"
    }.ToFrozenDictionary( );

    internal override string EditsLostTitle => "最新更改未保存";

    internal override string EditsLost( string file, string reason ) =>
        string.Format( CultureInfo.InvariantCulture, "Wayscriber 已关闭，但无法保存 {0} 或恢复副本：{1}", file, reason );
}
