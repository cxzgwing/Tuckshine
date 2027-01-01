# 从 SVG 生成 Windows 图标

在 Windows 10 或 11 上通过 .NET Framework 4.x 构建，无需联网或其他依赖。将 IconPack.cs 和 Build.cmd 放在同一目录，再在该目录的 PowerShell 执行以下命令。

~~~powershell
.\Build.cmd
.\IconPack.exe '.\兜晴.svg' '.\生成结果\Tuckshine' '.\兜晴-托盘.svg'
~~~

第二个参数为输出文件名前缀，省略扩展名。第三个参数可省略。指定小图时，16、20、24 像素的图标会改用简化版本。程序会创建输出目录并覆盖同名前缀的输出文件。

| 输出文件 | 用途 |
| --- | --- |
| Tuckshine.png | 1024 × 1024 像素透明 PNG |
| Tuckshine-256.png | 256 × 256 像素透明 PNG |
| Tuckshine.ico | 包含 16、20、24、32、40、48、64、128、256 像素共九帧 |

工具支持 256 × 256 画布。使用直接置于 svg 元素下的 path，支持纯色十六进制填充、opacity、fill-opacity、fill-rule 和 defs 内定义的 linearGradient。渐变可使用 objectBoundingBox 或 userSpaceOnUse 坐标，也支持 stop-opacity。请将描边转为填充路径，将变换直接写入坐标。工具仅支持上述子集。

每档图标都按对应尺寸从矢量重新渲染，预乘透明度后超采样。48 像素及以下各档采用 32 位 DIB 和 1 位遮罩，较大尺寸内嵌 PNG。程序写入前会用 Windows 解码器确认九档图标的尺寸和色深。
