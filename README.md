# HalconMatchingApp

基于 **C# WinForms + HALCON 20.11** 的铆压顶盖极柱形状模板匹配可视化调试工具，用于多型号模板创建、测试单步调试、批量匹配和结果查看。

## 功能特性

- **多型号切换**：内置 5 个型号配置（极柱正面 Lanmo / 极柱正面 Cu / 极柱正面 Al / 极柱背面 Al / 极柱背面 Cu），切换后自动更新参数、路径和步骤列表；
- **测试调试**：支持单步执行、执行当前图全部步骤、批量匹配目录；
- **批量匹配**：支持按 `Main.IMAGE_ID_Line1.jpg` / `Line2` / `Line3` 关键词精确筛选，并递归扫描指定目录下所有子文件夹；
- **结果查看**：匹配结果表格显示图片、分数、Scale、角度和总耗时；点击结果行可联动测试图片列表并显示对应结果图；点击测试图片列表也可选中对应结果行；
- **图像交互**：支持鼠标滚轮缩放、左键拖动、双击复位；
- **模板创建**：开放阈值、开/闭运算、ROI、金字塔层数、角度范围、尺度范围、极性模式等参数，创建并保存可缩放形状模板；
- **参数配置**：界面参数与型号名称自动保存到 `halcon_matching_settings.ini`；
- **步骤定位**：每步显示耗时，全部执行时仅显示最终结果图。

## 环境要求

- Windows 64 位
- HALCON 20.11 运行环境
  - 默认寻找路径：`D:\govion_software\officeSoftware\halcon`
  - 或设置环境变量 `HALCONROOT` 指向 HALCON 安装目录
- 编译需要 .NET Framework 4.x 的 `csc.exe`

## 目录说明

- `HalconMatchingGui.cs`：C# WinForms 主程序公共逻辑源码
- `Models/`：按型号拆分的 C# 源码（Model1_Lanmo / Model2_FrontCu / Model3_FrontAl / Model4_BackAl / Model5_BackCu）
- `HalconMatchingApp.sln` / `HalconMatchingApp.csproj`：Visual Studio 2019 解决方案与项目文件
- `build_exe.ps1` / `build_exe.bat`：编译脚本，生成 `HalconMatchingApp.exe`
- `demo_images/`：本地示例图片（未纳入版本库）

## 编译

### 使用 Visual Studio

用 Visual Studio 2019 打开 `HalconMatchingApp.sln`，选择 `Debug|x64` 或 `Release|x64` 直接生成运行。
项目文件 `HalconMatchingApp.csproj` 引用同目录下的 `halcondotnet.dll`。

### 使用命令行

```powershell
powershell -ExecutionPolicy Bypass -File .\build_exe.ps1
```

编译前请退出正在运行的 `HalconMatchingApp.exe`，脚本会自动从本机 HALCON 安装目录查找 `halcondotnet.dll` 并输出到项目目录。

## 使用说明

1. 双击 `HalconMatchingApp.exe` 启动；
2. 顶部导航栏可切换 5 个型号并修改型号名称；
3. 在“1. 测试”页选择测试图片目录、批量关键词，执行单步调试或批量匹配；
4. 在“2. 创建模板”页设置预处理/模板参数并创建对应型号的 `.shm` 模板。

> 注意：`halcon_matching_settings.ini`、编译产物、HALCON 二进制运行库及示例/产品图片不随仓库提交。
