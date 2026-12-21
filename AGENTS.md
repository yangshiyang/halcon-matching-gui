# AGENTS.md

## 项目概况

- Qt Widgets C++ 桌面程序，单个 Visual Studio 解决方案（`halcon-matching.sln`，仅 x64 Debug/Release）。
- 项目目的：原项目 `D:\Govion_code\source\repors\halcon-matching-gui`（WinForms）界面做得不好，这里用 Qt 重写 UI；**内部计算逻辑保持一致**，整体思路和布局可以沿用原 WinForms 界面。
- 入口：`main.cpp` → `halconmatching`（QMainWindow）。UI 全部用代码构建；`.ui` 和 `.qrc` 已移除，不要重新引入。
- 是本地 git 仓库（master，无远程）。commit message 用中文。

## 代码结构（都在 halcon-matching\ 下，VS 里用筛选器分类）

- `halconmatching.h/.cpp`：主窗口、标题栏、两个页面（测试 / 创建模板）、参数持久化、测试与创建的执行流程、批量匹配。
- `pipeline.h/.cpp`：从原 WinForms 项目移植的 HALCON 步骤流水线（测试 13 种步骤、创建 10 种步骤）、图像转换与标注绘制。改逻辑时对照原项目 `halcon-matching-gui\src`。
- `modelprofile.h/.cpp` + `model1_lanmo.cpp` … `model5_backcu.cpp`：`ModelProfile` 结构、一个型号一个文件、`modelProfiles()` 汇总。
- `canvaswidget.h/.cpp`：图像画布（缩放、平移、双击复位、ROI 框选、放大后像素网格与灰度值）。
- `theme.h/.cpp`：主题配色结构、内置深色/浅色主题。
- `settingsdialog.h/.cpp`：设置窗口（左侧分类、右侧内容）。
- `loghighlighter.h/.cpp`：运行日志语法高亮。
- `pch.h/.cpp`：预编译头，集中常用头文件（QtWidgets、QDir、QSettings、HalconCpp 等）；新 `.cpp` 第一行 `#include "pch.h"`，不要再重复 include。

## 构建与运行

- VS：打开 `halcon-matching.sln`，`Ctrl+Shift+B` 生成，`Ctrl+F5` 运行。
- 命令行（与 VS 输出同一目录）：
  ```powershell
  & 'D:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe' 'halcon-matching\halcon-matching.vcxproj' /p:Configuration=Release /p:Platform=x64
  ```
- 输出：`x64\<Config>\halcon-matching.exe`（解决方案根目录；OutDir/IntDir 已在工程中显式固定）。
- 工程里有 `DeployRuntime` 目标：构建后自动复制 `halcon.dll`/`halconcpp.dll` 并用 `windeployqt` 部署 Qt 依赖，exe 可直接双击运行。
- **必须保持 `PlatformToolset` = `v142`**。项目用 Qt 5.15.2 (msvc2019_64)，换成 VS 2026 默认的 `v145` 会在 `qvector.h`/`qlist.h` 报 `"stdext": 找不到标识符`。本机已安装 MSVC 14.29 供 v142 使用。
- Qt：`D:\App\Qt\5.15.2\msvc2019_64`；Qt VS Tools 3.5.0；QtMsBuild 在 `%LOCALAPPDATA%\QtMsBuild`。
- HALCON：`HALCONROOT` = `D:\MVTec\HALCON-20.11-Progress`（头文件 `include\halconcpp`，库 `lib\x64-win64`）。
- 没有测试工程；验证方式：编译成功 + 启动程序 + 必要时用界面自动化实际点一遍。

## 配置文件

- `halcon_matching_settings.toml`（exe 同目录）：UTF-8，可读，按 `[model0]`/`[model0.test]`/`[model0.create]`/`[app]` 分组，键名即界面中文标签。
- `themes\*.toml`（exe 同目录）：主题文件，新增一个文件即多一个主题；`[theme]` 里是 name/dark，`[colors]` 里是各配色项。
- 兼容导入：同目录（或原 WinForms 项目目录）的旧格式 `halcon_matching_settings.ini` 会自动导入并转换。
- 型号默认值在 `model*.cpp` 里；配置缺少某项时使用默认值。
- 测试配置（多模板组合）也存在同一个 toml 里：`[configN]` 是名称，`[configN.entryM]` 是模板项（`model`、`dir`、`keyword`；`shm` 可选，为空时用该模板配置里的模板文件）。
- 界面分工：**测试页的标题栏下拉框只显示“配置”**（不显示模板）；**创建模板页只显示 5 个模板**。测试页顶部只保留“测试图片目录”。
- 运行日志：标题栏「日志」按钮打开独立窗口（可关掉），日志带语法高亮。

## 加密源码文件（关键）

- 本机有透明加密驱动，部分源码文件是密文：非白名单进程读到的是以 `%TSD-Header` 开头的乱码，`read` 会当成二进制文件。
- 白名单进程：Visual Studio（devenv）和 VS Code。
- 读明文：VS 扩展 `TsdSourceExport`（**工具 → 源码导出**，导出到 `decrypted\...\*.txt`），或命令行 `D:\Govion_code\source\ts\vs\export-tsd.ps1`；VS Code 扩展在 `D:\Govion_code\source\ts\vscode`。
- 改明文：导出 → 修改 → 整文件写回原文件（普通进程写入不会自动加密，程序可正常运行）；或在 VS 编辑器里改并保存（保存后会被驱动重新加密）。
- `.h`、`.vcxproj`、`.sln`、`.filters` 等不受加密影响，可直接编辑。

## 当前状态

已完成：

- Qt 界面重写：无边框标题栏、测试/创建两页、可折叠参数卡片、图片与结果合并表、独立日志窗口（语法高亮）。
- 主题：`themes\*.toml` 可扩展，设置窗口切换深浅主题（对话框标题栏也跟随）。
- 配置：`halcon_matching_settings.toml`（可读 UTF-8），兼容导入旧 ini。
- 5 个型号的完整配置（一个型号一个文件）。
- 设置窗口：外观 / 模板配置（模板 shm + 别名）/ 测试配置（多模板组合）/ 关于。
- HALCON 流水线：测试与创建的步骤、ROI 框选、单步/连续执行、批量匹配与停止、结果写入合并表。
- 构建后自动部署 HALCON/Qt 运行库（`DeployRuntime` 目标，输出统一到 `x64\<Config>`）。

已知不足（后续可做）：

- 点击结果行只显示缓存的预览图；原项目会按匹配参数重新渲染结果图。
- 批量匹配在主线程执行（按图片处理，界面可响应停止，但单张大图期间会短暂卡住）。
- 创建模板页的批量/结果表联动还未对齐测试页。

## 约定

- 每个函数前加一行注释说明作用；界面文案用中文。
- 代码分类用 VS 筛选器文件夹（如 `Header Files\models`），文件本身留在项目目录，不需要在磁盘上建同名文件夹。
