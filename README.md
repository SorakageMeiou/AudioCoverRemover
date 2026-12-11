# Audio Cover Studio (v1.2)

基于 **.NET 10 WPF + ATL.NET** 重构的极简黑白灰设计师风格音频封面工作台（原 Python/Tkinter 项目 `AudioCoverRemover` 的全面架构升级版）。

![Audio Cover Studio v1.2](preview.png)

## 核心特性

- **极简黑白灰设计师界面（Monochrome Studio）**
  - 无边框定制窗口 chrome，纯黑白灰中性色板，支持 **暗黑（Obsidian） / 纯白（Paper）** 一键切换。
  - **中文 / English** 实时双语切换。
  - 虚拟化高性能曲目列表（`VirtualizingPanel`），万级曲目流畅滚动。
- **支持 18+ 种音频格式**
  - `.mp3`, `.flac`, `.ogg`, `.opus`, `.m4a`, `.mp4`, `.aac`, `.alac`, `.wav`, `.aiff`, `.aif`, `.ape`, `.wv`, `.mpc`, `.wma`, `.dsf`, `.mka`, `.tta`。
- **7 大专业封面与元数据批处理模式**
  1. **移除全部封面**：安全剥离内嵌封面，完整保留标题、艺术家、专辑、歌词等标签。
  2. **仅保留主封面**：移除封底、内页、光盘等冗余附图，仅保留 `Front` 主封面。
  3. **批量提取封面**：无损导出内嵌封面，支持按曲目名 / `cover.ext` / `艺术家 - 专辑` 命名，支持 SHA-256 去重。
  4. **提取并移除封面**：先备份导出原图再剥离音频内嵌封面。
  5. **无损压缩 / 缩放**：按最大边长等比缩放（`300–2000 px`）并优化 JPEG 体积（支持透明 PNG 自动检测）。
  6. **嵌入 / 替换封面**：批量写入指定封面图，或自动匹配各专辑目录的 `cover.jpg` / `folder.jpg` / `front.png`。
  7. **清空全部元数据**：彻底清除所有标签与封面（隐私净化）。
- **安全与工程能力**
  - **模拟预览（Dry Run）**：零写入预览精确字节变化与空间节省。
  - **原地修改 + `.bak` 备份与一键恢复** / **输出到目录（完整保留子目录层级）**。
  - **多核并行引擎**：支持自由调节线程数、实时暂停 / 继续 / 取消。
  - **右侧检视与试听台**：多图翻页、分辨率/MIME/体积占比/SHA-256 检视、点击放大 Lightbox、内置音频试听器、CSV / JSON / TXT 报告导出。

## 目录结构

- `AudioCoverStudio.sln` — 解决方案
- `src/AudioCoverStudio.Core/` — 核心音频引擎（扫描、检视、批处理、导出报告）
- `src/AudioCoverStudio.App/` — WPF 极简黑白灰桌面界面
- `tests/AudioCoverStudio.Tests/` — xUnit 自动化测试
- `publish/AudioCoverStudio.exe` — 已编译发布的桌面可执行文件

## 构建与测试

```powershell
dotnet test AudioCoverStudio.sln
dotnet publish src\AudioCoverStudio.App\AudioCoverStudio.App.csproj -c Release -r win-x64 --self-contained false -p:PublishSingleFile=true -o publish
```
