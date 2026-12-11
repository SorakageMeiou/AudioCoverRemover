using System.ComponentModel;
using System.Globalization;

namespace AudioCoverStudio.App.Localization;

public sealed class Loc : INotifyPropertyChanged
{
    public static Loc Instance { get; } = new();

    private string _currentLang;

    private static readonly Dictionary<string, Dictionary<string, string>> Dict = new()
    {
        ["zh_CN"] = new()
        {
            ["AppTitle"] = "AUDIO COVER STUDIO",
            ["AppSubtitle"] = "极简音频封面工作台",
            ["DryRun"] = "模拟预览",
            ["DryRunTip"] = "仅模拟计算节省空间与操作结果，不修改磁盘文件",
            ["ThemeDark"] = "暗黑",
            ["ThemeLight"] = "纯白",
            ["LangSwitch"] = "EN",
            ["About"] = "关于与快捷键",

            ["AddFiles"] = "+ 添加文件",
            ["AddFolder"] = "+ 添加目录",
            ["Rescan"] = "重新扫描",
            ["ClearList"] = "清空列表",
            ["IncludeSubdirs"] = "包含子目录",
            ["SearchPlaceholder"] = "搜索文件名、标题、艺术家、专辑...",

            ["FilterAll"] = "全部",
            ["FilterHasCover"] = "含封面",
            ["FilterNoCover"] = "无封面",
            ["FilterLossless"] = "无损",
            ["FilterMultiCover"] = "多封面",

            ["KpiFiles"] = "曲目总数",
            ["KpiWithCover"] = "含封面",
            ["KpiPayload"] = "封面总占用",
            ["KpiSaved"] = "空间变化",

            ["SectionOperation"] = "处理模式",
            ["ModeRemoveAll"] = "移除全部封面",
            ["ModeRemoveAllDesc"] = "清除所有内嵌封面，完整保留曲目标签",
            ["ModeKeepFront"] = "仅保留主封面",
            ["ModeKeepFrontDesc"] = "移除封底、内页等冗余附图，保留 Front",
            ["ModeExport"] = "批量提取封面",
            ["ModeExportDesc"] = "将内嵌封面无损导出为独立图片文件",
            ["ModeExportRemove"] = "提取并移除封面",
            ["ModeExportRemoveDesc"] = "先导出备份封面，再从音频中安全剥离",
            ["ModeOptimize"] = "无损压缩 / 缩放",
            ["ModeOptimizeDesc"] = "缩小超大封面尺寸与体积，显著瘦身",
            ["ModeEmbed"] = "嵌入 / 替换封面",
            ["ModeEmbedDesc"] = "批量写入指定图片或自动匹配目录封面",
            ["ModeStripAll"] = "清空全部元数据",
            ["ModeStripAllDesc"] = "彻底剥离所有标签与封面（隐私净化）",

            ["SectionParams"] = "模式参数",
            ["MaxDimension"] = "最大边长 (px)",
            ["JpegQuality"] = "JPEG 质量",
            ["ConvertPngToJpeg"] = "PNG 转为高压缩 JPEG（保留透明度除外）",
            ["EmbedImagePath"] = "封面图片路径",
            ["Browse"] = "浏览",
            ["AutoDiscoverCover"] = "自动匹配同目录 cover.jpg / folder.jpg",
            ["PictureType"] = "封面类型",
            ["ReplaceExisting"] = "替换现有封面（否则追加）",
            ["ExportDirectory"] = "导出目录（留空则保存在音频同目录）",
            ["ExportNaming"] = "导出命名规则",
            ["NamingTrack"] = "按音频文件名 (<Track>.ext)",
            ["NamingCover"] = "统一命名 (cover.ext)",
            ["NamingAlbum"] = "按专辑名 (<Artist> - <Album>.ext)",
            ["ExportFrontOnly"] = "仅导出主封面",
            ["DeduplicateHash"] = "按哈希去重（同专辑仅导出一次）",

            ["SectionOutput"] = "输出与安全策略",
            ["OutputInPlace"] = "原地覆盖原文件",
            ["OutputToDir"] = "输出到指定目录（保留层级）",
            ["CreateBackup"] = "原地修改前创建 .bak 备份",
            ["RestoreBackups"] = "恢复 .bak 备份",
            ["CollisionPolicy"] = "重名策略",
            ["CollisionOverwrite"] = "覆盖",
            ["CollisionSkip"] = "跳过",
            ["CollisionRename"] = "自动重命名",
            ["Concurrency"] = "并行线程数",

            ["RunTargetSelected"] = "仅处理已勾选",
            ["RunTargetAll"] = "处理当前列表",
            ["SelectAll"] = "全选",
            ["SelectHasCover"] = "仅选含封面",
            ["InvertSelection"] = "反选",
            ["Execute"] = "开始执行",
            ["ExecuteDryRun"] = "运行模拟预览",
            ["Pause"] = "暂停",
            ["Resume"] = "继续",
            ["Cancel"] = "取消",

            ["DropHintTitle"] = "拖放音频文件或文件夹到此处",
            ["DropHintSub"] = "支持 MP3 · FLAC · M4A · ALAC · OGG · OPUS · WAV · AIFF · APE · WV · DSF",
            ["ColFile"] = "文件 / 曲目",
            ["ColFormat"] = "格式",
            ["ColCovers"] = "封面",
            ["ColCoverSize"] = "封面体积",
            ["ColFileSize"] = "文件大小",
            ["ColStatus"] = "状态 / 变化",

            ["InspectorTitle"] = "封面检视与音频参数",
            ["NoSelection"] = "选择左侧曲目以检视封面与元数据",
            ["NoCoverEmbedded"] = "此音频未内嵌任何封面图片",
            ["ClickToZoom"] = "点击放大查看原图",
            ["ExportThis"] = "导出",
            ["CopyImage"] = "复制",
            ["RemoveThis"] = "移除此图",
            ["AudioPlayer"] = "试听预览",
            ["TechSpecs"] = "技术规格",
            ["SpecFormat"] = "编码格式",
            ["SpecMeta"] = "标签标准",
            ["SpecRate"] = "采样 / 位深",
            ["SpecBitrate"] = "码率 / 声道",
            ["SpecAlbum"] = "专辑",
            ["SpecArtist"] = "艺术家",

            ["LogDrawer"] = "执行日志与诊断",
            ["ExportCsv"] = "导出 CSV",
            ["ExportJson"] = "导出 JSON",
            ["ExportLog"] = "导出日志",
            ["ClearLog"] = "清空日志",

            ["StatusPending"] = "待处理",
            ["StatusProcessing"] = "处理中",
            ["StatusCompleted"] = "已完成",
            ["StatusSimulated"] = "模拟完成",
            ["StatusSkipped"] = "已跳过",
            ["StatusFailed"] = "失败",

            ["CtxInspect"] = "放大检视封面",
            ["CtxPlay"] = "播放 / 暂停试听",
            ["CtxRemoveCover"] = "立即移除该文件封面",
            ["CtxExportCover"] = "立即导出该文件封面",
            ["CtxOpenFolder"] = "在资源管理器中打开",
            ["CtxRestoreBak"] = "从 .bak 备份还原",
            ["CtxRemoveRow"] = "从列表中移除",

            ["AboutTitle"] = "关于 Audio Cover Studio",
            ["AboutBody"] = "基于 .NET 10 WPF + ATL.NET 重构的高性能黑白极简音频封面工作台。\n支持 18+ 种无损与有损音频格式，提供精确封面剥离、批量导出、无损压缩缩放、自动封面匹配、模拟预览及备份恢复。",
            ["ShortcutsTitle"] = "快捷键",
            ["ShortcutsBody"] = "Ctrl + O        添加音频文件\nCtrl + Shift + O  添加文件夹\nCtrl + A        全选当前列表\nCtrl + Enter    开始执行当前任务\nSpace           播放 / 暂停试听\nDelete          从列表移除选中项",
            ["Author"] = "原作者: SorakageMeiou (sorakagemo@qq.com)",
            ["VisitGithub"] = "访问 GitHub",
            ["VisitWiki"] = "查看 Wiki",
            ["Close"] = "关闭",

            ["msg_no_cover"] = "无内嵌封面",
            ["msg_cover_removed"] = "已移除封面",
            ["msg_dry_remove"] = "模拟：可移除封面",
            ["msg_already_single_front"] = "仅含单张主封面，无需清理",
            ["msg_dry_keep_front"] = "模拟：将保留主封面并清理附图",
            ["msg_kept_front"] = "已仅保留主封面",
            ["msg_exported"] = "已导出封面",
            ["msg_dry_export"] = "模拟：将导出封面",
            ["msg_skipped_dedup"] = "已去重跳过",
            ["msg_exported_removed"] = "已导出并移除封面",
            ["msg_dry_export_remove"] = "模拟：将导出并移除封面",
            ["msg_already_optimal"] = "封面已符合最优尺寸",
            ["msg_dry_optimize"] = "模拟：可压缩封面体积",
            ["msg_optimized"] = "已压缩优化封面",
            ["msg_no_source_image"] = "未找到可用封面图片",
            ["msg_dry_embed"] = "模拟：将嵌入封面",
            ["msg_embedded"] = "已嵌入封面",
            ["msg_dry_strip_all"] = "模拟：将清空全部元数据",
            ["msg_metadata_stripped"] = "已清空全部元数据",
            ["msg_skipped_exists"] = "目标文件已存在，跳过",
            ["msg_file_missing"] = "文件不存在",
            ["msg_error"] = "处理失败"
        },
        ["en_US"] = new()
        {
            ["AppTitle"] = "AUDIO COVER STUDIO",
            ["AppSubtitle"] = "Minimalist Artwork & Metadata Workstation",
            ["DryRun"] = "DRY RUN",
            ["DryRunTip"] = "Simulate changes and calculate byte savings without writing to disk",
            ["ThemeDark"] = "DARK",
            ["ThemeLight"] = "LIGHT",
            ["LangSwitch"] = "中文",
            ["About"] = "About & Shortcuts",

            ["AddFiles"] = "+ Files",
            ["AddFolder"] = "+ Folder",
            ["Rescan"] = "Rescan",
            ["ClearList"] = "Clear",
            ["IncludeSubdirs"] = "Subfolders",
            ["SearchPlaceholder"] = "Search filename, title, artist, album...",

            ["FilterAll"] = "All",
            ["FilterHasCover"] = "With Cover",
            ["FilterNoCover"] = "No Cover",
            ["FilterLossless"] = "Lossless",
            ["FilterMultiCover"] = "Multi-Art",

            ["KpiFiles"] = "TRACKS",
            ["KpiWithCover"] = "WITH ART",
            ["KpiPayload"] = "ART PAYLOAD",
            ["KpiSaved"] = "NET DELTA",

            ["SectionOperation"] = "OPERATION MODE",
            ["ModeRemoveAll"] = "Remove All Covers",
            ["ModeRemoveAllDesc"] = "Strip all embedded artwork while preserving tags",
            ["ModeKeepFront"] = "Keep Front Cover Only",
            ["ModeKeepFrontDesc"] = "Remove back/leaflet/extra artwork, keep Front",
            ["ModeExport"] = "Export Covers",
            ["ModeExportDesc"] = "Extract embedded artwork losslessly to image files",
            ["ModeExportRemove"] = "Export & Remove",
            ["ModeExportRemoveDesc"] = "Archive artwork to disk first, then strip from audio",
            ["ModeOptimize"] = "Optimize / Resize Covers",
            ["ModeOptimizeDesc"] = "Downscale oversized art & re-encode to shrink files",
            ["ModeEmbed"] = "Embed / Replace Cover",
            ["ModeEmbedDesc"] = "Write chosen image or auto-discover folder cover.jpg",
            ["ModeStripAll"] = "Strip All Metadata",
            ["ModeStripAllDesc"] = "Wipe all tags and artwork (privacy purge)",

            ["SectionParams"] = "PARAMETERS",
            ["MaxDimension"] = "Max Dimension (px)",
            ["JpegQuality"] = "JPEG Quality",
            ["ConvertPngToJpeg"] = "Convert opaque PNG to compact JPEG",
            ["EmbedImagePath"] = "Cover Image Path",
            ["Browse"] = "Browse",
            ["AutoDiscoverCover"] = "Auto-discover folder cover.jpg / folder.jpg",
            ["PictureType"] = "Picture Type",
            ["ReplaceExisting"] = "Replace existing covers (otherwise append)",
            ["ExportDirectory"] = "Export Directory (blank = alongside audio)",
            ["ExportNaming"] = "Export Naming Rule",
            ["NamingTrack"] = "Track Filename (<Track>.ext)",
            ["NamingCover"] = "Folder Cover (cover.ext)",
            ["NamingAlbum"] = "Album (<Artist> - <Album>.ext)",
            ["ExportFrontOnly"] = "Export Front Cover Only",
            ["DeduplicateHash"] = "Deduplicate identical images by SHA-256",

            ["SectionOutput"] = "OUTPUT & SAFETY",
            ["OutputInPlace"] = "Modify files in-place",
            ["OutputToDir"] = "Copy to output folder (keep tree)",
            ["CreateBackup"] = "Create .bak backup before in-place edit",
            ["RestoreBackups"] = "Restore .bak Backups",
            ["CollisionPolicy"] = "If Exists",
            ["CollisionOverwrite"] = "Overwrite",
            ["CollisionSkip"] = "Skip",
            ["CollisionRename"] = "Auto-Rename",
            ["Concurrency"] = "Parallel Workers",

            ["RunTargetSelected"] = "Checked Only",
            ["RunTargetAll"] = "All Visible",
            ["SelectAll"] = "All",
            ["SelectHasCover"] = "Has Cover",
            ["InvertSelection"] = "Invert",
            ["Execute"] = "EXECUTE",
            ["ExecuteDryRun"] = "RUN DRY SIMULATION",
            ["Pause"] = "Pause",
            ["Resume"] = "Resume",
            ["Cancel"] = "Cancel",

            ["DropHintTitle"] = "DROP AUDIO FILES OR FOLDERS HERE",
            ["DropHintSub"] = "MP3 · FLAC · M4A · ALAC · OGG · OPUS · WAV · AIFF · APE · WV · DSF",
            ["ColFile"] = "FILE / TRACK",
            ["ColFormat"] = "FMT",
            ["ColCovers"] = "ART",
            ["ColCoverSize"] = "ART SIZE",
            ["ColFileSize"] = "FILE SIZE",
            ["ColStatus"] = "STATUS / DELTA",

            ["InspectorTitle"] = "INSPECTOR & TELEMETRY",
            ["NoSelection"] = "Select a track to inspect artwork and technical specs",
            ["NoCoverEmbedded"] = "No embedded artwork found",
            ["ClickToZoom"] = "Click artwork to inspect full resolution",
            ["ExportThis"] = "Export",
            ["CopyImage"] = "Copy",
            ["RemoveThis"] = "Remove",
            ["AudioPlayer"] = "AUDITION",
            ["TechSpecs"] = "TECHNICAL SPECS",
            ["SpecFormat"] = "Codec",
            ["SpecMeta"] = "Tag Standard",
            ["SpecRate"] = "Sample / Depth",
            ["SpecBitrate"] = "Bitrate / Ch",
            ["SpecAlbum"] = "Album",
            ["SpecArtist"] = "Artist",

            ["LogDrawer"] = "EXECUTION LOG & DIAGNOSTICS",
            ["ExportCsv"] = "Export CSV",
            ["ExportJson"] = "Export JSON",
            ["ExportLog"] = "Export Log",
            ["ClearLog"] = "Clear",

            ["StatusPending"] = "Pending",
            ["StatusProcessing"] = "Working",
            ["StatusCompleted"] = "Done",
            ["StatusSimulated"] = "Dry Run",
            ["StatusSkipped"] = "Skipped",
            ["StatusFailed"] = "Failed",

            ["CtxInspect"] = "Inspect Full Resolution",
            ["CtxPlay"] = "Play / Pause Preview",
            ["CtxRemoveCover"] = "Remove Cover Now",
            ["CtxExportCover"] = "Export Cover Now",
            ["CtxOpenFolder"] = "Open in Explorer",
            ["CtxRestoreBak"] = "Restore .bak Backup",
            ["CtxRemoveRow"] = "Remove from List",

            ["AboutTitle"] = "About Audio Cover Studio",
            ["AboutBody"] = "Monochrome Swiss-style audio artwork workstation rebuilt in .NET 10 WPF + ATL.NET.\nSupports 18+ lossless & lossy formats with lossless cover stripping, batch export, resize optimization, auto-matching, dry-run simulation, and backup restore.",
            ["ShortcutsTitle"] = "KEYBOARD SHORTCUTS",
            ["ShortcutsBody"] = "Ctrl + O        Add audio files\nCtrl + Shift + O  Add folder\nCtrl + A        Select all tracks\nCtrl + Enter    Execute batch operation\nSpace           Play / Pause audition\nDelete          Remove selected rows",
            ["Author"] = "Original Author: SorakageMeiou (sorakagemo@qq.com)",
            ["VisitGithub"] = "GitHub Profile",
            ["VisitWiki"] = "Project Wiki",
            ["Close"] = "Close",

            ["msg_no_cover"] = "No cover found",
            ["msg_cover_removed"] = "Cover removed",
            ["msg_dry_remove"] = "Dry run: would remove cover",
            ["msg_already_single_front"] = "Already single front cover",
            ["msg_dry_keep_front"] = "Dry run: would keep front only",
            ["msg_kept_front"] = "Kept front cover only",
            ["msg_exported"] = "Cover exported",
            ["msg_dry_export"] = "Dry run: would export cover",
            ["msg_skipped_dedup"] = "Skipped duplicate hash",
            ["msg_exported_removed"] = "Exported & removed cover",
            ["msg_dry_export_remove"] = "Dry run: would export & remove",
            ["msg_already_optimal"] = "Cover already optimal",
            ["msg_dry_optimize"] = "Dry run: would optimize cover",
            ["msg_optimized"] = "Cover optimized",
            ["msg_no_source_image"] = "No source image found",
            ["msg_dry_embed"] = "Dry run: would embed cover",
            ["msg_embedded"] = "Cover embedded",
            ["msg_dry_strip_all"] = "Dry run: would strip all metadata",
            ["msg_metadata_stripped"] = "All metadata stripped",
            ["msg_skipped_exists"] = "Target exists, skipped",
            ["msg_file_missing"] = "File missing",
            ["msg_error"] = "Failed"
        }
    };

    private Loc()
    {
        _currentLang = CultureInfo.CurrentUICulture.Name.StartsWith("zh", StringComparison.OrdinalIgnoreCase)
            ? "zh_CN"
            : "en_US";
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    public string CurrentLanguage => _currentLang;
    public bool IsChinese => _currentLang == "zh_CN";

    public string this[string key] => Get(key);

    public string Get(string key)
    {
        if (Dict.TryGetValue(_currentLang, out var map) && map.TryGetValue(key, out var val))
            return val;
        if (Dict["en_US"].TryGetValue(key, out var fallback))
            return fallback;
        return key;
    }

    public void ToggleLanguage()
    {
        SetLanguage(_currentLang == "zh_CN" ? "en_US" : "zh_CN");
    }

    public void SetLanguage(string lang)
    {
        if (!Dict.ContainsKey(lang) || _currentLang == lang) return;
        _currentLang = lang;
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs("Item[]"));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(CurrentLanguage)));
        PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(nameof(IsChinese)));
    }
}
