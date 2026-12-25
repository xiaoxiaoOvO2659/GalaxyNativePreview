# GT Rescue v1.0.0

[订阅救档工具 / Workshop](https://steamcommunity.com/sharedfiles/filedetails/?id=3863014744) · [联机 Mod / Required mod](https://github.com/xiaoxiaoOvO2659/GalaxyNativePreview/releases/tag/v0.3.51)

**本地安装**　下载 GTRescue-v1.0.0.zip，只将里面的 GTRescue 文件夹解压到 文档\Klei\OxygenNotIncluded\mods\Local，不要与工坊版同时启用。下文第 1 步可跳过订阅。程序目录和存档工作目录是两个不同的位置。

**Local installation**   From GTRescue-v1.0.0.zip extract only the GTRescue folder to Documents\Klei\OxygenNotIncluded\mods\Local. Skip subscribing in step 1. Use one installation only. The working folder is outside mods.

**GT Rescue v1.0.0 是 Galaxy Together 联机 Mod 的专用存档修复工具。**
仅适配 [Galaxy Together 0.3.51](https://steamcommunity.com/sharedfiles/filedetails/?id=3859567349)、眼冒金星及游戏 766861。平时联机不用安装。无法修复原版单人档或完全无法加载的文件。

房主丢档，只剩好友的存档？任选一份还能正常加载的 2–4 人联机档，在一台电脑上为所有人重建配套存档。优先选进度重要、订阅较完整的一份。只还原这份档里有的数据，不能合并多个旧档。缺失的复制人可补生，原有技能、装备和未订阅的进度无法凭空还原。旧交割不会自动重放，未结交易可能造成重复或丢失。

**使用前请所有人备份原档，恢复期间不要联机。**
1. 清走旧版工具，保留原档需要的 DLC、内容 Mod 和 Galaxy Together 0.3.51。订阅并启用本工具，重启游戏进入主菜单，再退出。
2. 打开 文档\Klei\OxygenNotIncluded\GTRescue，放入所选存档的副本，命名为 input.sav。可修改 救档设置.ini，默认每个需要补生的席位 3 名普通复制人。
3. 启动游戏，等待自动处理并退出。不要点继续或手动读档。打开 started.txt 指向的输出目录，只有 status.txt 末行是 OK 且档数齐全才能使用。
4. 移走工作目录并停用本工具，保留联机 Mod。按席位分发同批新档，从“载入游戏”进入，P1 建房。不要混用旧档。

**GT Rescue v1.0.0 is a dedicated save recovery tool for the Galaxy Together multiplayer mod.**
Requires Galaxy Together 0.3.51, Spaced Out! and game build 766861. Only the person running recovery needs this tool. It cannot repair vanilla single-player saves or unreadable files.

Lost the host save? Use one loadable save from any seat to rebuild a matched set for 2–4 players. Choose the copy with the best available colony data. Saves are not merged. Replacement Duplicants cannot recover missing skills, equipment or unsynced progress. Old transfers are not replayed. Pending transfers may cause losses or duplicates.

**Everyone should back up their saves first. Stay offline in the mod during recovery.**
1. Remove older copies of GT Rescue. Enable this tool, Galaxy Together 0.3.51 and the original DLC and content mods. Restart to the main menu, then quit.
2. In Documents\Klei\OxygenNotIncluded\GTRescue, place a COPY named input.sav. Edit 救档设置.ini if needed. The default is three regular Duplicants per eligible empty seat.
3. Launch and wait for automatic exit. Do not click Resume or load manually. Follow started.txt to the output folder. Use only a complete set with OK on the last line of status.txt.
4. Move the work folder aside and disable GT Rescue. Keep Galaxy Together enabled. Distribute the new files by seat. Use Load Game. P1 hosts. Never mix old and new saves.

[详细说明、源码与本地安装包 / Full guide, source and local package](https://github.com/xiaoxiaoOvO2659/GalaxyNativePreview/releases/tag/gt-rescue-v1.0.0)

## 设置与结果 / Settings and results

- 工作目录中的 救档设置.ini 使用 UTF-8。按 [P1] 至 [P4] 修改。普通复制人数量、仿生复制人数量合计 1–100，初始技能点为每名新人 0–100 点。仿生人需要来源档已启用对应 DLC。来源席位、已有人员或没有合适落脚点的席位不会补生。大批补生需自行准备氧气、食物和电池。
- Edit the UTF-8 file 救档设置.ini in the work folder under [P1] through [P4]. Keep the original keys. 普通复制人数量 means regular recruits, 仿生复制人数量 means bionic recruits (requires the DLC in the save), and 初始技能点 means unspent points per recruit. Total recruits 1–100, points 0–100. The source seat, staffed seats and seats without a suitable spawn location are skipped.
- 按来源记录保留初始星球、附属殖民地和改派结果。停靠火箭按平台归属，在途原生火箭归来源席位。仅有动画的火箭无法恢复。暂存物品按目标星球分配，目标不明时留给来源席位。个人科研可能不完整，配对与结算记录会重建。
- Starting worlds, additional colonies and reassignments follow the source records. Docked native rockets follow their platform. In-flight native rockets stay with the source seat. Remote animations cannot rebuild a rocket. Held items follow their destination world when known, otherwise the source seat. Personal research may be incomplete. Pairing and settlement records are rebuilt.
- 输出在 GTRescueOutput 下。仅分发 Galaxy4-…-P数字.sav，每人将自己的文件放入 save_files 下同名新目录（目录名去掉 .sav）。核对星球、人数和火箭，另存后验证重载。保留备份。重试前退出游戏，移走整个工作目录后重新准备，started.txt 会阻止重复运行。
- Under GTRescueOutput distribute only Galaxy4-…-P<number>.sav. Each player places their file in a new folder under save_files named after the file without .sav. Check worlds, crew and rockets, then save separately and reload. Keep backups. To retry, quit and move the whole work folder aside first. started.txt prevents repeated runs.
- 未结记录默认停止。仅在接受人员或物资丢失、重复风险后，才在新的工作目录中创建 UTF-8 文件 确认未结风险.txt，内容仅写 确认。不要分发确认文件、input.sav 或 .stage 文件。
- Pending transfers stop recovery by default. Only if you accept possible loss or duplication of crew and cargo, create a UTF-8 file named 确认未结风险.txt containing only 确认 in a fresh work folder before retrying. Never share this file, input.sav or .stage files. Diagnostic messages are in Chinese. 失败 means failure and 警告 means warning.
