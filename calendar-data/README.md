# 维护离线年表

程序内置历表，使用和构建都不需要联网。如果要用香港天文台年表进行独立比对，可在项目根目录使用 Python 3.8 或更高版本以及 Windows PowerShell。数据来自[香港天文台年表文字版](https://www.hko.gov.hk/tc/gts/time/conversion1_text.htm)。以下脚本只在维护时使用，第一条会按年下载 200 份公开日表。

~~~powershell
python.exe .\calendar-data\fetch.py
powershell.exe -NoProfile -ExecutionPolicy Bypass -File .\calendarqa\Run.ps1 -Tables .\calendar-data\cache
~~~

默认测试检查 190 个样例断言并遍历 73,049 天，统计 4,800 个节气和 3,200 个节日标注。附加年表路径后还将逐日核对农历、闰月、年末及节气，合计 13 组检查。需要重新生成数据时，运行 python.exe .\calendar-data\generate.py，它会重写 src\CalendarTable.cs。此后请重新运行测试和构建脚本。

节日日期依据常见习俗选取。参见[北京市政府·我们的节日](https://www.beijing.gov.cn/renwen/zt/wmdjr/index.html)、[南北方小年日期](https://sk.taizhou.gov.cn/skpj/kpzs/art/2024/art_4f2db8dcdeef4cc4b34fb52199a4d1a4.html)、[除夕的确定](https://www.weihai.gov.cn/art/2026/9/28/art_58902_1733164.html)。
