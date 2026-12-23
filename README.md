# halcon-matching（Qt 版）

基于 HALCON 形状模板匹配的盖板检测工具，用 Qt Widgets 重写了原 WinForms 界面。除了模板匹配，还内置了过漏检数据整理工具。

## 功能

### 模板匹配
- 5 个型号配置：极柱正面 Lanmo / Cu / Al、极柱背面 Al / Cu，一个型号一个配置文件。
- **测试页**：读取测试图片目录，按型号流水线依次执行预处理、阈值分割、区域筛选、框选、闭/开运算、填充、二值化、读取形状模板、形状匹配、仿射变换、结果汇总等步骤。
- 单步执行 / 连续执行 / 批量匹配目录，可随时停止；匹配结果在图上用绿色轮廓和十字标出，并显示分数、尺度、坐标和角度。
- **创建模板页**：用同样的预处理和区域筛选参数训练形状模板（`create_scaled_shape_model`），可保存 .shm 文件。
- 图片与结果合并表：序号、产品名称、结果、分数、尺度、耗时；单击一行回看该图的结果预览。
- 中间画布支持滚轮缩放、拖动平移、双击复位、ROI 框选；放大到一定程度会显示像素网格和灰度值。
- 独立日志窗口（语法高亮、可缩放、可清空），不占用主界面。
- 深色 / 浅色主题，主题文件放在 exe 同目录的 `themes` 目录下，新增 toml 即多一个主题。

### 图像整理
把每天各机台的过漏检数据（文件夹或 zip 包）整理到一起：
- 源目录可以是装着多个机台数据的根目录，也可以直接放 zip 包（自动解压）。
- 按名称识别过检 / 漏检 / 点检缺陷，机台号取自名称前缀（如 `65#`），没有时从内部文件夹名推断。
- SN 原图文件夹和结果图都保留；SN 文件夹名和结果图文件名后加 `-机台号`（如 `0CPTA-...053-62`），`photo` 里的原图默认不改名（可勾选一起改）。
- 归类方式：仅类型 / 类型+日期班次 / 类型+机台，可选分类文件夹带项目名。
- 先「扫描预览」核对每一项的新名称和分类，再「开始整理」；支持复制（默认）或移动。
- 同名同大小自动跳过（可重复执行），同名不同内容自动加 `_2`、`_3`，不会覆盖。
- 同名文件夹和 zip 同时存在时只处理文件夹，避免重复。

## 界面结构

- 无边框标题栏：模板下拉框、测试 / 创建模板标签、日志按钮、窗口按钮；其他功能页自动隐藏这些控件。
- 左侧窄功能栏：模板匹配、图像整理。
- 模板匹配页：左侧两页（图片与结果 / 参数）、中间画布、右侧执行控制与步骤列表。
- 设置窗口：外观、模板配置（每个模板的模板文件与匹配文件名）、测试配置（多模板组合）、关于。

## 环境要求

- Windows x64
- Visual Studio（**PlatformToolset 必须为 v142**，即 MSVC 2019；更高版本会在 `qvector.h` 报 `"stdext"` 错误）
- Qt 5.15.2（msvc2019_64）
- HALCON 20.11 Progress（`HALCONROOT`，头文件 `include\halconcpp`，库 `lib\x64-win64`）

## 构建

用 VS 打开 `halcon-matching.sln`，选择 x64 Release/Debug，`Ctrl+Shift+B` 生成。

命令行（输出与 VS 一致）：

```powershell
& 'D:\Program Files\Microsoft Visual Studio\18\Community\MSBuild\Current\Bin\amd64\MSBuild.exe' 'halcon-matching\halcon-matching.vcxproj' /p:Configuration=Release /p:Platform=x64
```

- 输出：`x64\<Config>\halcon-matching.exe`。
- 工程里的 `DeployRuntime` 目标会在构建后复制 `halcon.dll` / `halconcpp.dll`，并用 `windeployqt` 部署 Qt 依赖，exe 可直接双击运行。

## 配置文件

都在 exe 同目录，首次运行自动生成：

- `halcon_matching_settings.toml`：UTF-8 可读 TOML，键名就是界面中文标签。
  - `[model0]`、`[model0.test]`、`[model0.create]`：各型号参数
  - `[configN]` / `[configN.entryM]`：测试配置（多模板组合：模板、目录、文件名）
  - `[organizer]`：图像整理页记住的路径和选项
  - `[app]`：主题等全局设置
- `themes\*.toml`：主题配色，新增文件即新增主题。
- 旧格式的 `halcon_matching_settings.ini` 会自动导入。

## 目录结构

```
halcon-matching.sln
halcon-matching/
  main.cpp                 入口
  halconmatching.*         主窗口：标题栏、页面、参数持久化、测试/创建/批量流程
  pipeline.*               HALCON 步骤流水线（测试 13 步、创建 10 步）
  modelprofile.*           ModelProfile 结构与型号汇总
  model1_lanmo.cpp ... model5_backcu.cpp   5 个型号的默认参数
  canvaswidget.*           图像画布（缩放、平移、ROI、像素网格）
  settingsdialog.*         设置窗口
  imageorganizer.*         过漏检图像整理
  loghighlighter.*         日志语法高亮
  theme.*                  主题
  pch.*                    预编译头
```

## 使用流程

1. 打开程序，在标题栏下拉框选择型号或测试配置。
2. 测试：选测试图片目录 → 调整参数 → 单步执行或批量匹配 → 查看结果表和日志。
3. 创建模板：选训练图 → 调整参数 → 执行创建 → 保存 .shm。
4. 图像整理：切换到「图像整理」页 → 选源目录和存放路径 → 扫描预览 → 开始整理。

## 说明

- UI 全部用代码构建（没有 .ui / .qrc）。
- 仓库里的 `pipeline.cpp` 在本机可能被 TSD 透明加密；提交时请使用明文版本。
- 没有测试工程，验证方式：编译成功 + 启动程序实际操作。
