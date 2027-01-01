# 兜晴 Tuckshine v1.0.0 插件开发手册

[项目首页](../README.md) · [安装与授权](../docs/plugins.md) · [类别和图标编号](catalog.md) · [协议测试](../pluginqa/Checks.cs)

兜晴 v1.0.0 使用 **API 1**。插件作为独立的本地进程运行，从标准输入读取 JSON 计划快照。导出插件向标准输出写入文件内容，联动插件返回 JSON 消息、进度卡片或计划修改提案。按需申请打卡历史、阅读统计、备注和皮肤配色等权限。

## 从示例开始

在项目根目录运行下列命令。构建使用 Windows 本机的 .NET Framework 编译器。主程序和插件可分开构建。

~~~powershell
.\build.cmd
.\plugin-sdk\build.cmd
~~~

主程序生成在 `dist`，示例生成在 `plugin-sdk\dist\plugins`。将需要的插件子文件夹复制到主程序旁的 `plugins` 中。在「设置 → 插件中心」点「刷新」。无需复制源码或整个 SDK。

| 示例 | 类型 | 适合参考的场景 |
| --- | --- | --- |
| [半小时计划](half-hour/Main.cs) | 联动 | 提议添加尚无同名项的每日计划，须由用户预览并确认 |
| [今日晴报](progress-card/Main.cs) | 联动 | 计算完成率，返回进度卡片。可选自动运行 |
| [七日时光](weekly-svg/Main.cs) | 导出 | 以当前配色生成七天的 SVG 柱状图，区分计划时长与计入统计的阅读时间 |
| [Markdown 清单](markdown-demo/Main.cs) | 导出 | 输出勾选清单，保留中文、优先程度和完成状态 |
| [本地进度回执](summary-demo/Main.cs) | 联动 | 通过 JSON 回执的 `message` 字段返回完成进度 |

[PluginInfo.cs](PluginInfo.cs) 定义示例插件的版本和接口编号。[Shared.cs](Shared.cs) 提供快照数据类型、读取和 JSON 回执方法。可用其他语言编写插件，只要能在目标 Windows 电脑上运行 `plugin.exe` 并正确处理管道。今日晴报使用 .NET 自带的流式 JSON 读取器，仅解析计数所需的字段。

## 文件与清单

~~~text
dist\
├── Tuckshine-v1.0.0.exe
└── plugins\
    └── progress-card\
        ├── manifest.xml
        └── plugin.exe
~~~

在插件中心打开或刷新时，兜晴检查主程序旁 `plugins` 目录的前 128 个直接子文件夹，按文件夹名排序。扫描不会运行插件。授权过的自动插件会在加载授权时单独检查。

~~~xml
<plugin api="1" id="progress-card" name="今日晴报" version="1.0.0"
        kind="integration" permissions="card"
        events="startup,dayChanged,checked,unchecked"/>
~~~

~~~xml
<plugin api="1" id="weekly-svg" name="七日时光" version="1.0.0"
        kind="export" format="svg"
        permissions="history,theme,reading" historyDays="7"/>
~~~

- `manifest.xml` 使用 UTF-8，最大 8 KiB。根元素是无命名空间的 `plugin`，不含子元素。禁止 DTD、额外属性、链接文件及重定向目录。
- `api` 固定为 `1`。`version` 是插件自身的版本号，由三段数字组成，每段 1 至 4 位。五个示例的版本均为 `1.0.0`。
- `id` 必须与目录名一致。以小写字母开头，后面可使用小写字母、数字和连字符，共 1 至 48 位。显示名 `name` 取 1 至 30 个 UTF-16 代码单元，去掉首尾空白、换行和控制字符。
- `kind="export"` 需要一种 `format`。联动使用 `kind="integration"`，省略 `format`。权限和事件均为可选属性，用半角逗号分隔，无空格、无重复。不需要时省略整个属性。
- 更新插件前结束任务，替换文件后刷新。主程序启动插件前会再次核对清单。

## 权限与用户确认

用户每次手动运行时，都会看到插件、文件位置、板块及数据范围。API 1 默认提供当前板块和计划标识。只申请完成任务所需的额外权限。

| permissions 值 | 开放的能力 |
| --- | --- |
| `history` | 获取打卡历史。配合 `historyDays` 使用，默认 31 天，可选 1 至 3660 或 `all` |
| `notes` | 为当前计划和已获授权的历史条目提供 `memo`。修改备注还须有 `write` |
| `reading` | 获取阅读统计开关及开启时的累计值。与 `history` 同时使用时，开启状态下会提供每条记录的计入标记 |
| `theme` | 获取当前皮肤名称、字体、圆角、插画编号和配色 |
| `card` | 联动插件可返回由主程序绘制的文本和进度条 |
| `write` | 手动联动插件可提议新增、修改、移除和调整完成状态。每批需要用户再次确认 |
| `network` | 向用户声明需要联网，例如连接第三方任务服务 |
| `files` | 向用户声明会自行访问文件，例如读取用户指定的导入文件 |

**插件在当前 Windows 用户权限下独立运行。** 兜晴控制主动传递的字段和接受的回执。系统没有为插件创建安全沙箱，`network` 与 `files` 是用途声明，无法阻止插件自行联网或读写。只运行可信程序。对外发送信息前，插件应向用户说明目标和范围并取得同意。撤销授权不会回滚其他应用已执行的操作。

## 触发方式

手动运行的 `event` 为 `manual`，无需声明。只有联动插件可订阅下列事件。声明事件的插件不能申请 `write`。订阅只表示插件支持该功能，还需用户在权限页明确启用。

| events 值 | 传递的数据 |
| --- | --- |
| `startup` | 主窗口加载时的每日计划 |
| `dayChanged` | 运行期间检测到本地日期改变。传递新一天的每日计划 |
| `checked` | 用户在便签上打勾后的板块，含 `eventPlanId` |
| `unchecked` | 用户撤销打勾后的板块，含 `eventPlanId` |
| `allDone` | 本次打勾使当前板块全部完成，含 `eventPlanId` |
| `timer` | 运行期间按分钟间隔传递每日计划。必须设置 `intervalMinutes`，范围 1 至 1440 |

例如每 30 分钟计算一次进度，可以在联动清单中使用 `events="timer" intervalMinutes="30"`。计时从加载授权起算，休眠后不补发所有错过的任务。单次操作可能同时触发 `checked` 和 `allDone`。若两者都订阅，插件会收到两个独立任务。通过插件提交的变更不会再次触发打勾事件。

- 同时最多运行一个任务。自动队列最多保留 16 个待处理任务，重复排队的同一插件定时任务会合并。队列已满时跳过后续事件。跨日、切换目录或取消任务会清理相应队列。
- 授权绑定当前缓存目录、主程序所在的插件目录和插件包指纹。自动启动前重新核对。插件文件或清单有变化时，请撤销原授权，再核对并重新启用。
- 自动运行包最多 512 个目录项、128 MiB、12 层子目录。避免在安装目录写日志和可变配置。自动授权保存在默认目录的 `plugin-grants-v1.txt`，不随账本备份、导入或迁移。
- 关闭兜晴后没有后台定时服务。自动导出、自动修改计划和直接加载第三方界面代码均不受支持。

## 输入快照

主程序以插件目录作为工作目录，无额外命令行参数。标准输入是一个 UTF-8 JSON 对象，读到 EOF 为止。请检查 `api` 是整数 `1`、`app` 是 `Tuckshine`，再核对 `kind` 和 `format`。`version` 为主程序版本。

~~~json
{
  "api": 1,
  "app": "Tuckshine",
  "version": "1.0.0",
  "kind": "integration",
  "format": "",
  "event": "checked",
  "eventPlanId": "a1",
  "day": "2027-01-01",
  "period": 0,
  "scope": "2027-01-01",
  "plans": [
    {
      "id": "a1", "title": "晨间阅读", "category": "阅读", "categoryId": 0,
      "symbol": "阅读", "symbolId": 0, "minutes": 30,
      "importance": 0, "urgency": 0, "done": true
    }
  ]
}
~~~

| 字段 | 含义 |
| --- | --- |
| `day` | 运行当天的本地公历日期 |
| `period` 和 `scope` | 0 对应当天 yyyy-MM-dd，1 对应所选月 yyyy-MM，2 对应所选年 yyyy。所选月或年可以与今天不同 |
| `plans` | 当前板块按界面顺序排列的计划。允许空数组和重名。以 `id` 区分，新增时由主程序生成标识 |
| `title`、`minutes` | 当前可编辑名称与时长。每日 1 至 1440 分钟，月度和年度目标固定为 0，不计入时长 |
| `categoryId`、`symbolId` | 类别编号 0 至 79。图标 0 表示跟随类别，1 至 100 为指定图标。[查看完整编号表](catalog.md) |
| `category`、`symbol` | 中文类别名与实际显示的图标名 |
| `importance`、`urgency` | 重要和紧急程度各自独立。0 表示未指定，1、2、3 表示低、中、高 |
| `done` | 每日按当天判断，月度和年度按所选时段判断 |
| `memo` | 需要 `notes`。月度和年度计划可有单行备注 |

每日计划打勾后若再次修改时长，`checkedMinutes` 会单独提供打勾时的分钟数。处理完成量时优先使用这一值，字段缺省时使用 `minutes`。

### 可选数据段

- `history` 包含 `from`、`to` 和 `entries`。按实际打勾的本地日期筛选，包含首尾日期，截止当天。选择月份不会自动改变历史窗口。请求 `all` 时 `from` 为 `0001-01-01`，仍受总大小限制。
- 每条历史记录包含打勾当时的计划字段、`date`、`period`、`scope`，记录存在即表示已打勾。已删除计划的历史可保留。撤销过的打勾不会出现在列表里。按日期归组，不假定顺序。统计每日时长只计算 `period == 0`。
- `reading` 关闭时只有 `enabled: false`。开启时还包含 `speed`、`minutes`、`words` 三个数值，分别为每分钟字数、累计计入分钟和估计总字数。累计值覆盖整个账本。按时段统计时仅累加历史中 `countedReading == true` 的分钟数。
- `theme` 提供 `id`、`name`、`font`、`radius`、`design`，以及 `paper`、`hero`、`card`、`ink`、`muted`、`accent`、`onAccent`、`tint`、`line`、`good`。颜色为十六进制字符串，可用于绘制相同配色的海报。不会传递插画源文件、私有路径或账本文件。

## 输出约定

### 导出文件

格式支持 `md`、`pdf`、`png`、`jpg`、`jpeg`、`webp`、`gif`、`mp4`、`webm`、`mov`、`csv`、`txt`、`svg`。每份清单选择一种格式。标准输出只写最终文件的字节，不要额外包裹 JSON、Base64 或日志。排版、视频编码等工作由插件完成。

保存路径由用户在主程序选择，插件不会收到该路径。要求文件非空、最大 1 GiB，扩展名正确，位置在缓存目录和插件目录之外，不覆盖同名旧文件。

### 联动回执

标准输出只写一个 UTF-8 JSON 对象，最大 64 KiB。`api` 必须为整数 `1`。简单联动只需再提供 `message`，最多 240 个 UTF-16 代码单元。卡片需要 `card` 权限。文本应为单行，去掉首尾空白和控制字符。

只返回完成进度的示例可以写成下面这样。

~~~json
{ "api": 1, "message": "已完成 2 / 4 项，累计 60 分钟。" }
~~~

要显示卡片，请在清单中声明 `permissions="card"`，并提供 `card` 字段。

~~~json
{
  "api": 1,
  "message": "进度已更新。",
  "card": {
    "title": "今日晴报",
    "body": "完成 2 / 4 项，累计 60 分钟。每一个勾，都算数。",
    "progress": 50
  }
}
~~~

标题限 30、正文限 120 个 UTF-16 代码单元。进度是 0 至 100 的整数，省略时不显示进度条。仅接受上述纯文本和数值，不解析 HTML、XAML 或脚本。每个插件保留最近一张，最多 32 张。按 `Ctrl + J` 查看。首页在阅读统计关闭时显示最新的当日卡片，跨日、切换目录或更新计划后可能清空。卡片不写入账本。

### 计划修改提案

~~~xml
<plugin api="1" id="half-hour" name="半小时计划" version="1.0.0"
        kind="integration" permissions="write"/>
~~~

~~~json
{
  "api": 1,
  "message": "请核对计划。",
  "changes": [
    { "op": "add", "title": "晚间散步", "categoryId": 31, "minutes": 30 },
    { "op": "update", "id": "a1", "importance": 3, "urgency": 2 },
    { "op": "setDone", "id": "b2", "done": true },
    { "op": "delete", "id": "c3" }
  ]
}
~~~

上例演示四种操作。把示意标识换成本次快照实际存在的不同计划标识，不可直接照发。每批最多 20 项，限当前板块。不可同时提交卡片和非空修改列表。用户取消、板块改变、标识无效、同一标识重复出现或任何一项无效都会放弃整批。

- `add` 需要 `title`，每日还需 `minutes`。省略类别时使用「其他」。不传 `id`。新项继承本次板块和时段。
- `update` 传 `id` 及需要更新的字段。可以修改名称、每日分钟数、类别编号、图标编号和两个优先级。已打勾的历史内容保持不变。
- `memo` 仅用于月度、年度的新增或修改，最大 48 个 UTF-16 代码单元，可用空字符串清除。需同时申请 `write,notes`。月度及年度操作不传 `minutes`。名称长度为 1 至 24 个 UTF-16 代码单元。
- `setDone` 传 `id` 及布尔值 `done`，避免重复请求已达到的状态。按当前阅读统计设置计入或撤销。
- `delete` 只传 `id`，从板块中移除该计划，保留已有打卡记录。每日计划会从重复清单移除。
- 用户须留在可见的插件中心，查看由兜晴生成的变更预览并点击「应用修改」。外部系统不能把插件进程退出视为用户已确认。实际同步时请在下一次运行重新读取并核对状态。

## 限额、失败与验证

单次输入最大 4 MiB，较大历史窗口可缩短天数。插件运行上限 10 分钟。成功退出码为 0，失败返回非零并向标准错误写入简短说明，主程序最多保留前 512 个 UTF-16 代码单元。不要输出用户计划全文或凭据。取消和超时时主程序尝试停止直接进程并清理临时文件，插件负责自己的子进程和已产生的外部影响。

在项目根目录运行以下命令，检查清单、隐私、事件、卡片、计划变更和 API 1 消息格式。测试使用独立示例数据。`-Live` 会出现预览窗口，分别验证取消和确认。`-Bench` 测量五个示例的发现、快照构建和真实进程调用。

~~~powershell
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\pluginqa\Run.ps1
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\pluginqa\Run.ps1 -Live
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\pluginqa\Run.ps1 -Bench
~~~
