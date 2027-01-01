# 构建与测试

在 Windows 10 或 11 的 PowerShell 中进入项目根目录。主程序使用 C#、WPF 和 .NET Framework，建议安装 .NET Framework 4.8 或更高的 4.x 版本。主程序和测试均使用本机框架目录中的 `csc.exe`。无需安装 Visual Studio 或还原 NuGet 包。

## 生成发布文件

```powershell
.\build.cmd -Test
```

脚本先生成 `src\bin\Tuckshine.exe`，再用独立的示例记录运行核心测试。通过后，脚本会核对程序集版本、文件版本、产品版本和应用清单，将单文件程序、`SHA256.txt` 和 [MIT 许可证](../LICENSE) 一并写入 `dist`。省略 `-Test` 可直接构建。若只需要开发构建和核心测试，运行 `.\src\build.cmd`。

- 产品名与版本号定义在 [Brand.cs](../src/Brand.cs)，程序集元数据位于 [Program.cs](../src/Program.cs)。[应用清单](../src/app.manifest)使用四段式版本号。
- 默认构建不签名。校验文件用于比对同一次构建的文件内容。使用 .NET Framework 编译器在不同时间重新构建，输出文件的哈希可能不同。
- 本地构建产物、测试数据和导出的备份由 `.gitignore` 排除。分发时请将 `dist` 中的 `LICENSE` 与 `Tuckshine-v1.0.0.exe` 和校验文件一起提供。

## 插件性能测试

在项目根目录运行以下命令。程序在单独的测试目录中构建五个示例并生成模拟计划，测量插件扫描、板块请求、历史记录导出准备和「今日晴报」的进程调用。

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\pluginqa\Run.ps1 -Bench
~~~

每行 `METRIC` 依次列出程序版本、测试项、批次、每批执行次数、耗时中位数、P95、托管分配量和第 0 代垃圾回收次数。耗时按单批平均每次操作的微秒数统计。分配量以字节为单位，不包含插件子进程。

## 分项测试

各套测试独立编译。使用 Windows PowerShell 运行以下命令，检查进程返回值及末尾的测试汇总。

```powershell
.\tests\CheckSkins.cmd
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\featureqa\Run.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\pluginqa\Run.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\storageqa\Run.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\rowsqa\RunRows.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\calendarqa\Run.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\galleryqa\Run.ps1
```

| 目录 | 覆盖范围 |
| --- | --- |
| [tests](../tests) | 内置与 XML 皮肤、色板和输入校验 |
| [featureqa](../featureqa) | 计划编辑、阅读统计、换肤、缓存目录、插件与界面截图 |
| [pluginqa](../pluginqa) | API 1 清单、数据权限、历史范围、批量提案、授权、事件、卡片及五个示例。附加 `-Live` 验证确认窗口，`-Bench` 运行专项基准 |
| [storageqa](../storageqa) | 账本读写、XML 往返校验、备份恢复与批量修改 |
| [rowsqa](../rowsqa) | 长列表滚动、行复用、跨页及不同计划周期 |
| [calendarqa](../calendarqa) | 遍历 1901 至 2100 年的农历、节气与节日 |
| [galleryqa](../galleryqa) | 按系列生成 366 款皮肤的预览图 |

## 桌面交互测试

先执行 `.\build.cmd -Test`。以下命令需要交互式 Windows 桌面，会短暂显示测试窗口和托盘图标。测试数据写入单独的测试目录。

```powershell
.\src\bin\Verify.exe .\src\bin\live --live
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\edgeqa\RunEdge.ps1
```

## 资源维护

主程序内置皮肤、历表和图标。只有修改相应资源时才需要重新生成它们。

- [皮肤开发手册](skins.md)介绍如何修改 `skin-studio` 中的画稿、生成 `src\SceneData.cs` 并核对图库。
- [离线历表维护](../calendar-data/README.md)介绍如何获取和比对年表、重新生成 `src\CalendarTable.cs`。生成皮肤和历表需要 Python 3.8 或更高版本。
- [图标构建说明](../icon/README.md)介绍如何由两份 SVG 生成多尺寸图标。主程序嵌入的是 `src\Tuckshine.ico`。
- [插件开发手册](../plugin-sdk/README.md)包含协议、清单和五个可独立运行的示例。
