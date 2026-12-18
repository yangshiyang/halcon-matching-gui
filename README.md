# HalconMatchingApp

基于 **C# WinForms + HALCON 20.11** 的铆压顶盖极柱形状模板匹配可视化调试工具，用于多型号模板创建、测试单步调试、批量匹配和结果查看。

## 功能特性

- **多型号切换**：内置 5 个型号配置（极柱正面 Lanmo / 极柱正面 Cu / 极柱正面 Al / 极柱背面 Al / 极柱背面 Cu），切换后自动更新参数、路径和步骤列表；
- **测试调试**：支持单步执行、执行当前图全部步骤、批量匹配目录；
- **批量匹配**：支持按 `Main.IMAGE_ID_Line1.jpg` / `Line2` / `Line3` 关键词精确筛选，并递归扫描指定目录下所有子文件夹；
- **结果查看**：匹配结果表格显示图片、分数、Scale、角度和总耗时；点击结果行可联动测试图片列表并显示对应结果图；点击测试图片列表也可选中对应结果行；
- **图像交互**：支持鼠标滚轮缩放、左键拖动、双击复位；
- **模板创建**：开放阈值、开/闭运算、ROI、金字塔层数、角度范围、尺度范围、极性模式等参数，创建并保存可缩放形状模板；
- **参数配置**：测试/创建模块左侧所有参数修改后自动保存，并按型号分别持久化到 `halcon_matching_settings.ini`；
- **结果提示**：匹配结果中 Score 小于 0.7 的分数以红色显示；
- **步骤定位**：每步显示耗时，全部执行时仅显示最终结果图。

## 环境要求

- Windows 64 位
- HALCON 20.11 运行环境
  - 优先读取环境变量 `HALCONROOT`
  - 未设置时默认寻找 `D:\govion_software\officeSoftware\halcon`
- 编译需要 .NET Framework 4.x 的 `csc.exe`（Windows 自带）

## 目录说明

```text
icon/                    应用图标（app.ico，可选）
src/Program.cs           程序入口
src/MainForm*.cs         主窗体（按 UI / 设置 / 测试 / 创建 / 画布 / 辅助方法拆分）
src/Controls/            自定义控件
src/Data/                数据类型、枚举与参数对象
src/Sessions/            创建/测试过程的 HALCON 会话状态
src/Theme/               深浅主题配色与运行时换肤
src/Models/              各型号默认配置（MainForm 部分类）
build_exe.ps1            编译脚本
out/build/               最终可运行文件（HalconMatchingApp.exe、halcondotnet.dll）
out/obj/                 编译中间文件（.pdb，运行时不需要）
```

## 编译

在项目根目录命令行运行：

```powershell
powershell -ExecutionPolicy Bypass -File .\build_exe.ps1
```

- 编译前请退出正在运行的 `HalconMatchingApp.exe`；
- 脚本会编译 `src/` 下所有 `.cs` 文件，并自动从 HALCON 安装目录查找 `halcondotnet.dll`；
- 如果存在 `icon\app.ico`，会自动嵌入为程序图标；
- 最终程序输出到 `out\build\HalconMatchingApp.exe`。

## 使用说明

1. 双击 `out\build\HalconMatchingApp.exe` 启动；
2. 顶部导航栏可切换 5 个型号并修改型号名称；右上角 ⚙ 打开设置，可切换深色 / 浅色主题；
3. 在“1. 测试”页选择测试图片目录、批量关键词，执行单步调试或批量匹配；
4. 在“2. 创建模板”页设置预处理/模板参数并创建对应型号的 `.shm` 模板。

> 注意：`halcon_matching_settings.ini` 已随仓库提交，用于保存型号配置与参数；编译产物、HALCON 二进制运行库及示例/产品图片不随仓库提交。
