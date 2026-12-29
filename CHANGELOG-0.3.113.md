Galaxy Together V0.3.113 · 中途加入与续玩、灾星同步和大厅操作 / Late joins, Demolior and lobby controls

中文

需要《眼冒金星》。建议所有玩家更新后重启游戏，在联机面板核对 V0.3.113。网络协议仍为 74。请保留各自的存档和 GalaxyFreight 记录。

V0.3.113 · 中途加入、续玩与订阅

- 修复新玩家选人后未手动保存就退出，点「继续游戏」又回到选人界面、无法自动重连的问题。首次选人档校验通过后会单独写入原版存档目录，保留历史安全档，不覆盖已有文件。房主确认席位后立即记录连接信息，写入失败会自动重试。
- 移除旧版固定三格选人面板。新玩家使用原版选人和重新随机功能。确认后保留所选名单等待房主批准，界面尚未就绪时可以等待或重新核对。
- 新席位加入当天从第 1 周期开始显示。左上角周期、悬浮提示和队友列表使用同一计数，保留原有昼夜进度、存档时间和历史统计。旧档缺少入局日期时沿用原有计数。
- 增员后立即刷新只读星球列表，修正部分区域沿用旧缓存的问题。开启建筑订阅后能看到队友的打印舱和动画。仅地形档不显示打印舱。只读舱不参与模拟、打印或通知，已有舱体不会重复显示。
- 加入时按存档检查必需 DLC，额外拥有的内容无需一致。缺包时留在房间并在传档前提示。遇到无法预告的旧房主，下载后会在读档前复核，保留已收分片并暂停重复下载。

首次档只保留当时已保存的进度，之后仍需正常保存。旧观察档不会自动转换。回到较早的档可能出现公共采集记录差异提示，本轮复测中重连和星球订阅均可继续。

V0.3.112 · 灾星、打印通知和聊天

- 房主负责首次创建灾星。已登记的灾星按目标星球所有者的倍速和暂停状态推进，房主离线时仍可推进。重连后补报结果，避免重复推进或因旧坐标倒退。
- 按实际撞击目标触发发现和揭示。恢复原版血条、撞击区开关、落区效果与通知，同款星球互不串用，好友镜像不重复播放揭示动画。
- 陨石雨与灾星分别报告同步问题并重试。无法识别的陨石雨条目和异常轨迹会单独处理，避免干扰后续灾星或交割信息。
- 点击新打印通知会定位到自己已就绪的打印舱，即使正在查看好友的星球也能返回。定位不会消耗打印机会。
- 聊天输入法提交文字或焦点切换后，按当前草稿恢复光标和选区，候选框定位跟随插入点。

V0.3.111 · 主菜单与选图

- 主菜单联机入口和面板沿用图内拖动方式，分开记住菜单和游戏内位置，限制在屏幕范围内。双击拖柄或标题栏复位，合并邀请大厅重复入口。
- 开局前可从选图返回原邀请房间。副机暂返保留选星，房主带队返回时保留席位和 TCP 密钥，重新开放空位，清除本轮选星确认。
- 修正大厅聊天中中文后接数字会覆盖文字的问题，改进重复输入事件和回车确认候选词的处理。
- 复测高负载读档、重连与订阅期间的建筑换热，未复现非法温度。换热逻辑保持不变。

English

Spaced Out! is required. We recommend that everyone update, restart the game and check for V0.3.113 in the multiplayer panel. The network protocol remains 74. Keep your own saves and GalaxyFreight records.

V0.3.113 · Late joins, Continue and subscriptions

- Fixed Continue loading the pre-selection observer save and failing to reconnect when a new player quit without manually saving. The first verified crew save now appears in the game's save folder. Existing saves and the recovery copy are preserved. Connection details are recorded on seat approval, with automatic retries if writing fails.
- Removed the old three-slot picker. Late joiners use the game's crew selection and rerolls. The selected crew stays in place while the host approves the seat. If the screen is unavailable, wait or retry.
- New players see cycle 1 on their first day. The HUD, tooltip and player list agree while time of day, save timestamps and historical statistics stay intact. Older saves without a join date keep their previous count.
- Joining now refreshes the read-only world list immediately and clears stale area data. Building subscriptions show the remote Printing Pod and its animation. Terrain-only mode hides it. The visual copy cannot simulate, print, send alerts or duplicate a visible Pod.
- Only DLC required by the save must be enabled. Missing packs are listed before transfer, and the player stays in the lobby. With older hosts that cannot announce requirements, the file is checked before loading. Received chunks are kept and repeated downloads pause.

Continue restores the initial saved state. Save later progress as usual. Old observer saves are not converted automatically. Returning to an earlier save may flag a shared mining discrepancy. Reconnection and subscriptions continued in our test.

V0.3.112 · Demolior, Printing Pod alerts and chat

- The host creates Demolior once. Registered events follow the target owner's game speed and pauses even when the host is away. Outcomes are reported on reconnect, avoiding double advancement and rewinds from stale positions.
- Discovery and reveal now use the actual target. Restored the native health bar, impact-zone toggle, overlay and alerts. Asteroids of the same type remain distinct, and read-only views do not replay reveals.
- Meteor showers and Demolior report and retry sync issues separately. Unrecognized showers and invalid trajectories are handled individually so later impact or transfer data can still be read.
- Printing alerts take you to your own ready Printing Pod, even while viewing a friend's asteroid, without spending a print.
- Chat restores the caret and selection for the current draft after IME input or focus changes. Candidate placement follows the insertion point.

V0.3.111 · Main menu and map selection

- The menu launcher and panel use the in-game drag controls, remember separate positions and stay on screen. Double-click the handle or title bar to reset. Removed a duplicate lobby launcher.
- Before launch, return to the original invitation lobby from map selection. Guests can step back and keep their choice. When the host takes everyone back, seats and TCP keys are kept, free slots reopen and map confirmations reset.
- Fixed digits overwriting Chinese text in lobby chat and improved handling of duplicate input events and Enter when confirming IME candidates.
- High-load reload, reconnect and subscription tests did not reproduce invalid building temperatures. Heat exchange logic is unchanged.
