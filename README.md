# Board Hint · 棋盘落点助手

Windows 托盘工具。从前台游戏窗口读取棋盘，在推荐落点画一个可穿透点击的绿圈，由玩家手动行棋。棋盘画面在本机内存中处理。支持从开局跟踪，也支持指定执子方与当前回合，从残局接入。

| 棋种 | 棋盘 | 提示与规则范围 |
| --- | --- | --- |
| 五子棋 | 13、15、19 路 | 无禁手，优先成五和封堵。箭头指向相邻的连续棋子。 |
| 黑白棋 | 8×8 | 在合法落点中选点，箭头标出可翻子的方向，处理仅一方有棋可走的情况。 |
| 围棋 | 9、13、19 路 | KataGo CPU（GTP，常驻进程）计算落点；引擎不可用时回退内置气数/提子规则。 |
| 中国象棋 | 9×10 | 4 角点 + 10×9 矩阵识别；Px0（显卡）或 Pikafish（CPU）UCI 引擎 5 秒搜索，非法候选拦截，MultiPV 概率。 |
| 经典斗地主 | 三人、一副牌、无癞子 | 读取手牌、出牌按钮、地主位置和余牌张数，在窗口上方显示推荐牌组或过牌，以及本方模拟胜率。 |

## 识别与标注

- **虚线箭头轨迹**：推荐着会从被选中的棋子画一条绿色虚线箭头到目标点，起点用虚线圈标出“要动的棋子”，目标点保留编号圈；其他候选仍用蓝色编号圈。
- **本地 C# ONNX 识别**：4 角点透视 + 10×9×16 矩阵分类，模型随包分发，不联网、不上传；多帧视频融合消除高亮/动画造成的单帧误判。
- **识别失败可强制重启**：主页面左下角「识别失败 · 强制重启」，或托盘右键同名菜单；程序会退出并以 `--restart` 重新启动，重新载入识别与引擎。
- **棋盘定位**：首次使用可视化框选四角并保存 profile；窗口尺寸变化时按比例缩放。其他棋种/旧配置仍可用 F8 两点校准。
## 首次配置：可视化框选（仅一次）

首次启动会打开「可视化框选与识别预览」向导，不再要求盲按 F8：

1. 选择游戏窗口，或直接框选屏幕区域
2. 用鼠标拖出棋盘的四角，界面实时显示 9×10 网格
3. 选择我方方向（下方/左侧、红/黑）和当前行棋方
4. 右侧显示识别预览；低置信度/被遮挡的格子可以点击修正
5. 确认后保存到 `%LOCALAPPDATA%\BoardHint\profile.ini`

以后启动自动读取 profile：窗口尺寸变化时按比例缩放四角；需要改框选时从主页面「校准与残局」或托盘菜单重新打开向导。

## 全自动识别与提示

- 逐帧视频采样：每 120ms 抓取棋盘 ROI，**没有像素变化时不做 ONNX 推理**，变化后连续多帧识别\n- 多帧时间投票：同一盘面连续帧逐格投票，单帧高亮/光圈/动画造成的低置信度由其他帧修复，不再弹窗卡死
- 识别使用内置的 C# ONNX Runtime 和 10×9 矩阵分类器，模型随包分发，**不需要 Python**
- 识别成功后按 `XiangqiTracker` 判断轮到谁：对手走完自动分析，自己走完自动隐藏并等待对手
- 多帧仍无法达成一致、棋盘结构非法或被遮挡时，状态栏显示“视频比对中”并继续采集；**不会弹出阻塞式修正窗口**，需要时可从主页面重新校准\n- 校准保存后 30 秒硬截止：引擎 5 秒结果优先，24 秒内置搜索兜底，29.5 秒停止等待
- 提示层为置顶、鼠标穿透的虚线箭头和概率浮层；切到其他窗口会暂停

## 识别模块

- 模型：TheOne1006/chinese-chess-recognition（4 角点 + 10×9×16 矩阵分类，Apache-2.0）
- 推理：ONNX Runtime 原生 C# 绑定，模型和 `onnxruntime.dll` 在 `models\`，随便携包/MSIX 分发
- 在一张 730×1294 的 JJ 蓝色 3D 棋盘截图上实测：逐格最低置信度 0.805、平均 0.849、单帧约 165ms，棋盘结构与行棋方校验通过
- 被游戏 UI 挡住的底行棋子仍无法凭空恢复；请让完整棋盘露出，或在修正窗口中补全

## 围棋与象棋引擎

- **中国象棋**：Px0 / Pikafish UCI 引擎，默认 5 秒搜索；外部引擎法着经过合法性和棋盘校验。
- **围棋**：KataGo CPU（Pachi 发行版自带，`engine\go\katago_cpu.exe`），GTP 协议常驻进程；支持 9/13/19 路。引擎不可用时自动回退内置 `GoRules`，不会卡死界面。
- 围棋提示异步计算，状态栏显示「KataGo 思考中」；引擎结果只用于落点标记，不阻塞主线程。
## 快捷键与日志

- **F9**：全局开始/暂停提示（占用时自动改用 **Ctrl+Alt+S**；托盘菜单会显示实际快捷键）
- 托盘菜单：重新识别、打开日志文件、打开日志文件夹、强制重启
- 日志：`%LOCALAPPDATA%\BoardHint\logs\boardhint.log`
- 日志覆盖启动、profile、校准、首个提示耗时、视频融合/低置信度、AI 分析结果、围棋引擎结果/异常、watchdog 和未处理异常；单文件超过 5MB 自动轮转
## 环境与构建

- Windows 10 2004+/11 x64，.NET Framework 4.8
- 无需 Python、无需联网；px0 GPU 引擎为可选
- `.\build.ps1 -Test` / `.\build.ps1 -DesktopTest`
- `.\package.ps1 -SkipInstaller` 生成包含模型和 px0 的便携包
## 仓库结构

```text
src/         应用源码（无模型/引擎二进制）
tests/       非交互式规则、识别与引擎测试
tools/       引擎/模型安装和导出脚本
packaging/   MSIX 清单、签名和第三方声明
assets/      图标与文档截图
models/      ONNX 模型（本地生成，不提交）
engine/      px0/KataGo（本地生成，不提交）
dist/        构建产物（不提交）
release/     便携包/MSIX（不提交）
```
## 主页面

![黑棋落点助手主页面](assets/home.png)

启动后会打开现代深色主页面，全部中文导航：

- **概览**：当前棋种、AI 引擎、候选数、显卡状态，最近一次分析的前 5 招概率；一键暂停/继续、校准棋盘。
- **棋种**：自动识别、中国象棋、五子棋、黑白棋、围棋、经典斗地主。
- **AI 引擎**：外部引擎状态、GPU、思考时间滑块、候选数步进器；可重新加载或在资源管理器中打开引擎目录。
- **校准与残局**：可视化框选、重新识别、导入象棋 FEN、按屏幕标注残局。
- **关于**：版本、许可证、px0 / Pikafish / PXZero 链接。

关闭主页面只会收起到托盘，提示服务继续运行；双击托盘图标可重新打开。
## 安装包（1.0.0）

第一轮构建产物在 `release\`（不提交到 Git）：

- **便携版（推荐，已验证）**：`BoardHint-1.0.0-portable.zip`。解压后双击其中的 `黑棋落点助手.exe`，无需安装、无需管理员权限，GPU 引擎和网络已包含在内。
- **MSIX 现代包**：`msix\BoardHint-1.0.0.msix`，带开始菜单磁贴和系统卸载项。本构建使用自签名开发证书 `CN=Board Hint`；Windows 要求把证书装入**本机**受信任存储（管理员）或启用开发者模式后使用 `Add-AppxPackage -AllowUnsigned`。`msix\Install-BoardHint.cmd` 会请求一次 UAC，把证书装入本机受信任根，然后调用 `Add-AppxPackage`；如果仍然失败，可在管理员 PowerShell 中手动执行：

  ```powershell
  certutil -addstore Root .\release\msix\BoardHint.cer
  Add-AppxPackage .\release\msix\BoardHint-1.0.0.msix
  ```

  正式分发应替换为真实的代码签名证书。当前环境无法自动完成这一步，因此日常使用建议直接走便携版。
- 重新打包：`.\package.ps1`（`-SkipInstaller` 只出便携包，`-DesktopTest` 同时跑桌面测试）。

## 直接启动

构建后运行 `artifacts\BoardHint.exe`，或解压 `release\BoardHint-1.0.0-portable.zip` 后双击 `黑棋落点助手.exe`，然后右击通知区域中的助手图标选择棋种。这个程序包含上表中的全部五种游戏模式。

## 斗地主

将经典斗地主窗口置于前台，托盘菜单可选择“自动识别”或“经典斗地主”。标题没有游戏名称时，使用“手动校准／绑定窗口 → 经典斗地主”，切回牌桌按 F8。

助手使用本机 Windows OCR，依照自己在下方、下家在右、上家在左的横屏布局读取画面。开局完整的 20 张手牌可确定自己是地主。其余情况下会尝试读取地主标记、两家余牌数、桌面牌组和出牌按钮。连续两次读数一致后开始计算。图标式大小王、动画、遮挡、不同座位布局或缺失余牌计数都可能影响读数。请核对浮层中的手牌及领出／跟牌状态。

从“斗地主 · 校正当前回合参数”可以校正手牌、地主、两家余牌数和要跟的牌。数字 10 可写作 T，小王与大王分别写作 X 和 Y。“其他已出牌”只填已知且不包含当前桌面牌组的牌。应用后浮层会注明“手动快照”，识别结果改变后恢复自动模式。等待开局时可以先打开参数窗口查看输入格式。

**胜率的含义**：每个候选走法使用同一批 64 次未知牌随机分配，按两家剩余张数发牌。三方通过启发式策略出牌，任一农民先走完即为农民阵营胜。最多比较三个出牌候选及合法的过牌选项，显示样本中胜场最多的建议和胜场数。未录入的历史出牌视为未知，模拟不推断真实对手的打法或叫牌意图。样本有限，接近的结果可能换序。

## 构建和运行

使用 Windows 10（2004 及以后）或 Windows 11、.NET Framework 4.8 和 PowerShell。在仓库根目录运行：

```powershell
.\build.ps1
.\artifacts\BoardHint.exe
```

构建脚本调用系统的 .NET Framework C# 编译器。应用及测试均可离线构建。助手采用单实例运行；若旧版已在托盘运行，先在其菜单中选择“退出助手”，再启动新版本。

斗地主自动识别使用 Windows 自带的 OCR 语言组件。中文界面建议安装中文识别语言。

## 在棋盘上显示提示

1. 打开游戏，将完整棋盘置于前台。在 Windows 通知区域右击助手图标，从“棋种”选择自动识别或具体棋种。
2. 对应游戏标题被识别后，助手尝试定位网格。《五子棋达人》的 15 路界面可读取执子标记；其他黑白棋子界面通过玩家点击和随后出现的棋子判断执子方，也可从“我的执子方”指定。
3. 游戏标题不匹配或识别位置偏移时，从主页面或托盘打开「可视化框选校准」，拖四角并确认 9×10 预览；非象棋棋种仍可使用手动校准 F8。调整窗口大小后可重新校准。

## AI 分析、显卡与候选概率

象棋提示默认使用内置搜索引擎：迭代加深 alpha-beta、置换表、吃子延伸、MVV-LVA 与杀手着法。根节点逐着搜索，再把候选评分换算成相对概率（softmax，温度约 120 厘兵），在棋盘右侧的浮层中列出前 5 招、评分与百分比；第 2–5 名在棋盘上用带编号的蓝圈标出。这个概率是**评分概率**，不是训练出来的策略网络。

本地 `engine\px0`（通过 `tools\setup-px0.ps1` 安装）包含 **px0（lc0 中国象棋分支）+ PXZero 网络**，走 **ONNX DirectML** 后端，直接使用显卡：

- 程序自动查找 `engine\px0\lc0.exe` 和同目录的 `net.gz`；`engine.ini` 默认 `think=5000`、`multipv=5`。
- px0 通过 `VerboseMoveStats` 输出每招的 `N:` 访问次数与 `P:` 策略先验。浮层优先显示**访问次数**（搜索后的走法分布），其次策略先验，最后回退评分 softmax；底部会注明当前来源和显卡型号。
- 首次分析把网络载入 DirectML，约 5 秒；之后每步约 2 秒。150 MB 网络在 RTX 5060 Laptop 上峰值约 5.5 GB 显存，运行其他 GPU 程序时请注意余量。
- 外部引擎启动失败、返回非法着法或没有网络时会自动回退内置搜索，并在浮层底部注明原因。

在其他机器上重建引擎和网络：

```powershell
powershell -ExecutionPolicy Bypass -File .\tools\setup-px0.ps1
```

脚本固定 px0 提交、ONNX Runtime 1.24.4 和网络 URL，安装 Meson/Ninja、用 Visual Studio 构建 `lc0.exe`（**zlib 静态链接**，否则 `gzdopen` 会因 CRT 跨 DLL 传递文件描述符而崩溃），再把 `leela2onnx` / `onnx2leela` 转换后的网络放进 `dist\engine\px0`。也可以手写 `engine.ini` 指向其他引擎（参考 [engine.ini.example](engine.ini.example)）：

```ini
path=C:\tools\px0\lc0.exe
args=--backend=onnx-dml --weights="C:\tools\px0\net.onnx"
think=800
multipv=5
```

- [px0](https://github.com/official-pikafish/px0) 是 lc0 的中国象棋分支，支持 CUDA 与 Windows ONNX-DML 后端，上游没有 Windows 预编译包；网络来自 [pxzero-networks](https://github.com/official-pikafish/pxzero-networks)。引擎以 GPL-3.0 单独进程运行，不链接进本仓库的 MIT 程序。
- [Pikafish](https://github.com/official-pikafish/Pikafish) 是 CPU 引擎：`path=...\pikafish.exe`、`args=` 即可，概率回退到 MultiPV 评分的 softmax。
- 托盘菜单 **AI 分析 → 重新加载外部引擎 / 打开引擎文件夹**；模型与合法着法概率的参考实现见 [jev-xiangqi-lab](https://github.com/zty2004/jev-xiangqi-lab)，AlphaZero 参照见 [ChineseChess-AlphaZero](https://github.com/DepengChen1001/ChineseChess-AlphaZero)。
- 面板里的百分比在显示的候选中归一化，表示相对倾向，不是实战胜率。

## 残局与白方

- 例如五子棋残局轮到你执白，选择 **残局指挥 → 我执白（象棋黑方）→ 现在我走**。若应由对手先走，选“现在对手走”。助手从指定回合开始，随观测到的落子切换提示。
- JJ象棋的灰绿色棋盘可以从中局接入，支持带活动侧栏的窗口。助手按棋面字形识别棋子，用上下方倒计时判断回合，默认执屏幕下方的一方。完整开局可以补充当前皮肤的字形样本。
- 遇到未识别的字形，或使用其他皮肤时，可以打开 **残局指挥 → 象棋 · 按屏幕标注残局**，按画面方向补齐问号，设置己方和行棋方；也可从托盘导入象棋 FEN，布局后填写 `w`（红走）或 `b`（黑走）。
- 围棋停一手不会改变画面。可在托盘菜单中登记对手停手，或手动校正当前回合。

## 开发和验证

```powershell
.\build.ps1 -Test         # 棋规、perft、棋盘识别、候选概率、UCI 解析，在 Windows CI 中运行
.\build.ps1 -DesktopTest  # 包含上述检查，并验证绿圈位置、概率浮层和白方回合切换
```

桌面测试需要已登录的交互式 Windows 桌面，会短暂显示托盘图标、概率浮层和落点标记。测试画面由程序绘制。实际游戏的皮肤、遮挡、动画及棋子对比度均会影响识别。内置搜索是带静态搜索的 4–5 层 alpha-beta，复杂战术局面仍可能出现漏算；需要更高棋力时接 Pikafish 或 px0。

| 文件 | 职责 |
| --- | --- |
| [build.ps1](build.ps1) / [package.ps1](package.ps1) | 编译、测试和生成便携包/MSIX |
| [engine.ini.example](engine.ini.example) | 象棋/围棋引擎路径和思考时间示例 |
| [tools/setup-px0.ps1](tools/setup-px0.ps1) | 重建 px0 GPU 引擎与网络 |
| [src/BoardHint.cs](src/BoardHint.cs) | 窗口采样、棋盘识别、回合跟踪、托盘菜单、落点标记，以及五子棋与黑白棋规则 |
| [src/XiangqiEngine.cs](src/XiangqiEngine.cs) | 象棋快速着法生成、perft、静态搜索、MultiPV 与候选概率 |
| [src/UciEngine.cs](src/UciEngine.cs) | 外部 UCI 引擎（px0/Pikafish）配置、协议与策略概率解析 |
| [src/HintOverlay.cs](src/HintOverlay.cs) | 候选概率浮层 |
| [src/MoreGames.cs](src/MoreGames.cs) | 围棋提子/内置回退、中国象棋合法着法与局面评分 |
| [src/GoEngine.cs](src/GoEngine.cs) | KataGo/Pachi GTP 客户端、异步围棋落点 |
| [src/TemporalBoardFusion.cs](src/TemporalBoardFusion.cs) | 多帧逐格投票与视频识别融合 |
| [src/ChessRecognizer.cs](src/ChessRecognizer.cs) | C# ONNX 角点/矩阵识别、置信度与棋盘校验 |
| [src/EndgameEditor.cs](src/EndgameEditor.cs) | 象棋残局的图形编辑与 FEN 输出 |
| [src/LandlordVision.cs](src/LandlordVision.cs) | 本地 OCR、横屏座位布局和自动参数识别 |
| [src/LandlordRules.cs](src/LandlordRules.cs) | 经典斗地主牌型、跟牌合法性、随机分牌和阵营模拟 |
| [src/LandlordAssistant.cs](src/LandlordAssistant.cs) | 牌桌浮层、参数校正和后台计算 |
| [src/CardGlyphs.cs](src/CardGlyphs.cs) | 斗地主牌面字符识别 |
| [tests/](tests/) | 合成棋盘识别、棋规及桌面提示的回归用例 |

报告识别问题时，请说明棋种、棋盘尺寸、执子方、当前应走的一方及实际提示位置。如果附图，只需提供棋盘和必要的执子标记。

## 许可证

[MIT](LICENSE)
