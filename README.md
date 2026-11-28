# 成绩册 ScoreBook

把每一次考试，收进同一张成绩单。

一个 **C# / .NET 8 / WPF** 写的单机成绩记录软件：录入考试与科目成绩，自动算得分率，数据存本地 JSON，位置随你挑。界面配色与排版参考 [mlttc.bond](https://mlttc.bond)（Spotify 风：一个强调绿 + 一组暖灰）。

![总览](docs/screenshots/page-dashboard.png)

## 下载

到 [Releases](https://github.com/ml-308/scorebook/releases/latest) 下载：

- **`ScoreBook-1.1.10-setup.exe`**（推荐）— Inno Setup 安装包，装完有开始菜单与（可选）桌面快捷方式，带卸载入口。
- **`ScoreBook-1.1.10-win-x64.zip`** — 绿色版，解压后双击 `ScoreBook.exe`。

两者都是自包含单文件，无需安装 .NET。

## 功能

- **一次考试最多 9 门科目**，达到上限后「添加科目」自动禁用并提示。
- **所有字段均可留空**：空值显示为 `—`，统计时从分母中剔除，不会当成 0。
- **得分率自动计算**：`得分 ÷ 总分 × 100%`，保留一位小数；总分为 0 或缺任一项时显示 `—`。
- **赋分支持**：三态开关（未设置 / 否 / 是），可填赋分得分、赋分总分、赋分班级排名、赋分年级排名；趋势页可在「原始分 / 赋分」两种口径间切换。
- **数据存储位置可自定义**：默认 `我的文档\成绩册\scorebook.json`，可另选任意文件夹（含网盘同步目录），可打开其他文件、最近打开、新建数据文件。
- **可读取、可修改**：编辑面板原地改；删除可 `Ctrl+Z` 撤销（最多 50 步）。
- **自动保存 + 备份**：编辑后 600 ms 防抖落盘，原子写入（临时文件替换），覆盖前轮转备份，保留 10 份；文件损坏时自动尝试从备份恢复且**绝不覆盖原文件**。
- **导入导出**：JSON（整库）/ CSV（一行一科目，Excel 可直接打开）/ CSV 导入（追加或覆盖同日期同名考试）。
- **浅色 / 深色 / 跟随系统**三套主题，全部走设计令牌，无第三方依赖。
- **检查更新**：设置页一键读取 GitHub Release 最新版本，有新版可直接下载。
- **窗口记忆**：上次的大小、位置、是否最大化都会记住。
- **输入校验**：成绩栏只收数字（全角数字自动转半角、粘贴也会校验、失焦整理 0 和末尾小数点），日期栏接受 `2026-11-08` / `2026/11/8` / `20261108` / `2026年11月8日`。

## 界面

| 成绩记录 | 趋势分析 |
| --- | --- |
| ![记录](docs/screenshots/page-records.png) | ![趋势](docs/screenshots/page-trends.png) |

| 编辑面板 | 浅色主题 |
| --- | --- |
| ![编辑](docs/screenshots/page-editpanel.png) | ![浅色](docs/screenshots/light-dashboard.png) |

## 字段一览

**考试级**：考试名称、考试日期、考试类型、备注。

**科目级**（每场 0–9 条，全部可空）：

| 字段 | 说明 |
| --- | --- |
| 考试科目 | 预设下拉（语文/数学/外语/物理/化学/生物/政治/历史/地理/技术）+ 可自由输入 |
| 得分 / 总分 | 得分 ≤ 总分，超出不拦截，只给软提示 |
| 班级排名 / 班级人数 | 排名 > 人数时软提示 |
| 年级排名 / 年级人数 | 同上 |
| 是否赋分 | 三态：未设置 / 否 / 是 |
| 赋分得分 / 赋分总分 / 赋分班级排名 / 赋分年级排名 | 「是」或已填赋分数据时展开 |
| 班级均分 / 年级均分 | 用于计算「与均分差」 |
| **得分率** | 自动计算，只读，不写入文件 |

派生指标：赋分得分率、班级/年级排名百分位（前 12.5%）、与均分差、整场合计得分率。

## 数据格式

单文件 JSON，UTF-8，两空格缩进，`null` 表示未填写：

```json
{
  "schemaVersion": 1,
  "app": "ScoreBook/1.0",
  "exams": [
    {
      "id": "…",
      "name": "2026 秋季期中考试",
      "date": "2026-11-08",
      "kind": "期中",
      "note": "",
      "subjects": [
        {
          "id": "…", "subject": "语文", "score": 124, "fullScore": 150,
          "classRank": 6, "classSize": 46, "gradeRank": 52, "gradeSize": 720,
          "isRated": false, "ratedScore": null, "ratedFullScore": null,
          "ratedClassRank": null, "ratedGradeRank": null,
          "classAverage": 106.5, "gradeAverage": 107.2
        }
      ]
    }
  ]
}
```

完整示例见 [`sample.json`](sample.json)。

## 运行

需要 **.NET 8 桌面运行时**（`dotnet --list-runtimes` 里有 `Microsoft.WindowsDesktop.App 8.x` 即可）。

```powershell
git clone https://github.com/ml-308/scorebook.git
cd scorebook
dotnet run --project src\ScoreBook.App
```

或直接下载 Release 里的 `ScoreBook.exe` 双击运行。也可以指定数据文件启动：

```powershell
ScoreBook.exe --file "D:\我的成绩\scorebook.json"
```

## 快捷键

| 组合 | 作用 |
| --- | --- |
| `Ctrl+N` | 新建考试 |
| `Ctrl+S` | 立即保存 |
| `Ctrl+F` | 搜索 |
| `Ctrl+Z` | 撤销 |
| `Delete` | 删除所选 |
| `Esc` | 关闭编辑面板 |

## 工程结构

```
ScoreBook.sln
src/
  ScoreBook.Core/     # 模型、校验、指标计算、JSON 存储、CSV 导入导出
  ScoreBook.App/      # WPF：主题令牌、四个页面、自绘图表、MVVM
docs/screenshots/     # 界面截图
sample.json           # 示例数据
```

- **零第三方 NuGet 依赖**：MVVM、图表、主题全部手写。
- 图表用 `OnRender` 自绘（折线 / 柱状），不引图表库。
- `--selftest` 会离屏渲染全部页面、跑一遍存储/备份/撤销/CSV 往返的断言，并把结果写到指定目录 —— 本仓库每张截图就是它渲染出来的。

## 许可

[MIT](LICENSE)