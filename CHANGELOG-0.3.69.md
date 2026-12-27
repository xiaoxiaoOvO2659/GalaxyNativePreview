Galaxy Together V0.3.69 · V0.3.58–V0.3.69

请所有玩家先备份各自的存档，更新到同一版本并重启游戏。需要《眼冒金星》，联机协议 74。协作请按 V0.3.69 的流程操作。

Back up each player’s save, update everyone to the same version and restart the game. Requires Spaced Out! and protocol 74. Use the V0.3.69 instructions for assistance.

### V0.3.69 · 协作邀请与房主回归 / Invitations and host return

- 协作改由需要帮忙的玩家发起。在自己经营的星球打开聊天，点「请求协作」。队友各自接受或拒绝。邀请 2 分钟有效，授权仅限该星球，持续 30 分钟。可在聊天栏取消邀请、退出或结束协作，已下达的工单保留。重新配对或改派后需再邀请。
- 房主缺席时，直连队友可按回车聊天。消息按玩家排队，直连聊天可绕过暂停的交割。换线保留已显示消息和草稿，未送达消息不重发。修复重新输入时的光标异常，左下联机栏缩短 25%。
- 三至四人档优先接回队友保留的 Steam 房间，失败时新建，房间号可能改变。改进房主无响应时的检测及 TCP 自动回归。

- The player who needs help now starts the request. Open chat on your own planet and choose Request assist. Each teammate has 2 minutes to reply. Access lasts 30 minutes there. Either side can end it. Orders remain. Cancel, leave or end assistance in chat. Reinvite after reconnecting or reassigning the planet.
- Press Enter to chat with connected peers while the host is away. Per-player queues keep direct chat going during stalled transfers. Route changes keep history and drafts. Missed messages aren’t resent. Fixed cursor errors. The dock is 25% shorter.
- Hosts in 3–4 player saves try to reclaim the Steam lobby first. A new lobby may have a different number. Improved timeout detection and TCP rejoining.

### V0.3.68 · 建造、成就与读档 / Building, achievements and loading

- 协作扩展到多材料建筑、旋转建筑和拖铺管线，沿用原版选材、旋转及铺设工具。拆除时请检查图层筛选。
- 「更多 → 成就」默认互通已完成项。独立模式停止收发并隐藏团队记录。个人进度、Steam 成就、奖励和剧情独立。
- 局内读档等待保存写完，重新绑定联机和传送器。修复发货后读档报错，过期端口只暂停对应路线。改善直连状态显示，减少重复结算提醒。

- Pick multiple materials, rotate buildings and drag utility lines with native tools. Check the layer filter before demolition.
- More → Achievements shares completed entries by default. Solo stops sharing and hides team results. Progress, Steam achievements, rewards and story triggers stay personal.
- Loading waits for saves and reconnects the room and teleporters. Fixed a load error after shipment. Stale ports pause only their route. Clearer peer status and fewer repeat settlement alerts.

### V0.3.67 · 批量协作 / Batch orders

- 新增授权弹窗、框选挖掘、批量建造、取消工单及标记或撤销拆除。可取消所有者已有工单。按目标星球所有者的科技、位置和材料逐格核对，跳过无效格，协作不共享科研。

- Added permission dialogs, drag digging, batch builds and demolition orders. Helpers can cancel digging, construction and demolition orders, including the owner’s. Each cell is checked against the owner’s research, materials and placement rules. Invalid cells are skipped. Research stays separate.

### V0.3.66 · 协作试用与 TCP / Assistance and TCP

- 初版授权后可下达挖掘工单，放置梯子、塑料梯子、砖块、隔热砖、网格砖、透气砖和储存箱蓝图。由当地复制人施工，沙盒下也只放工单。修复建材显示为零，约每 5 秒更新，聊天栏避开选材面板。
- TCP 换址后手动输入房主新内网 IPv4，可复用有效席位码。共用对象匹配索引，限制订阅缓存和每帧工作量。

- Authorized helpers could initially queue digging, ladders, plastic ladders, tiles, insulated tiles, mesh tiles, airflow tiles and storage bins. Local Duplicants do the work, even in sandbox mode. Fixed zero material counts. Stock updates about every 5 seconds. Moved chat clear of material selection.
- Enter the host’s new private IPv4 to reuse a valid TCP seat code. Shared lookup indexes, bounded preview buffers and per-frame work limits reduce spikes.

### V0.3.65 · 分帧更新 / Preview updates

- 后台解包，分帧更新只读星球，跳过不必要的等待。逐段复核归属，可恢复异常仅重试受影响星球，完成前不确认刷新。

- Previews unpack in the background. Updates span frames, recheck ownership and skip needless waits. Recoverable failures retry only the affected world. Confirmation waits for completion.

### V0.3.64 · 分区采集 / Regional capture

- 按 32×32 格分层复用基础建筑、散落原料和动植物数据。最多连续复用 11 次，超过 60 秒下次采集时复核。位置、管网连接与流量仍每次采集，复杂设备和扩展物品沿用原处理。

- Cache basic buildings, loose materials, plants and critters in 32×32 regions for up to 11 reuses. Recheck after 60 seconds. Positions, connections and flow update every time. Complex machines and modded items keep their existing handling.

### V0.3.63 · 分区更新与交割记录 / Regional updates and transfers

- 跳过未变的 32×32 地形区，相同请求共用压缩。手动刷新、图层变化、基准缺失和定期核对仍完整更新。
- 存档 → 交割记录可查最近 256 条本机动态、双方、编号和状态，不能重放交割。

- Skip unchanged 32×32 terrain areas and reuse compression. Manual refreshes, changed layers, missing baselines and periodic checks still trigger a full update.
- Saves → Transfers shows up to 256 events with players, IDs and status. No replay.

### V0.3.62 · Steam 动态切换 / Steam failover

- 各连接独立切换新版、旧版 P2P 和 Lobby。重试复用编号和回复，连续探测成功后在请求间切回更优通道。

- Each link switches between modern P2P, legacy P2P and Lobby. Retries reuse IDs and replies. Stable routes regain priority between requests.

### V0.3.61 · 异常隔离 / Fault isolation

- 归属争议暂停相关星球的交割、传送和订阅。单条连接、传送器或对象异常尽量局部处理。核对房主时保留直连。争议期间仍可聊天和使用其他已核实路线，需稳定归属的共同存档和改派等待处理。
- 改派或共同存档准备中超时或解除暂停可取消，已开始写入则保留记录。提醒去重，可重试、继续、搁置或删除，继续和删除需再确认。删除普通提醒不会删除人员或载具。

- Disputes suspend transfers, teleporters and views on affected worlds. Other faults stay local when possible. Peer links stay up during host checks. Chat and verified routes remain available. Shared saves and reassignments wait for disputed ownership to be resolved.
- Timeouts or unpausing cancel reassignment or shared save preparation. Ongoing writes keep records. Merged alerts offer Retry, Continue, Defer or Delete. Continue and Delete require confirmation. Dismissing a notice keeps crew and vehicles.

### V0.3.60 · 房主离线续玩 / Play without the host

- 三、四人档读档找不到房主时自动直连已保存配对信息的好友，保留原席位和交割核对。聊天和连接状态随直连更新，主动轮询端显示往返延迟。房主回来后等保存完成再切回结算。选离线可停止，重连可恢复。

- Guests in 3–4 player saves use saved peer links when the host is absent. Seat and transfer checks still apply. Peer traffic updates chat and latency. After saving, guests rejoin the host for settlement. Offline stops retries. Reconnect resumes them.

### V0.3.59 · 分级订阅与界面 / View presets and controls

- 订阅页显示好友周期、逐星设置和立即刷新。右侧按玩家标注经营、等待、订阅、部分、暂停或离线。房间名单包含自己。离线保留本次会话最后收到的周期，各自倍速独立。
- 暂停订阅仍保留通信，仅地形档显示固体，低负载增加气液、建筑、工单和泉眼，标准增加管网、自动化、库存、传送器、剧情设施和遗迹，动态增加动植物和 2 Hz 人物动画，完整增加温度、病菌，动画最高 8 Hz。默认标准，保留旧设置，不匹配的组合显示自定义。
- 已揭露的剧情设施仅供观看，支持模组注册。网络忙时优先当前星球并降低动画频率，保留手动刷新。聊天旁点击「标记」，单击标点，长按拖动框选，右键取消，输入法跟随光标。更多页标明语言，本地诊断可将排查提示词复制到剪贴板并保存到 GalaxyDiagnostics，不上传日志。

- Check cycles and refresh each world in Subscriptions. The sidebar shows status. The roster includes you. The last known cycle stays visible this session when a friend goes offline. Game speeds remain independent.
- Paused keeps chat. Terrain shows solids. Light adds fluids, buildings, errands and geysers. Standard adds networks, automation, inventory, teleporters, story sites and ruins. Motion adds plants, critters and 2 Hz Duplicants. Full adds temperature, germs and up to 8 Hz animation. Standard is the default. Existing combinations are preserved as custom settings when needed.
- Revealed sites are visual only. Mods can register sites. Busy links favor the current world and slow down animations. Manual refresh still works. Select Mark beside Chat, click a tile or hold and drag an area. Right-click cancels. IME tracks the caret. More shows language. Export a diagnostic prompt to the clipboard and GalaxyDiagnostics. No logs are uploaded.

### V0.3.58 · 结算与水泉 / Settlements and geysers

- 公共结算搁置约 15 秒后在线复核，临时差异消失即恢复。冲突持续或 20 秒无响应时再次提示，不自动覆盖。
- 新占星球首次完整订阅后可切星，不额外揭开星图。建筑订阅显示已揭露的泉眼及原版动画，观看端不产出资源。

- Deferred settlements retry after 15 seconds online and resume when records agree. Persistent conflicts or a 20-second timeout prompt review without overwriting data.
- New colonies open after a full update. Map fog remains. Building previews show revealed geysers using native animations without producing resources.
