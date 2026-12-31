# 缺氧多人联机 | Galaxy Together

各自开荒，跨星合作。 [更新说明 / Release notes](CHANGELOG-0.3.137.md)

[下载 / Download V0.3.137](https://github.com/xiaoxiaoOvO2659/GalaxyNativePreview/releases/tag/v0.3.137) · [安装与联机说明](Coop/native/TRIAL.md)

Steam P2P 无法连接时会自动尝试 Lobby 备用通道。请所有玩家更新到同一版本。

Start on separate asteroids. Build a colony network together. If Steam P2P fails, the mod tries the Lobby channel automatically. All players should update together.

在《缺氧：眼冒金星》中和朋友联机。每位玩家从各自的小行星开局，经营自己的殖民地。发展起来后，可以跨星输送物资、派遣复制人。朋友暂时下线时，你也可以继续玩自己的殖民地。

Play Oxygen Not Included: Spaced Out! with friends. Each player starts on a separate asteroid and runs their own colony. As your colonies grow, you can send supplies and Duplicants between them. When a friend goes offline, you can keep playing your own colony.

## 用已有存档开启联机 | Turn an Existing Save into a Multiplayer Game

你甚至可以将已有的单人存档转换为多人存档，邀请朋友加入你已经建好的殖民地，一起继续玩。

You can even convert an existing single-player save into a multiplayer save. Invite friends to join the colony you’ve already built and pick up where you left off.

## 演示说明视频 / Video walkthrough

点击观看演示 / Watch the walkthrough: https://steamcommunity.com/linkfilter/?u=https%3A%2F%2Fwww.bilibili.com%2Fvideo%2FBV1YKSAzzEbR%2F

## 主要功能 | Features

### 2–4 人常规联机，5 人及以上实验性支持 / 2–4 standard, 5+ experimental

支持 Steam 房间和 TCP 直连。页面演示为双人实机录制。

Host a Steam lobby or connect directly over TCP. The gameplay footage shows a two-player session.

### 分星开局 / Separate starting asteroids

大家先加入同一个房间，再各自选择起始小行星。同款星球也可一起开局，每人经营独立的星球。四人新档默认开启两组传送器，房主选择第一组，另外两人自动配对。

Join a lobby and pick your starting asteroids. You can choose the same type and still have separate worlds. New four-player games enable two teleporter pairs by default. The host chooses the first pair and the other two players pair automatically.

### 跨星协作 / Cross-colony cooperation

在自己经营的星球打开聊天，点击「请求协作」。在线队友可在 2 分钟内接受，随后在该星球挖掘、放置蓝图、铺管、取消工单或标记拆除。授权持续 30 分钟，双方可提前结束。按星球所有者的科技和材料核对，由当地复制人施工。仍可通过传送器跨星运送物资和复制人。

Open chat on your own asteroid and choose Request assist. Teammates have two minutes to accept. Helpers can dig, place blueprints, lay pipes, cancel orders and mark buildings for demolition on that asteroid for 30 minutes. Either side can end access early. Local Duplicants do the work using the owner’s research and materials. You can also transfer supplies and Duplicants through teleporters.

### 离线经营与续玩 / Offline play and resuming

暂时离线时，可以继续本地建造、生产和科研。读取同一局的本地存档即可自动重连。三、四人档中，房主缺席时，已配对的队友可自动直连、聊天。房主回来后优先尝试接回仍由队友保留的 Steam 房间。

Keep building, producing, and researching in your local colony while offline. Load your own save from the same session to reconnect automatically. In three- and four-player saves, paired guests can connect and chat while the host is away. A returning host first tries to reclaim the Steam lobby if teammates have kept it open.

### 共同回档点 / Shared rollback points

联机面板支持创建共同回档点，方便大家在需要时回到同一个进度节点。

Use the multiplayer panel to create a shared rollback point so everyone can return to the same point in the session.

## 如何开局 | Getting Started

所有玩家统一更新 Galaxy Together，启用「眼冒金星」。新局自动使用全员共有的游戏内容 DLC。续玩需具备存档要求的内容。

Update all clients together and enable Spaced Out! New games use shared gameplay DLC. Existing saves require the packs used by the save.

在主菜单左下角打开「联机」。房主创建 Steam 或 TCP 房间，其他玩家加入。

Open Multiplayer in the lower-left corner of the main menu. Have one player host a Steam or TCP lobby, then have everyone else join.

在房间里选择自己的起始小行星，确认传送器配对和其他开局设置后一起开始。

Choose your starting asteroid, check teleporter pairings and other settings, then start together.

## 联机提示 | Multiplayer Tips

跨星交割需要发送方和接收方同时在线。准备退出时，先确认交割已完成，并保存各自的进度。

Both the sender and receiver must be online for cross-colony transfers. Before leaving, check that any transfers are complete and save your progress.

选择「离线游玩」会停止自动连接。需要恢复时，在存档页点「一键重连」。

Offline play stops automatic connection attempts. Use Reconnect on the Saves tab to resume.

## 仓库说明 | Repository notes

当前版本 **V0.3.137**，联机协议 74。源码、根目录 DLL 与模组元数据版本一致。旧双人档可直接续玩。面板底部显示运行版本和存档模式。所有玩家请一起更新联机模组。本地模组列表无需完全相同。缺少可识别定义的只读物品会隐藏，可识别的交割中，可自动暂存缺失定义的普通货物，补齐模组后重试。

**v0.3.137** uses protocol 74. Update Galaxy Together on all peers. Local mod lists may differ. Unsupported items are hidden from subscribed views and the receiver can automatically retain unresolved cargo from recognized shipments for later recovery.

### 源码与构建 | Building from source

- [Coop/native](Coop/native) — 联机 Mod、游戏界面、Steam 和 TCP 通信及构建脚本
- [Coop/src](Coop/src) — 共享通信代码
- [Coop/multiplayer](Coop/multiplayer) — 可选的多人实验代码
- [P0/scripts](P0/scripts) — 本地游戏安装检测

在 Windows 上安装 Steam 版《缺氧》及《眼冒金星》，使用游戏构建 766861 和 PowerShell 7.2 以上版本。进入仓库根目录运行以下命令。游戏程序集从本机安装目录引用。

On Windows, install Oxygen Not Included with Spaced Out! through Steam (build 766861). Run the following command in PowerShell 7.2 or later from the repository root.

```powershell
./Coop/native/Build.ps1
```

输出目录 / Output folder — `build/native-coop/GalaxyNativePreview`

Steam 创意工坊 | Steam Workshop: https://steamcommunity.com/sharedfiles/filedetails/?id=3859567349

## 许可证 | License

Copyright (C) 2026 xiaoxiaoOvO2659

本次公开的 Galaxy Together V0.3.137 源码采用 [GNU 通用公共许可证第 3 版](LICENSE)（GPL-3.0-only）。此声明仅适用于本次发布的项目源码，不包含游戏、第三方依赖或其他版本的预编译文件。

The Galaxy Together v0.3.137 source code in this snapshot is licensed under the [GNU General Public License, version 3 only](LICENSE) (SPDX: GPL-3.0-only). This notice does not cover the game, third-party dependencies or prebuilt binaries of other versions.

This program is distributed in the hope that it will be useful, but WITHOUT ANY WARRANTY, without even the implied warranty of MERCHANTABILITY or FITNESS FOR A PARTICULAR PURPOSE. See the GNU General Public License for more details.
