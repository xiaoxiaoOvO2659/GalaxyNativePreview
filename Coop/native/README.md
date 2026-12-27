# Galaxy Together · 0.3.69

## V0.3.69 协作邀请、聊天与房主回归 / Invitations, chat and returning hosts

- 需要帮忙时，切到自己经营的星球，打开聊天并点「请求协作」。在线队友各自接受或拒绝，未回应的邀请 2 分钟后失效。接受后请切到邀请中的星球，使用当地科技、材料和复制人施工。双方都需更新。
- 授权只对受邀的星球有效，持续 30 分钟。星球所有者可在聊天中取消请求或结束协作，帮忙的人可退出协作。已下达的工单保留。换线重新配对后需重新邀请。
- 左下联机栏缩短四分之一。房主不在时，已直连的队友可用回车聊天。切换连接时保留本局已显示的消息和未发送的草稿，未送达的消息不会自动重发。
- 三至四人档中，原房主回归时优先接回仍由同局队友保留的 Steam 房间。原房间失效时会另建房间，房间号可能改变。TCP 通过原有配对信息重新核对房主。
- On your own planet, open chat and choose **Request assist**. Online teammates have two minutes to respond individually. After accepting, visit the named planet and use the owner's research, materials and local crew. Both players need this update.
- Access lasts 30 minutes on that planet only. The owner can cancel the request or end assistance. Helpers can leave through chat. Existing orders remain. A new connection requires a fresh invitation.
- The in-game dock is 25% shorter. Connected peers can chat with Enter while the host is away. Messages already shown and unsent drafts stay visible during route changes within this session. Unconfirmed messages are not resent.
- In three- and four-player saves the host first tries to reclaim the Steam lobby retained by verified teammates. A replacement lobby may have a different number. TCP rechecks the original host using the existing pairing.


## V0.3.68 协作建造与成就 / Cooperative construction and achievements

- 双方更新后，切到好友星球，在聊天栏请求协作。获准后用原版建造菜单逐项选材，用原版旋转快捷键调整朝向，按住鼠标拖动铺设管线。使用拆除工具时请检查右下角的图层筛选。
- 建造按目标星球所有者的解锁项目和可用材料核对，由当地复制人施工。访问者不会因此解锁科技。旧版协作仅支持原有基础蓝图。
- 联机面板 → 更多 → 成就。默认互通游戏内已达成的成就。切换到独立后，本席停止收发并隐藏团队结果，恢复互通可再次查看。个人进度、Steam 成就、奖励和剧情触发仍按各自游戏规则处理。
- 房主离线时，左下角的状态也会参考正在通信的好友。过往的交割提醒不会持续覆盖当前核对状态。
- 在游戏内加载存档时，等待正在执行的保存完成，重新绑定新档的联机和传送器。修复已发送货物的存档重新加载时可能出现的空引用。若读档后仍有真实结算差异，请在存档页核对。
- Update both clients. Visit another player’s planet and request assistance in chat. Once approved, select each material in the original build menu, rotate with the usual controls, or drag to lay utilities. Check the layer filter before dismantling.
- The owner checks local research and materials. Local duplicants carry out accepted orders. Visiting a planet grants no research. Older clients retain basic plans only.
- In Multiplayer → More, team achievements are on by default. Solo mode stops sending and receiving and hides team results until re-enabled. Personal progress, Steam achievements, rewards and story triggers remain separate.
- The connection indicator accounts for active peers while the host is away. Past transfer notices no longer mask the current check.
- Loading from a running game waits for pending saves, then rebinds the room and teleporters to the selected save. Fixed a possible null reference when loading a save after sending goods. Review genuine settlement discrepancies in Saves.

## V0.3.67 跨星球协作 / Planet assistance

- 双方更新后，在好友星球的聊天栏点「请求协作」。所有者可在弹窗允许或拒绝，授权最长 30 分钟，随时可用聊天栏撤销。掉线或改派后需重新请求。
- 使用原版工具连续挖掘、批量放置下列七种基础蓝图、取消挖掘与施工、标记拆除或撤销拆除。所有者的复制人负责实际工作。取消也能影响所有者已有的工单。
- 授权只提供目标方的基础建造选项和建材用量。所有者逐格复核位置、科技与用料。协作不会赠送科技或科研进度。
- Update both clients. On a friend's planet, request assistance in chat. The owner can allow or decline in a dialog, and revoke in chat. Access expires after 30 minutes or on disconnect or reassignment.
- Use native tools to drag dig orders, place batches of the seven basic blueprints below, cancel construction or digging, mark buildings for demolition or undo those marks. This includes the owner's existing orders. Local workers do the work.
- The owner checks placement, research and materials per cell. Assistance never grants research points or unlocks.

## V0.3.66 订阅与授权协作试用 / Subscription and assistance preview

- 建材修订版需双方更新。授权后，原版建造菜单显示目标星球可用的基础建材，约每 5 秒更新。只供选材，提交时由所有者复查，不转移库存或解锁材料。
- Both players need the materials fix. After approval, the build menu shows available basic materials on the target planet, refreshed about every five seconds. The owner checks each order again. This does not transfer inventory or unlock resources.

- 接收端按帧处理只读场景。普通物体共用匹配索引，只有同位置同类型重叠时额外分组。缓存只保留清空后的常规容量。
- TCP 换址后，在联机存档的 TCP 连接页输入可信房主的新内网或虚拟局域网 IPv4，点「用原席位码连接此 IP」。未配对或房主重发了席位码时请改用新码。
- 双方使用本版并在线。查看好友星球，打开聊天，点「请求协作」或输入 /assist。所有者核对请求人和世界编号，输入 /allow 编号 或 /deny 编号。单次授权 30 分钟，同一对玩家同一方向只保留一个目标。/revoke 撤销全部授权，回自己星球也可以在聊天框点「撤销全部协作」。掉线、换房或改派需要重新请求。
- 开放原版挖掘和基础蓝图（梯子、塑料梯子、砖块、隔热砖、网格砖、透气砖、储存箱）。采用默认朝向、单材料、优先级 5。所有者检查位置、科技和材料后放置，完成时间取决于当地复制人。沙盒仍只放工单。队列满时请分小批重试。
- Read-only updates are sliced across frames and reuse cleared matching buffers. After a TCP address change, enter the trusted host’s new private IPv4 and select “Use saved seat at this IP”. Use a fresh code if the host replaced the previous seat.
- Both players need this version. View a teammate’s planet and choose Request assist in chat or type /assist. The owner checks the sender and world, then can also type /allow NUMBER or /deny NUMBER. Access lasts up to 30 minutes for one world per direction. Use /revoke to revoke all. Reapply after disconnect, room changes or reassignment.
- Only dig orders, ladders, plastic ladders, standard, insulated, mesh and airflow tiles and storage bins are supported. The owner checks research, location and materials. Orders use a single material, default orientation and priority 5, even in sandbox. Wait for local workers. Retry smaller batches if busy. Other tools remain read-only.

## V0.3.65 订阅接收端分帧处理 / Frame-budgeted subscription updates

- 大型只读星球的场景数据在后台解包，原版对象校验、查找和更新仍在游戏线程分帧执行。没有移除或创建对象时跳过对应等待。
- 每次继续应用前复核订阅归属。可恢复异常仅重试对应星球，不提前确认刷新。手动刷新、存档格式和交割凭据保持不变。
- Large read-only world previews unpack in the background. Validation, matching and updates of game objects run in slices on the game thread. Updates skip unnecessary waits when no objects are removed or created.
- Each slice rechecks ownership. Recoverable failures request a fresh preview for the affected world without acknowledging an incomplete update. Manual refresh, save formats and transfer receipts are unchanged.

## V0.3.64 分区域采集 / Regional capture

- 多人只读订阅按星球、32×32 格区域和图层记录变化。复用符合条件的基础建筑、散落原料和动植物的采集结果。仍检查位置、管网连接和流量等动态数据，复杂设备和扩展物品沿用原有处理。
- 首次订阅和无基准请求重新核对对象。连续复用最多 11 次，超过 60 秒的缓存下次采集时重新核对。交割、存档、订阅选项和网络格式保持不变。
- Multiplayer previews track changes per world, 32×32 region and layer. Eligible structures, loose materials, plants and critters reuse cached data. Position, utility links and flow remain live. Complex equipment and extended items retain the existing capture path.
- Initial and baseline-free requests recheck objects. Cached entries are rechecked after 11 consecutive reuses or 60 seconds, whichever comes first at capture time. Transfers, saves, subscription controls and wire formats are unchanged.

## V0.3.63 分区更新与交割记录 / Regional updates and transfers

- 多人只读订阅按 32×32 格跳过未变化的地形。立即刷新、图层变更、基准丢失和定期核对仍走完整解析。相同请求和基准可共用压缩任务。
- 「存档 → 交割记录」查看最近 256 条本地动态、收发玩家、编号和状态。异常沿用原处理入口。记录仅供查阅，不用于重放货物或替代存档。
- Multiplayer previews skip unchanged 32×32 terrain regions. Manual refreshes, layer changes, missing baselines and periodic checks retain full parsing. Identical requests can share compression.
- Saves → Transfers shows up to 256 local events with participants, IDs and status. Review pending issues through existing controls. The log is informational and cannot recreate cargo or replace a save.

## V0.3.62 Steam 动态切换 / Live Steam failover

- 联机中请求超时会尝试其他可用通道。新版和旧版 P2P 都不通时使用 Lobby。更优通道连续探测成功后，在请求完成时切回。切换沿用原请求编号，重复请求复用响应。
- Stalled requests can move between modern P2P, legacy P2P and Lobby. After repeated successful probes, the client returns to a preferred path between requests. Retries reuse the original sequence and cached response.

## V0.3.61 联机异常隔离 / Multiplayer fault isolation

- 争议星球暂停跨星交割、传送与只读更新。无关玩家可以聊天和使用其他已核实的路线。房主及当事人保留归属裁决、回档和放弃入口。共同保存、改派等需要稳定归属的操作仍需等待。
- 改派或共同保存准备期间超时、解除暂停时，取消本次准备并保留原归属。房主可以暂停后重试。写入已经开始时保留交割记录，等待保存，无法安全完成时请核对安全档。建议所有人同时更新以支持取消回执。
- 好友直连时后台探测房主。TCP 核对房间探测响应，Steam 等待房间身份和通信握手，安全切换前保留好友连接。
- 单个直连、传送器扫描或订阅对象异常优先局部处理。核对提醒支持重试、继续、搁置和删除，继续和删除需再次确认。删除普通提醒不删除人员和载具，也不代替保存确认。

- Disputed worlds suspend transfers, teleportation and read-only updates. Chat and verified routes elsewhere stay available. Ownership decisions remain with the host and claimants. Shared saves and new assignments still require settled ownership.
- A timeout or unpause during preparation cancels that attempt without changing ownership. The host can pause and retry. Once writes begin, keep the transfer record and wait for a durable save. Check safety saves if recovery is needed. Update all players together for cancellation acknowledgements.
- Peer sessions stay available during host discovery. TCP checks the paired probe reply. Steam checks lobby identity and a transport handshake before switching when safe.
- Individual route, teleporter scan and subscription errors are handled locally where possible. Review notices offer Retry, Continue, Defer and Delete. Continue and Delete require confirmation. Removing a notice never removes crew or vehicles or confirms an unsaved transfer.

## V0.3.60 房主离线自动联机 / Automatic peer reconnect

- 好友直连时聊天和连接指示以好友的有效消息计时。只接收请求的玩家显示已连接，主动轮询的玩家显示实际往返时间。
- 三、四人存档中曾经一起联机并保存过有效直连信息的好友，读入各自分档后优先找房主。房主不在线时自动尝试连接同档好友，不用再点好友直连。第一位上线的玩家可以边经营边等待。
- 这是同档玩家间的直连组，不会另设房主。仍按原有席位、分支、星球归属和交割凭据核对。公共资源等原房主回来再结算。选择离线游玩可停止自动连接，一键重连可恢复。
- TCP 需要彼此地址可达，房主返回时使用原地址和席位码。Steam 需要原账号和可用的好友通信，房主上线后根据配对信息及 Steam 好友状态寻找并核对当前房间，等本地保存完成后切换。隐身、好友状态不可见或缺少直连记录时可能仍需邀请。手动切换直连时保留手动返回入口。
- Chat availability follows verified peer traffic while the host is away. Polling players see measured round-trip latency. Responders without a latency sample see Connected.
- In three- and four-player saves, load your own seat as usual. If the original host is away, previously paired guests automatically try to reconnect to each other. The first guest can play while waiting.
- Guests form a peer group without electing a new host. Ownership, branch and delivery checks still apply. Shared settlement waits for the host. Choose offline play to opt out and Reconnect to resume.
- TCP needs reachable peer addresses and the original host address and seat codes. Steam uses the paired account, friend presence and lobby metadata. The automatic group returns after local saves finish. Hidden presence or missing routes may require a new invitation. Manual direct mode still offers manual return.


## V0.3.59 标记、输入法与特殊设施 / Pins, input and world sites

- 在聊天右侧点击“标记”，单击地图标点，长按拖动框选，右键取消。输入法按聊天光标位置定位，窗口缩放后重新计算。更多页显示当前语言模式。网络忙时降频会让复制人动画降低刷新频率，并优先更新当前看的星球，保留手动请求和游戏倍速。
- 本地诊断的“导出提示词”将只读排查步骤复制到剪贴板，并保存到 GalaxyDiagnostics 目录。粘贴给本机智能体，补充故障时间和现象即可。不会自动上传日志。
- 订阅页直接显示各玩家的周期、分档设置和立即刷新按钮。右侧星球列表的玩家名后显示经营、订阅或离线状态。「房间与改派」的在线房间列表也包含自己。好友离线后在本次会话中标明离线，保留最后收到的周期。没有样本时等待同步。周期只用于显示，游戏倍速仍各自独立。
- 按预期负载从左到右选择。暂停订阅保留通信，停止远端画面更新。仅地形更新固体。低负载增加气液、建筑、工单和喷泉。标准增加管线、自动化、剧情设施、物品库存和遗迹。动态增加动植物与 2 Hz 的复制人动画。完整再加温度、病菌，人物动画上限调至 8 Hz。网络忙时可能自动降频。
- 新配置默认使用标准档。原有设置按原开关、频率保留，组合不对应新预设时显示自定义。未请求的普通图层可能保留上次画面。特殊设施仅显示已揭露对象的外观和动画，不运行任务、奖励或物理。建议双方同版。
- Click Pin beside Chat, then click a tile or hold and drag for an area. Right-click cancels. The IME follows the caret. More shows the language setting. Slow link assist prioritizes the current world and reduces remote animation updates without changing local speed or manual requests.
- Diagnostics → Export prompt copies read-only instructions and saves them under GalaxyDiagnostics. Paste them into your local assistant with the incident time and symptoms. No logs are uploaded automatically.
- The subscription tab shows cycles, presets and refresh controls. The asteroid list shows each player’s management, subscription or offline status. The room roster includes you. Offline seats retain the last known cycle for this session. This display never controls anyone's clock.
- Presets run from lower to higher expected load. Paused keeps communication active. Terrain updates solids. Light adds fluids, buildings, errands and geysers. Standard adds networks, machines, goods and relics. Motion adds wildlife, plants and 2 Hz Duplicants. Full adds temperature and germs and raises the animation cap to 8 Hz.
- New profiles default to Standard. Existing layers and timers stay intact, with unmatched combinations shown as Custom. Unrequested layers may retain their previous view. Revealed sites use display-only animations without running quests or rewards. Use matching versions.
- Mod API · Call GalaxyCoop.Native.GalaxyContent.RegisterSiteView(prefabId) on both clients before loading a colony for standalone saved POIs with a native animation controller. This does not register transfer data or scripts.

## V0.3.58 公共结算恢复与水泉显示 / Settlement recovery and geyser views

- 在线搁置公共结算约 15 秒后，双方自动重新核对。临时差异消失时恢复正常，仍有冲突则再次提醒房主。重新核对不会自动批准覆盖。
- 新占领的星球优先请求完整订阅，首次成功接收后可在星球列表中查看，不额外解锁星图。多人模式的建筑订阅可显示已揭露的水泉等喷泉动画，观看端不生成真实喷泉。双方建议使用同版。
- Deferred settlements are checked again after about 15 seconds online. Transient differences can clear automatically. Remaining conflicts return to the host for review. A retry never approves an overwrite.
- Newly claimed worlds request a fresh view and appear in the world list after receipt without revealing extra chart tiles. Multiplayer structure subscriptions display revealed geysers using native animations without running another emitter. Use the same mod version on both ends for these features.

## V0.3.57 游戏版本兼容 / Game build compatibility

- 以本机运行时构建号为准。仅程序集标识不同可直接联机。构建号与 766861 不同或读取失败时，可选择继续联机或保持离线，重新打开联机面板可再决定。本次同意仅在当前游戏进程有效。
- 诊断中分别显示构建号、程序集标识、联机协议、选择及未加载的补丁。单个补丁加载失败时继续安装其余补丁。不同版本的游戏可能无法读档或交割，请备份双方存档。仍需眼冒金星和兼容的联机协议。
- The running game build is checked separately from the assembly ID. A different ID alone is allowed. On an unknown or untested build, choose whether to connect for this session or stay offline. Reopen Multiplayer to reconsider.
- Diagnostics list the build, module ID, protocol, decision and skipped patches. A failed patch does not prevent later patches from loading. Back up both saves first. Save loading and transfers may fail across builds. Spaced Out! and a compatible network protocol are still required.

## V0.3.56 共同开局进度 / Shared setup progress
- 选星和选人时，顶部显示所有玩家的初始星及确认状态。↔ 标出传送器连接的两名玩家。拖动标题可移动面板。
- 房主可以提前确认自己的名单，也可以沿用原版出发流程。选人确认与选星确认分开计算。
- 按 Enter 后可直接输入，Esc 收起。中文组词期间的回车不发送。Windows 候选框跟随光标，具体显示取决于输入法。
- Press Enter to type and Esc to close the chat panel. Enter during IME composition does not send a message. Windows candidate placement depends on the active IME.
- Both setup screens list every player's starting asteroid and readiness. A ↔ marks each end of the teleporter link. Drag the title to reposition the panel.
- The host can mark their crew ready before launch or proceed as usual. Map and crew confirmations are separate.

## V0.3.55 联机容错 / Connection resilience
- 远端显示、订阅调度、诊断采样等独立重试。Steam 房主信息短暂缺失时保留房间。仍需核对身份和交割凭据。
- Retry display, subscription scheduling and diagnostic tasks independently. Keep the room through brief Steam owner lookup failures. Identity and transfer checks remain in place.

## V0.3.54 公共结算与断线恢复 / Public settlement and reconnect

房主可选择「稍后处理」，在房间页点「重新核对公共结算」返回。等待时可以继续经营、聊天、查看订阅和本地保存。冲突双方的交割与公共结算需等核对完成。采用房主星图资源会丢弃该次冲突的旧公共结算记录，保留各自殖民地和库存。

房主确认后等待好友当前连接的回应，双方分别保存后才报告完成。未完成的选择会随原配对重连继续。记录变化则重新询问。请所有玩家一同升级，旧版副机无法回应新版确认请求。

Choose Review later to keep playing and return via Review public settlement in Room. Local play, chat, read-only views and local saves remain available. Transfers between the affected seats and their public settlement wait for resolution. Choosing host resources discards old conflicting public records and keeps local colonies and inventories.

The host waits for a live response and both local saves before reporting completion. Reconnect with the same pairing to resume a pending choice. Changed records require a new choice. Update every player together. Older guests cannot answer the new confirmation request.

## V0.3.53 读档自动连接 / Auto-connect on load

- 载入有本机配对记录的多人档，核对席位后约 3 秒自动沿用上次的 Steam 或 TCP 连接。房主自动开房，副机自动查找。新电脑、从未配对或记录不可用时先手动建立一次连接。
- 连接期间或在房间中选择「离线游玩」，当前电脑会记住这局游戏中该席位的选择。正常退出游戏不会关闭自动连接。在「存档」点击「一键重连」即可恢复。主动离线不会删除重连记录。
- After loading a paired save, the host reopens the room and guests reconnect over the last Steam or TCP connection after about three seconds. Pair manually once on new machines or if no valid local record exists.
- Choose Play offline to stop automatic connections for this save and seat on this PC. Quitting normally keeps auto-connect enabled. Select Reconnect in Saves to turn it back on.

## V0.3.52 一键重连 / Steam reconnect

- 双方更新后，各自载入同一局的席位档，打开「存档」点击「一键重连」。房主重建的续玩房间会允许 Steam 好友加入，好友无需重发房号或邀请。首次共同开局仍按原流程。建议房主先点。
- 沿用已有重连记录。旧档首次按存档标识查找，成功配对后在本地记录房主。好友状态不可用时尝试原房间，仍可手动邀请或使用房号。多个匹配房间请接受指定邀请。未保存过重连记录的席位需要首次配对。
- Both players should update, load their own save for the same game and choose Reconnect on the Saves tab. Start with the host. Recreated Steam rooms allow friends to join. Initial setup is unchanged.
- Existing reconnect records work without conversion. The client looks up the save among Steam friends, checks the lobby and remembers the host locally on pairing. If discovery is unavailable it tries the saved room. Use an invitation for ambiguous matches or if there is no reconnect record.

## V0.3.51 氧气、食物与复制人通知 / Oxygen, food and duplicant alerts

- 订阅星球的个人诊断不触发本方警报，保留陨石诊断及公共事件。电路及自动化过载按实际线缆位置过滤。
- 氧气日报从本次加载起过滤远端生产和呼吸记录，保留历史日报。制氧设施、食品生产、卫生及医疗检查排除好友设施。观看好友星球时，冷藏检查使用本方有复制人的星球。
- Suppress personal diagnostics on subscribed worlds and keep meteor and shared event alerts. Trace circuit overloads to the affected wire. Exclude peer oxygen sources and breathing from new report entries. Tutorial checks use local facilities and a populated local world when inspecting a teammate's planet. Existing reports are unchanged.

## V0.3.50 星球通知隔离 / Local colony alerts

- 通知栏按星球归属显示建筑缺料等原版对象提醒。切到好友星球时继续显示自己负责的星球通知。相同标题只统计本方来源。改派后重新核对仍有效的通知。
- 保留建筑状态图标、公共消息和联机提醒。缺少可定位来源的全局汇总仍由原版显示。
- Filter world-specific alerts before the game groups them by title. Viewing a teammate’s planet does not switch your alerts. Recheck active alerts after ownership changes. Status icons, shared messages, multiplayer prompts and notices without a known world source remain available.

## V0.3.49 部分在线改派与交割恢复 / Transfers and recovery with absent players

- 改派星球或在轨火箭时，房主、移交者和接收者需在线并暂停。其余人可以离线或继续本地游戏。接收火箭仍需空闲平台。完成后刷新订阅和重连记录。请所有玩家一起更新，尤其是改派含暂存货物的星球时。
- 目标星球的暂存和搁置货物随改派转移。原始数据、交割编号、来源和处理状态保留。打开「更多」管理搁置货物。重试只处理这一笔，继续转入自动还原，搁置保留原状。继续和删除均需二次确认，删除仅丢弃该笔纯货物。处理后请保存。
- 若原版交割档已写完、回执尚未发出，从原来载入的同一份存档进入时自动核对可恢复的交割档。通过模组历史页明确选择的回档优先。无完整存档时不凭临时文件生成实体或签收，重连后由双方已保存的交割记录续传。磁盘持续不可写或世界写入中断时，请先排除存储问题，保留各自存档和 GalaxyFreight 目录。
- The host, sender and recipient pause to reassign a world or orbiting rocket. Other seats can be offline or keep playing locally. Rockets still need a spare pad. Subscriptions and reconnection records refresh after completion. Update all players together.
- Held and unresolved cargo follows its destination world, including raw bytes, original ticket and status. Under More, Retry attempts one shipment, Continue enables automatic restoration, Hold leaves it queued and Delete discards that cargo only. Continue and Delete require confirmation. Save after making changes.
- If a transfer save was flushed before a crash, loading the exact original file checks for a matching recovery checkpoint. Explicit history selections take precedence. A pending file alone never creates objects or confirms delivery. Reconnect to resume from durable records. Keep the saves and GalaxyFreight folder if storage or world writes fail.

## V0.3.48 订阅、扩展内容和本席回档 / Subscriptions, content and local saves

- 自动调节开启时，优先刷新当前观看的星球，轮流处理同一玩家的其他星球。后台策略为降频且使用默认实时周期时，离开三分钟后会进一步降频。首次同步、手动刷新、自定义间隔和按游戏周期计时保留。实时变更按 16 × 16 格和图层组合打包，最早的变更优先。
- 同一帧的相同星球及图层请求共用一次采集。压缩与差量仍按照各连接独立计算。重连首次重新获取完整基准，避免应用错误的回档前版本。
- 扩展模组可以显式注册旧数据读取器。注册内容或通知内容就绪时，重新检查未解析物品。玩家明确搁置的货物仍须手动恢复。没有匹配的物品、组件或格式时保留原记录。
- 存档页按当前世界和本席列出本地备份、交割记录和共同存档。点击分类切换，用左右箭头翻页。离房后双击确认读取，最终载入前重新校验。共同档由房主在共同回档流程中核对。独立历史档允许交割记录不同，回档可能使本地实体和对方已收内容同时存在。
- With adaptive mode enabled, the foreground world gets priority while background worlds rotate. Timed defaults slow further after three minutes away. The live event queue groups nearby changes by layer. Matching readers share capture work and retain individual baselines.
- Local content providers can opt into reading previous revisions. Deferred items retry on registration or notification. Explicitly held shipments stay held.
- Use the category and arrows on Saves to browse local backups, transfer points and group saves. Leave the room to load a local save. Group restore stays host-coordinated. Independent rollback can reintroduce previously transferred entities.

## V0.3.47 观众与交割队列 / Spectators and held shipments

- 房主读入已有多人档并开房。没有本人档的好友从主菜单进房，选「没有本人存档 · 以观众身份等待分配」。房主在「房间与改派」批准空席位。副机载入空席档后，房主用原有改派功能交给对方星球。
- 只发放本次单人转多人时生成、尚未签发的无星球好友档。房主须保留原 Invites 目录。TCP 使用对应席位码。房间没有可用空档时只能等待或使用原有增员流程。请勿把同一份好友档另行交给其他玩家。
- 续玩首轮席位凭证或本地模拟归属对不上时，保留本地进度，转为等待。游戏中收到空档请先保存当前游戏，再按提示载入。多人房间仍最多 4 人。0.3.46 仅支持共有的基础协议，建议所有人使用本版。
- 可辨认的异常货物选「搁置」会把整批原文存入接收方存档，写入后才签收。在「更多」中还原或二次确认删除。删除和恢复后请保存。人员、载具和破损通信片段不能当作普通货物签收。
- 写入失败保留当前交割，自动重试。请保持客户端运行并检查磁盘空间及目录权限。未成功保存时请勿强制退出。临时记录不能单独还原整个存档。
- Join a running host from the menu and request spectator access. The host can issue an unused empty invitation from the original solo split and assign a planet after the guest loads. Keep the Invites folder and use the matching TCP seat code. Never distribute the same save twice. Four participants maximum.
- An unverified initial seat or conflicting local ownership keeps the local save separate. Save your current game before switching to a downloaded seat. Update both peers for visitor support.
- Hold saves the raw shipment before acknowledgment. Restore or confirm deletion in More and save afterward. People, vehicles and unidentified frames are excluded. Disk failures retry while running. Keep the game open and check storage permissions. A pending record is not a full save.

## V0.3.46 异常处理 / Review actions

联机面板显示「待处理」时，可重试、继续、搁置或删除。「继续」与「删除」需二次确认。请先看提示中写明的处理对象。

- 已核对编号、路线和类型的纯货物，即使整批无法拆解，也能继续接收并暂存原始数据。确认删除会放弃整笔纯货物。保存后才签收。真正损坏的内容可能无法还原。
- 只有通信残片时，继续将它保存在 GalaxyFreight/Four/Unparsed 内供排查。删除只放弃残片。都不产生签收，双方仍按原交割记录继续核对。勾选记住后只匹配本次连接同一玩家的完全相同残片。请勿公开原始数据。
- 没有可接收货物的提醒，继续保留进度，删除只清理错误提示。搁置后重新打开联机面板可再次处理。待签收的原交割仍可能占用同一对玩家的线路。
- 未通过身份、归属、版本或分支核对的操作不能执行。写入中断仍需读取安全档。重试时会重新核对或打开对应入口，不替你确认回档。

Retry, Continue, Hold and Delete are available in review prompts. Continue and Delete require confirmation. Check what the prompt refers to.

- Verified cargo-only transfers with unreadable contents can be saved intact or discarded as a whole. A receipt requires a successful save. Corrupt data may never decode.
- For an incomplete message, Continue archives the fragment under GalaxyFreight/Four/Unparsed. Delete discards only that fragment. Neither acknowledges goods. Remember applies only to identical fragments from this peer for this connection. Keep raw files private.
- For notices, Delete clears the alert only. Reopen Multiplayer after Hold. A pending delivery may still occupy its pair. Failed ownership, identity, version or branch checks and interrupted writes require resolution.

## V0.3.45 单项异常处理 / Isolating individual failures

多人房间中，交割数据不完整时打开联机面板查看受影响的玩家。可以先搁置，其他玩家继续收发，稍后点「重试该交割」。如果能识别出独立的异常货物组，仍可选择「继续」暂存或「删除」并二次确认。无法识别边界的数据不会被当作货物签收。

已知边界的实时画面错误、只读星球分片损坏和自动化信号解析异常分别处理。星球画面会请求刷新，异常信号等待后续更新。交割过程中已改动本地世界但未成功保存，仍须按提示恢复安全档。身份、席位、分支和归属异常不能强行确认。

For an incomplete transfer, open Multiplayer to review the affected player. Hold the transfer or retry it later. Other links remain available. Individually identifiable cargo can still be deferred or discarded after confirmation. Unframed data never counts as a receipt.

Read-only snapshots can refresh after a damaged slice. Invalid automation signals wait for the next update. Interrupted writes after local mutation still require safe save recovery. Identity, seat, branch and ownership checks remain mandatory.

## V0.3.44 异常物品暂存 / Deferred cargo

多人纯货物交割不再按对方的物品目录预先拦截。遇到异常，接收方可以重试或搁置。二次确认「继续」后，正常物品照常接收，暂时无法解析的组连同嵌套库存按收到的原始数据写入接收方存档。即使整批都无法解析，也能暂存。安装相应模组并重启读档后会自动尝试还原，也可在「更多」点击「还原暂存物品」。无法还原时仍保留数据。只有确认「删除」才会丢弃整笔纯货物，无法退款。记住处理方式默认关闭。人员和载具不参与货物删除。请勿使用旧版覆盖含暂存物品的存档。

Cargo transfers no longer require matching item catalogues. Retry or hold a shipment, or confirm Continue to receive valid items and store unresolved rows with their serialized contents in your save. Install the required mod and reload to retry automatically, or retry via More. Failed rows remain stored. Confirming Delete discards the entire cargo-only shipment without refund. Remembering a choice is optional. Never resave deferred cargo with an older build.

检测到其他联机模组时可自行决定是否继续。好友直连核对失败后，单独等待 10 秒再尝试建立连接。交割仍须核对身份、归属和存档，保存成功后才签收。

Other networking mods trigger a warning with a choice. Failed direct peer checks retry after ten seconds. Transfers require valid identities, ownership and saves. Receipt follows persistence.

## V0.3.42 核对提醒 / Review options

联机入口出现「待处理」时，打开面板查看原因。多人交割写入前的校验错误可以搁置，处理后再重试原交割。搁置不会签收或删除物资。版本、席位或存档核对失败时，可查看连接选项、存档与恢复或本地诊断。写入中断时请重新读取安全档。关闭提醒不会放行不兼容的数据。

Open multiplayer when the launcher says Review. Hold a failed pre-commit transfer or retry the original after fixing the issue. Holding it does not acknowledge or discard cargo. Check connection settings, saves or diagnostics for seat or protocol conflicts. Reload a safe save after an interrupted write. Dismissing a notice does not accept incompatible data.

## V0.3.41 只读订阅故障隔离 / Read-only subscription recovery

单个建筑、物品、复制人外观或火箭预览异常时，跳过受影响的显示并限频提示。星球数据无法解码时重新请求。异常聊天和延迟样本可单独忽略。实际交割仍须完整还原，数据帧损坏和归属冲突仍受保护。

A failed object or crew preview is skipped with a rate-limited warning. A damaged view triggers a fresh subscription. Invalid chat and latency samples can be ignored independently. Actual handovers still require complete data and valid ownership.

## V0.3.40 物品显示与交割

金属矿电池等物品按实际制作材质同步。只读星球出现异常物品时，跳过该物品并限频提示。若实时场景包无法解码，重新请求对应星球。实际交割仍需接收方能还原货物，避免错误签收。

Items such as metal ore power banks retain the material used to make them. Invalid display items are skipped with a rate-limited warning. A failed live scene decode requests a refresh for the affected world. Deliveries still require a valid payload before acceptance.

## 连接状态

多人存档进入游戏后，联机面板顶部显示通道和往返延迟。收、发为最近约 2 秒的房主通道业务速率。房主看合计，副机看与房主之间的流量。大订阅分批传输，聊天和交割优先。等待期间请保留房间，避免反复重新测试。

## Steam 房间号和邀请

房主先点「创建 Steam 房间」。默认仅限邀请。需要绕过聊天邀请时，点「开放好友并复制房号」，把数字发给好友。此操作允许 Steam 好友和受邀者加入，不公开列出。房间关闭后号码失效，重新建房请重新复制。

好友在联机大厅或续玩档的「房间与改派」中选择「Steam 房间号」，粘贴后点「加入 Steam 房间」。原来的邀请和 TCP 连接仍可用。房号不能代替 TCP 席位码。续玩请读取同一局自己的存档。

进入房间后，房间消息和 P2P 探测并行。房间消息先核对连接。显示「房间握手成功，等待 P2P」说明已收到房主确认，游戏通信仍在测试。新版 Steam 会话报告失败或等待约 3 秒仍无有效回复时，多人房间会同时测试旧版 P2P。先收到有效回复的通道承载本次连接，使用旧版时会在好友端等待开局处显示「旧版 P2P」。两种 P2P 都未连通时，约第 10 秒开始尝试 Lobby 房间消息。看到「Lobby 备用」表示已选中该通道。该通道会加密、分片、确认并重传数据，速度可能较慢。房间内可混用三种通道。双方都需升级才能使用备用通道。持续失败时请在双方离房前分别导出连接诊断，并注明谁是房主。

## 断线后继续游戏

- 所有人更新到 0.3.47。各自读入同一局、原席位的存档。选「存档 → 一键重连」优先找原房间。房主重建了 Steam 房间时，使用新邀请。
- 三、四人档中，已交换直连信息的好友可以在「房间与改派」切换到好友直连。主动切换时，请其他好友也切换。收到邀请后可直接选择「接受邀请并切换」。需要返回旧房间时点「返回原房间」。切换前等当前写档结束。
- 等待响应时本地游戏继续。临时网络故障自动重试，原房间重试间隔从 2 秒逐步延长到 20 秒，不限制次数。进入 Steam 房间后的连接探测每 30 秒重试一轮。点击「离开房间」停止重试并独自经营。退出游戏后不在后台重连。
- 传输中断期间，必须在线确认的交割、改派和共同存档等待相关玩家恢复。旧 Steam 房间已经关闭时，需要房主邀请加入新房间。账号、版本、存档或实际归属不符时按提示核对。
- 交割凭据缺失时按所选存档补建。只有分支编号变化且本地星球归属相符时，沿用本地进度，刷新订阅副本。真实归属冲突仍需处理，不能让同一星球由两端同时经营。
- 公共结算冲突时，房主在「房间与改派」核对玩家并确认使用房主公共资源。旧分支的公共结算不重放，不覆盖殖民地或本地库存。各自回档可能产生两份实体，或导致某些物资缺失，不自动追缴或补发。
- 新发出的载人交割为复制人和火箭分配新身份，火箭名附带八位短码。重发同一笔沿用原包。极少数编号冲突由接收方在房间页决定是否覆盖编号，旧实体会保留。

## V0.3.32 回档后的重复交割（历史记录）

2–4 人多人档。回档时若本席交割检查点与当前房间、席位、归属和公共结算一致，且谱系可验证，会沿用已确认的收发记录，不更换世界存档。需要保留 GalaxyFreight 目录。账本文件丢失、记录不符或无法验证的分支仍按下方的提示方式处理。

载人火箭每次新降落使用独立交割编号。相同请求重试继续沿用本笔编号。载具与乘员有各自的跨存档身份。接收方保留未冲突的身份，若本地已有同一身份，只给来访副本分配新身份。原版负责创建本地实体，装备和指派关系绑定到本次到达的乘员。不要用名字判断复制人是否重复。旧版本已落地且从未记录跨存档身份的对象不做猜测匹配。

## V0.3.31 单人回档

2–4 人多人档允许从原版读档界面选择本席历史存档。交割记录不同不再自动改读后续档。重连时按所有者数据刷新已启用的订阅图层，平时沿用差量。在线玩家会收到记录差异提示，可能发生人员、载具或物资重复、缺失。不会清退本地实体或重放有争议的交割。记录不符的双方暂停该通道的新交割与关联结算，可继续本地经营和互看。需要恢复交割时选择记录匹配的档。改派、共同恢复分支、存档身份校验不变。原双人兼容档仍使用旧机制。
「立即刷新全部」可随时重新拉取已开启的图层。交割记录不同期间可用原版存档保存自己的进度。火箭发射时生成航行编号，每次新跨玩家降落另生成交割编号。相同请求的重试继续使用已分配的编号。旧档中已排队且尚无独立交割编号的火箭沿用原编号。

## V0.3.29 联机界面

读档后，联机面板底部左侧显示本次运行的 DLL 版本，右侧显示存档模式。旧版双人档显示“双人存档 · 兼容模式”，使用原配对记录即可继续。新版双人档显示“多人存档 · 2 人”。两种模式都可使用订阅、存档、房间与改派、更多。旧档保留原有订阅规则，升级多人需主动选择并由双方确认。

## V0.3.28 模组内容交割

使用协议 74，同一房间请一起更新，本地模组列表无须完全一致。只读星球按本机可识别的物品与建筑进行显示，缺失内容记录到 Player.log。通过原版星际发射器交割支持的成品时，会预先核对对方注册的物品定义。组件数据按本机已有类型的存档字段还原，多个 Storage 按名称及同名顺序配对。不会下载或执行对方的 DLL。

支持范围包括第三方 ISaveLoadable 组件标记保存的基础值、字符串、枚举及其一维数组或 List。涉及对象引用、委托、自定义序列化、额外管理器或动态脚本的状态可能无法交割。只读显示不保证完整复现这些状态。发射器遇到没有匹配定义的货物会保留整批，先移走该物品或补齐对应模组再重试。传送器在扣货前按通道检查，不支持的物资留在原仓。如果模组改动了开局世界、存档或核心游戏机制，请先用副本试运行。

## V0.3.25 Steam 邀请与连接诊断

- 双方退出游戏后更新同一版本。使用本地版时在游戏 Mod 菜单禁用同名工坊版，启用本地 Galaxy Together，重启游戏并确认面板版本。
- 双方先到主菜单，一人建 Steam 房间，另一人收到游戏内邀请后点击「接受邀请」。邀请保留三分钟，仅保留最近一条。若已在其他房间请先离房。Steam 必须将邀请送达游戏，Mod 无法修改 Steam 聊天按钮。
- 好友进入大厅后可查看 Steam 成员数量、探测次数和倒计时。首次握手每轮 15 秒，共三轮。超时后可点「重新测试连接」，无需反复离房。房主面板已加入人数仍以游戏登记人数为准。
- 排查时双方在主菜单联机大厅点击「导出连接诊断」。文件名为 GalaxyDiag-*.txt，默认在桌面。无桌面目录时写到游戏日志目录。包含近期连接事件、UTC、相对时间、房间及成员摘要、网络状态和错误码。没有昵称、完整账号、IP、房间码或存档数据，不自动上传。请在退出游戏前导出，核对同轮房间摘要。
- 反向邀请缺失时先保持双方游戏运行，双方各导出一份。若收件端没有 invite 记录，仍需区分 Steam 未送达、游戏回调未触发等情况。

## V0.3.24 跨星球目标核对

- 同局玩家全部更新后，用各自原有的配对档续玩。仅对联机档启用目标保护。
- 火箭降落时核对轨道和平台所在星球。平台引用指向别的星球时保留在轨，请重新选择平台。紧急弃船使用原火箭的发射记录，逃生目的地仍由原版决定。
- 星际发射器保留发射目标。到达时发现目标缓存丢失，按可信航线恢复。记录冲突时暂停该次运输，请核对双方安全档，勿重复发射同一批货物。
- 同一玩家接管传送器两端时支持双向本地传送。改派给不同玩家后，重新绑定本地接收仓并使用联机交割。
- 仅本方可用打印舱参与打印计时。失去全部本地打印舱时保留剩余时间，恢复后继续。原有标准和按人数延长两种周期设置均保留。

## V0.3.23 特殊事件和故事特质

- 联机双方请更新到同一版本。继续使用各自的配对档，无需重新生成星图。
- 在联机档中，普通陨石雨的背景位置和陨石生成间隔采用事件目标星球的边界和宽度，难度和投放计算仍由游戏处理。
- 地热设施发现时只揭示本星球的控制器和喷口。Minnow 仅统计当前任务所属星球的进度，并在当地寻找下一个任务点。
- 故事完成镜头和纪念品按故事所属星球核对。仅观看好友星球时，不会代替好友完成故事。原有故事分布和奖励内容保持不变。

## V0.3.22 初始星球、席位和灾星航线

- 所有玩家更新后重启。房主在星图右侧核对每人的起始星，好友在顶部核对「房主」和「我」。更换已确认的初始星时，先取消确认，重新选择后再确认。副机选人页会显示自己确认的初始星类型。进游戏后星球可能有不同的随机名称。
- 联机分档沿用双方确认时的星球类型和席位顺序。如果选人页、生成结果或分配消息不匹配，停止对应流程，不自动改派星球。
- 修复史前星球作为附加初始星时，灾星航线指向主星导致首次同步中断的问题。对旧初始档，仅在事件确实属于该初始星、尚无联机事件编号且航线与落点均为默认主星时尝试修正。双方请先读取各自同一局的存档再重连。不会通过调换 P1、P2 来修复旧档。

- 订阅史前星球时会按母株和分枝的顺序还原藤蔓，避免首次订阅后因分枝缺少母株而报错。

## V0.3.21 建房后开局或续玩

- 联机双方请一起更新并重启游戏。共同开局仍由房主邀请好友，等人到齐点「开始游戏」。
- 续玩 Galaxy4 存档时，房主可以先建房再收起面板，直接从主菜单读取自己的 P1 档。已进房的好友留在主菜单，收到提示后，收起面板并读取自己对应的最新档。也可先读档再建房邀请。
- 例如，房主读取 Galaxy4-xxxxxxxxxxxx-P1，双人档的好友应读取同编号的 P2。多人档会优先提示本机有重连记录的席位，无法唯一确定时显示范围。请核对原来的席位，不要复制房主档，也不要按这次进房顺序选档。TCP 请使用对应席位码。核对完成后自动连接。
- 提示只标明应读的档。系统不会替你选择其他人的档，也不会在续玩时重新分配人员。旧版双人配对档仍先读本机档再连接。
- 退回主菜单后可换成好友身份加入。右上角的名字、「房主」和「我」按当前档的席位显示。昵称只影响显示，不改变星球归属。
- 同一个游戏进程里若加载了 ONI Together 或 ONI Multiplayer，请停用冲突项目再重启。检测只看已加载的程序集，不会修改你的模组列表。

## V0.3.20 TCP 席位码输入修复

- 主菜单及读档后的房间页均可在「我的席位码」旁点「粘贴席位码」，或在框内输入。请单独复制房主分给你的席位码，地址填入左侧的房主 IP。
- 修复部分客户端绘制席位码时出现 Method not found、加入按钮消失的问题。旧双人档的房间码输入也已改用兼容控件，默认隐藏内容。

## V0.3.19 读档与重连

- 读取自己的多人档后，联机面板会显示当前核对步骤。超过 20 秒会提示超时，游戏暂停时也计时。临时等待条件就绪后自动继续，可以收起面板。
- 点「重新核对」会再次检查当前读入的本地存档，不用等待好友上线。核对通过后，在「房间」页点「一键重连」。重新核对不会重新分档、回档或变更星球归属。
- 如果提示席位、殖民地编号或星球归属不符，先确认读取的是本人的存档。持续失败时请保留当前存档和 Player.log，核对本人最新安全档。不要用好友档覆盖自己的进度。

## V0.3.18 打印周期和暂不分配星球

- 载入联机档，打开「联机 → 房间」。房主可以在「标准」和「按人数延长」之间切换，好友能查看当前规则。旧配对档在「房间与订阅」中设置。所有玩家使用同一版本。
- 默认按存档席位数延长，2、3、4 人档分别为原版的 2、3、4 倍。离线或暂无所属星球的席位仍计入。标准模式使用原版间隔。切换保留本地进度百分比，已就绪的批次保持就绪。各自随游戏保存，离线先用自己的上次记录，连接房主后跟随房主。不会改动未分档的单人游戏。
- 从单人存档进入「联机 → 多人分档 2–4 人」，点「+ 暂不分配」增加一位没有星球的好友。可以同时选有复制人的星球分给其他人。生成独立档时房主留一颗有人的星球。房主读本人的新档，通过「打开好友档目录」给每名好友各发一份对应的席位档，原档保留。原有「转双人」直接邀请流程仍要求选择有人的星球。
- 在统一多人档「改派」页，房主可让玩家交出最后一颗星球，也可把有人经营的星球交给暂无星球的玩家。所有参与者在线、暂停并完成在途事务后改派。接收人和原经营者按面板提示保存、重新组房。没有星球仍可加入、聊天和只读查看。全新共同开局仍各选一颗不同的初始星球。

## V0.3.17 观看好友星球时的实时变化

进入统一大厅的多人档，打开「联机 → 订阅」。在默认设置或单颗星球中切换「实时事件」，保存后用原版切星界面观看好友星球。所有玩家需要相同版本。V0.3.16 已保存的设置继续生效，新的实时事件开关默认打开。

- 「随间隔」即之前的「跟随」，采用下方填写的刷新间隔。选择 30 现实秒时，随间隔的建筑每 30 秒校正一次。物品单独选 5 秒时每 5 秒校正一次。「手动」及跟随「仅手动」的项目不收自动变化。人物动画另按 Hz 更新。
- 实时事件只作用于正在查看的已发现好友星球。按对应的已启用图层接收挖通地形、施工蓝图、建成及拆除、散落物、取走和入库变化。查看库存需同时订阅建筑和物品。看地形变化建议同时开启固体、气体与液体。
- 事件按变化格合并。持续变化可能只显示最新结果，掉落物在被搬走与送达之间没有独立手持物动画。未观看时仍使用设定的后台频率。遇到突发大量变化或单格过大时请求常规订阅校正，手动项保持手动。
- 保留原有星球模拟权、只读限制和交割账本。旧双人配对协议不使用实时事件。

## V0.3.16 自定义分级订阅

请全员更新为同一版本，照常读取各自的分档。在统一大厅的多人游戏里打开「联机 → 订阅」。

1. 左右箭头可切换「默认设置」和具体星球。默认项适用于没有单独设置的远端星球。选中单颗星球保存后可随时点「跟随默认」。设置按本机、联机档和席位保存，原版存档不含这些偏好。
2. 四个预设只调整内容与动画频率。极简停止地表刷新，仍同步必要的联机信息。低负载保留地形、气液、建筑与工单。标准增加管线、物品、动植物和复制人画面。完整再增加地格温度与病菌。仅切换预设不会清空已有副本。
3. 开关旁的频率按钮依次切换跟随、5/10/30/60/120/300 秒和手动。跟随使用下方填写的 5–3600 现实秒、1–100 本地游戏周期或仅手动。后台支持原频率、间隔四倍或只在观看时刷新。复制人动画只在观看时传送，可关闭或选择 2、5、8、15 Hz，实际速率受网络和帧率影响。
4. 温度和病菌需读取所选地形。物品含地面散料，若同时开启建筑，读取库存时会带上承载它们的建筑。管中物资随管线读取。关闭后保留最后一次画面，旧数据可能与现场不同。正在传输的一次更新可以完成。人物离开视角即撤下。
5. 「保存设置」应用本机偏好。「保存并立即订阅」还会请求目标的最新已选内容。「立即刷新全部」按每颗星球各自的设置请求一次，包括手动项。面板显示近期场景和人物有效接收量以及本机上次发布的主线程采集耗时。
6. 交割仍用原有完整数据、落盘和确认流程，联机身份、公共事务、载具与舱室信息独立于地表选项。极简不会取消所有权检查或使远端可操作。旧双人配对档继续用原来的订阅周期和手动按钮，可按下文升级至统一大厅。

## V0.3.15 远端复制人只读动画

- 所有玩家使用同一版本。在统一大厅的 2 至 4 人分档中，联机后用原版星球列表切换到已发现的好友星球即可查看。切回本地后停止请求。无需修改订阅周期，也无需重新生成已配好的多人档。
- 远端人物使用游戏自带的角色动作和换装图层。人物的方向、位置和动作进度由经营者发送。即使自己按了暂停也可以看好友活动。经营者暂停后，画面停在对方最后的姿势。
- 画面里的复制人不能选中、接任务或交互，不进人口统计，不写入存档。人名标签、状态气泡、语音口型、手持物独立特效及舱内面板不在这版的显示范围。地图建筑和物品仍按原来的订阅计划刷新，动作有时会先于地形更新。
- 初次切星会分批加载衣着和动作，拥堵时可能跳帧。离开视角、失去连接或转移归属时撤下临时人物。旧双人配对协议继续使用原有订阅方式。

## V0.3.14 单人档分给多人后首次读档

- 已生成独立档时，各自可以单独读档。房主在原版「载入游戏」中选本次生成的 `Galaxy4-…-P1`。如果「继续游戏」显示的是这份档，也可以直接继续。
- 已有分档可直接使用。新版会在读档时清理分给其他玩家后失效的火箭乘员引用。先另存一次，确认正常后再继续使用。不要把房主档发给所有好友。
- 好友各自使用原来对应的席位档，所有人更新到同一版本后再联机。

## V0.3.13 统一联机大厅

1. 每位玩家都安装相同版本。主菜单点「联机 → 联机大厅」，可先填写并保存昵称。
2. 房主创建 Steam 房间并邀请好友，或创建 TCP 房间，把能连通的房主 IP 和不同的席位码分别发给好友。好友接受 Steam 邀请或在大厅输入 IP 和席位码。邀请可以不按顺序使用。
3. 房间共四个位置，包含房主。等所有要参加的好友都显示已连接，核对「开始游戏」按钮上的人数再点击。只要有一位好友加入就可以开始，无需等待满员。未加入的邀请不占用开局星球。刚掉线的 TCP 好友可能需要约 3 秒才会被判定离线。
4. 确认后进入原版新游戏流程。按实际人数计算共有 DLC、初始星球、选人组数和打印周期。所有人均需启用眼冒金星。已开始选星后如需更换本次开局名单，回主菜单重建房间。
5. 续玩时先各自读取对应的本机存档，再到联机面板重连。旧双人档沿用原配对方式，升级多人仍需双方同意。已有多人档按存档登记人数运行，好友暂时离线不改变存档人数。新增玩家使用存档内的「改派」功能。

## V0.3.12-ui.1 联机界面与玩家昵称

- 进入主菜单的「联机 → 联机大厅」，在「我的昵称」中输入姓名，点「保存昵称」后建房或加入。每人使用相同版本。继续已有多人档时，先读入本机最新进度，再打开「房间」页。需要改名时，请在建房或重连前保存昵称。
- 未设置昵称时优先显示 Steam 昵称，使用 TCP 时也一样。无法取得昵称时显示房主或好友代称。每个昵称最多 16 个字符，短标签会省略长名称，同名加数字后缀。名字只用于显示，内部席位和存档文件名保持原样。
- 多人开局、聊天、星球归属、改派和重连页显示玩家名字。存档保存上次已知的昵称。原双人游戏在读取配对档后自动显示对应的联机操作。订阅页的刷新设置仅影响本机。
- 个人设置保存到本机游戏资料目录下的 GalaxyNickname.txt。更新后全员先通过房主联机一次，以刷新直连记录。

## V0.3.12 房主在线时优先直连

1. 所有人安装同一版本，通过原来的 Steam 邀请或 TCP 席位加入。进入多人存档后，打开「联机 → 房间」查看每位在线好友的线路。只有房主和一名好友时，两人已直接相连。
2. 好友之间自动尝试直连。显示「房主中转」时可以照常操作，连接恢复后会自动切回，无需离房、重新发射或再次下单。TCP 直连使用下方列出的局域网端口。好友间无法互通时，只要各自能连接房主，就可以中转。
3. 星球订阅、聊天、自动化和交割走各自的线路。房主仍协调席位、公共星图、归属裁决和共同安全档。切换线路不会替代交割保存。看到版本、存档或交割核对异常时，先按面板提示解决。
4. 房主离线后，已配对的好友仍按下方规则直连。更新版本后需先在房主在线时重新配对一次，才可使用本版的无房主重连记录。

## V0.3.11 房主不在时重新加入

1. 每个人安装同版。更新后先通过房主进一次原多人档，与要直连的好友同时在线，等订阅和交割配对完成。从 V0.3.11 起保存直连记录。
2. 房主不在时，读入自己的最新进度，在「联机 → 房间」点「无房主 · 好友直连」。上次已经处于直连时也可点「一键重连」。其他好友也可按此方式先后加入。原房主没有上线也能恢复此前配对的好友连接。
3. 等「可交割」列出目标玩家再发送。断线后程序会尝试重新握手，旧连接可能保留约 30 秒。已离站的交易按原编号继续，勿重新发射、复制载荷或手动替换交割档。缺席席位的公共数据仍留待房主核算。
4. 直连记录留在本机 GalaxyFreight/Reconnect 目录，含私人连接凭据。不要单独发送给好友。换机、变更内网地址、版本更新、记录损坏、Steam 账号改变或存档分支不同，需要先恢复正确档和账号，必要时找原房主重新配对。此功能不允许未配对玩家自行加入。
5. 原房主用原地址和原码重开 TCP 房间后，直连成员会自动切回。Steam 则由原房主邀请。好友网络必须相互可达，端口和公共数据规则见下文。

## V0.3.10 房主离线后继续联机

1. 全员更新，先用原来的 Steam 邀请或 TCP 席位进入同一多人房间。至少两名好友在房主退出前要同时在线，完成订阅与配对。若正在改派、恢复或处理占领冲突，先完成该操作。
2. 房主离开后，其他人留在游戏里。打开「联机 → 房间」，等「好友直连」列出可交割的席位。继续用原版工具运输。只向在线且已核对的目标发送，勿重复发射。每人仍保存自己的最新进度。
3. TCP 要求好友之间的内网或虚拟局域网地址互通。P2 接听来自 P3、P4 的 TCP 39781、39782，P3 接听来自 P4 的 39784。只在直连期间开启必要的监听。无法互通时继续本地经营，等房主回来。请勿把这些端口开放至公网。
4. TCP 房主读本人最新档并点「一键重连」，同地址、同席位码的好友将自动切回。若地址或席位码改变，先退出直连，使用新信息加入。Steam 由原房主重开房间并重新邀请。Steam 直连需要各自账号保持在线，跨账号实测待完成。
5. 直连不选举新房主。可再生矿点、待核算漂浮物和文物仍走原离线规则。公共事件由原房主恢复后处理。暂不开放新占领的未登记星球交割、整星改派及全员回档。重启后优先使用 V0.3.11 保存的本机直连记录。

## V0.3.9 错峰联机和离线结算

- 全员更新后，分别读自己的最新进度，用原席位重连。房主在线时，参与交割的双方等到完成配对和订阅即可交易。缺席的玩家无需提前进房。尚未解决的占领冲突、异常恢复和整星改派仍会限制交割。
- 离线时可以继续经营并开采可再生矿点。按实际游玩时间再生，重叠时段只算一次，全部退出期间不再生。各自开采量都要扣除，超采量抵扣后续再生。请保持电脑时钟准确。
- 新占领的星球会等待其他席位报告。已登记的星球若遇到迟到的重复占领，房主只能保留原所有者，原所有者无需在线。冲突方选择回档，或确认清退本地该星人员、载具和库存后改为订阅。尚未登记的冲突仍由房主决定。
- 若提示离线采矿记录超限，保留本席原存档，停止跨星球操作。没有取消消息大小限制。全员安全档轮换和共同恢复仍需全员到齐。

## V0.3.8 载人交割和改派中断

- 每位玩家都要更新到相同版本。载人火箭、复制人传送中断后，按下方步骤读本席存档并重连。未收到的按原编号继续发送，已经落盘的只补确认。不要再指派或发射一次。
- 星球或在轨火箭改派中断后，先保留本机 GalaxyFreight 目录。每人从原版读档读取对应的 Galaxy-Four-Assigned 档。如果读入的是这次改派前自动建立的 Galaxy-Four-BeforeAssignment 档，系统会尝试定位同一笔改派后的本席档。仅有相同时间或相似文件名不足以自动选择。
- 重新进入房间后保持暂停。所有原席位都上线、各自已载入同一笔改派后的有效存档，并且归属、分支和交割记录全部匹配时，会自动补确认并继续当前游戏。此时无需点击「确认共同回档」。等到提示补齐确认后，再正常保存。
- 如果接收方还没有保存、某席缺档、交割记录冲突或已经有人批准共同回档，按安全存档页提示核对共同历史。不要删除锁定记录或用其他玩家的存档替换自己这一份。

## 交割中断后怎样继续

1. 所有人使用相同版本。异常退出的人先从原版读档界面读取本席最近一次正常存档。若选中的旧档与后续交割属于同一进度，系统会提示已恢复本席最新交割进度。照常重连，等待收货确认，不要重新发射同一批货。
2. 若提示进度不符，先离房，打开「联机 → 安全存档 → 重新核对」。本页列出最多五份与当前各路交割相符的存档。按时间、类型、对方席位和交割编号前八位核对，再点「读取此档」并确认。只有最新交割进度相同的档案才能直接读。更早的普通经营进度仍可能丢失。
3. 如果没有可用的本席档，或上次星球、火箭改派中断，请让房主发起「匹配全员历史档」。每人核对恢复批次后确认。没有一致的进度时会停止跨星操作，不要删除交割记录强行继续。
4. 「复制存档位置」复制本席安全档目录。其上两级是 GalaxyFreight/Four，History 保存本席副本及发射、投放、传送前的准备档，Journal 和 Transit 保存交割原档和备用档，Groups 保存共同档。容量按这些目录内本席 .sav 文件计算。交割列表中的数量按批次统计，含公共事件或资源结算。「已清理」是本次进档后已轮换的批次数。
5. 离线时保留多人自动档。全员重新上线、订阅就绪、交割结清后，当前归属和分支下通常保留本席最近 8 份、每名交易对象最近 3 个交割点。共同历史单独轮换，通常保留 12 份。正在使用、仍有引用、校验异常或旧版无凭据的文件可能额外保留。请预留磁盘空间。不要手动删除或单独搬走 .head、.point、.match 或 .ok 文件。

## 旧双人档升级、续玩与恢复

- 两人都更新到同一版本，先各自读入同一对双人档再联机。等待交割、离线采矿和订阅结算完毕。房主点「存档与恢复 → 升级多人」，好友点「同意升级多人」。双方等到都出现「读取新档」再读取。原双人档及其共同回档点保留。新房间从两席开始，在「改派 → + 新玩家」逐次增至三人或四人。不能把旧档的一方单独升级后与另一方旧档混用。
- 多人档的「房间」页可以一键重连。TCP 房主点「一键重连」沿用原码，好友沿用已保存的地址和席位。更换地址、重新创建 TCP 房间或迁移电脑后，请重新填写。Steam 原房间仍在时可重试，重建房间后须重新邀请。断网时最多自动重试 12 次，点倒计时可停止。主动离房不会触发自动重连。不要向其他人发送 GalaxyFreight/Reconnect 目录。
- 「安全存档 → 匹配全员历史档」自动推荐一组相容的进度。新版独立档可以来自不同保存时间，各席档号可能不同，请核对相同的恢复批次号。若某席档案缺失、交割记录不符或文件损坏，系统跳过该组合。归属改派前后的不同分支优先用共同档。全员确认前不会执行回档。
- 订阅有基准时只发送变化，缺基准、超缓存或差量不合算时发送当前发布者的完整订阅内容。其他玩家的太空舱仅在已探索的星图范围内显示，仍然只读。

V0.3.5 开始支持 2 至 4 人共同开局和缺席续玩。多人入口可以将已有单人殖民地另存为多人档，也可以将房主有人的附属星球交给新加入者。新开局可指定两席连接传送器，故事特质开启后在开局玩家之间随机分配。新旧版本不能混联。

多人模式沿用各自存档、星球只读订阅、聊天、自动化、公共资源、星图事件和全员共同恢复。请先阅读 [安装与续玩](TRIAL.md) 中的增员分档步骤和限制，测试范围见 [逐项验证记录](../../docs/FOUR_PLAYERS.md)。

V0.3.2 开放四人档初始星之间的载人火箭、太空员舱和物资交割。原房主负责转发，交割双方直接保存并互认收发记录。仅载人交割双方各随机获得至多一项对方已经完成的科技、一格对方已经探索的星图，科研点数保留在各自存档。详见 [四人运输与恢复](TRIAL.md)。

V0.3.1 开放四人独立经营。首次开局自动生成四份 Galaxy4 存档，每份只包含本席复制人。联机后可以分别暂停、加速和存档，按本地周期或手动刷新其他初始星。续玩请先各自读取本席的最新档，在「房间与重连」重新建房或加入。详见 [四人独立经营说明](TRIAL.md)。

V0.3.0 历史版本增加独立四人房间。请从主菜单联机面板选择「四人共同开局」，由房主选择 Steam 或 TCP。全员使用相同版本。四人逐一选星并确认共同规则，在各自原版选人界面筛选三人。房主生成初始档，三名好友自动下载一次并进入各自的星球预览。此版本还没有四人持续联机经营及四档恢复。原双人协议 66 和双人读档入口保留。详见 [共同开局说明](TRIAL.md)。

V0.2.83 增加星球特殊对象及剧情交接，详见 [试玩说明](TRIAL.md)。双人协议版本 66。当前容量与适用范围以试玩说明为准，下文旧版本的限制是对应版本的历史记录。

V0.2.82 打印周期按存档参与人数计算。单人档沿用原版，双人档使用原版对应轮次间隔的两倍，包括离线游玩。详见 [打印舱说明](TRIAL.md)。

V0.2.81 新建双星时将勾选的故事特质按种子随机分配给玩家初始星，每项只生成一次。默认仍关闭，存档不重新抽取。详见 [故事特质说明](TRIAL.md)。

V0.2.80 支持载入已有单人殖民地后，在联机面板选择一颗有复制人的星球交给好友。保留原单人档，分别生成房主和好友的联机档。双方须更新至协议 65。详见 [中途加入](TRIAL.md)。

V0.2.79 支持离线占领、重连时房主裁决、放弃星球并改为只读订阅，保护离线自动档。可再生矿点允许同时开采时预支后续再生量。详见 [占领与存档规则](TRIAL.md)。

V0.2.78 支持普通火箭离线航行和离线拾取公共漂浮物、文物。副机先暂存，重连核算后装入原货舱。详见 [离线航行与采集说明](TRIAL.md)。

主菜单新增「TCP 开房」「TCP 加入」。房主复制邀请，好友粘贴即可。续玩支持一键重连。详见 [双人配对](PAIR.md)。

当前安装、配对、安全档、交接上限及重连方法见 [双人试玩说明](TRIAL.md)。下文按历史版本留档，其中的旧协议、容量与 CGM 安装说明仅适用于当时的版本。

载人交割双方各随机获得最多一项对方已完成的科技和一个对方已探索的星图格。详见 [交割规则](TRIAL.md)。

## 历史记录

# Galaxy Together · 0.2.72-flight.1

双方都安装 0.2.72-flight.1（协议 57），分别加载各自最后确认的联机档，再点「一键重连」。Steam 和 TCP 均支持。保留原版动画和只读订阅。

- 在好友星球上直接点击停靠火箭的模块，查看上次订阅时的名称、乘员数、续航、燃料、氧化能力、模块温度和储量。点击其他模块可切换，点击空白处关闭。需要更新时可手动订阅。
- 右侧归属列表按原归属显示已发现的远端太空舱。星图上的火箭使用原版动画，点所在星格查看详情，同格多艘可切换。接收端降落演出不影响平台占用、乘员和交割时点。
- 好友平台占用状态随联机消息刷新，独立于手动或定时订阅。新建平台尚未显示时请刷新订阅。选定平台有火箭时，可以等待或改选空闲平台。离站交割前需要目标玩家再次确认平台状态，确认由系统自动执行。
- 已经提示「已保存离站交割」时，切勿重复发射。原平台被占、停用或拆掉时，接收方请清空并启用原平台，必要时在原位重建。双方保持连接，系统按原编号继续接收，保存后才签收。等待期间新的交割可能排队。平台恢复后请确认乘员已到站。
- 发生存档分叉时，按本机提示选择确认档。不要删除交割记录，也不要单边读取离站前的旧档。

## 联机快捷操作

- 正常续玩用原版存读档。需要一起回档时，房主点「共同保存」，好友在常驻栏点「同意并保存」。等待两边都显示同一回档编号再恢复速度。
- 「一键备份」保留本机换机包，联机时会暂停本机。保存后复制的是文件夹路径，换机时请带走整个文件夹。
- 「恢复确认档」仅用于交割异常。先离房并停止重连，核对文件名，8 秒内再点一次确认。此操作会放弃该档之后的进度。
- 聊天默认显示最近三条。按 Ctrl + Enter 输入，拖动左侧把手调整位置，双击把手复位。

## 订阅星球显示

两端一起升级。更新后等待一次订阅，也可以手动订阅。旧快照缺少管线方向和平台信息。新版从所属玩家读取真实连接方向，保留主动剪断的位置。星图已探索格显示火箭名称，多艘重叠时点击切换查看。停靠火箭使用原版模块动画和名称。显示对象不占用发射平台，不携带人员、货物或指令。发射、降落和交割仍由所属玩家处理。平台只展示最近一次订阅的停靠状态，间隔内的起降过渡可能看不到。

切换到好友的星球可以查看原版建筑、动植物和物品，不能下达本地工单。已在本地登记的订阅实体继续用于查看、存档与交接。显示时使用原版动画，在已有外观与远端不同且可以安全替换时使用独立的显示组件。静态物品、管线、特殊外观等保留本地原版渲染。查看舱内使用只读格子面板，有适配动画时显示原版动画，其余保留图标或名称。普通订阅不生成远端复制人。房主改派和合法交割完成后，由新所有者运行原版模拟。

自动及手动订阅仍由各自玩家控制。画面取最近收到的状态，循环动画在本机播放，动画时间并不决定机器产量、人物行动或运输进度。两端倍速或暂停不同、手动订阅间隔较长时，画面不保证逐帧一致。

## 交接后继续工作

交接前双方暂停。等双方看到交接完成后，由新所有者恢复游戏速度。复制人会按原版优先级、技能、路径和排班重新认领任务，不保证由同一名复制人继续。

- 地表施工保留选材、方向、已送达材料、剩余工时和优先级。材料未齐时，由原版搬运任务补足。
- 传递挖掘进度、拆除、清扫和设备待切换状态。订阅星球只读。设备、物资和工单在交接后由接管方运行。
- 交接时保留发电设备输出缓冲、变压器输入电量、汽轮机暂存量等已接入参数。管线和电网由原版重新计算，网络编号、流动顺序和单帧电力分配可能变化。

## 建筑的查看与接管

- 自动订阅、手动订阅和改派星球都会附带同步范围内已建成建筑的原版保存记录。只读端保留最近一次快照，接管端随交接档保留该星球的原始建筑记录。旧版没有记录的历史状态无法自动找回。
- 查看时可以看到已支持的建筑损坏状态、反应堆熔毁与冷却状态、设备设置和库存。接管时还会移交人员，并按本地人员重新匹配门禁等设置。查看不会接受好友的工单或触发远端警报操作。
- 原版记录中的对象编号只在来源存档有效。游戏现场按建筑类型恢复已适配的字段。尚未覆盖所有机器内部状态、特殊工单和全局网络调度。大型殖民地可能增加同步耗时及存档体积。
- 从旧版升级时，请双方保留各自的配对存档，读入最近一轮的对应进度并完成一次订阅。若旧档已把损坏设备写成完好，请保留原持有者交接前的存档供排查，不要单方回档。

## 穿戴装备交割修复

0.2.64 的配对档、已记录的重连信息和共同回档点可以继续使用。铅制防护服等装备随乘员交割时保留基础耐久和已穿戴时长，脱下后由原版结算损耗。

若旧版在发送端打包乘员时提示“物品类型或数量无效 Lead_Suit”，请先保留存档和 GalaxyFreight 目录。仅在确认本次尚未发送且有完整的交割前 Galaxy-Transit 存档时，发送方才使用该在途档恢复。接收方读自己的对应进度，双方重新配对，等待原航班继续。不要重发火箭。若提示记录分叉，请停止操作并核对已确认的存档。

## 一键重连

1. 游戏中断线时，保持当前游戏打开。点击左下角“联机”旁的“一键重连”，或在联机面板的房间页点击同名按钮。正在倒计时时点一次即可立即尝试。无需重开地图。
2. 如果双方都离房、Steam 房间已关闭或游戏已重启，请双方各自载入这局对应的本地档，然后各点一次“一键重连”。原 TCP 房主恢复监听，好友按原配置连接。Steam 通过上次配对的两个账号直连，无需公开房间或自动发送邀请。
3. 看到“已连接”和延迟后即可继续。短时掉线也会自动重试。正在保存时请等保存完成。若提示配对、归属、交割记录或回档分支不一致，请停止跨星操作，先核对双方存档，不要重发在途货物。

### 从旧版升级

0.2.63 及更早版本没有保存上次配对的 Steam 账号。双方先更新到同一版，在各自读档后由房主创建 Steam 房间并邀请一次。TCP 仍可用原来的配置。配对成功后才会在本机 GalaxyFreight/Reconnect 下按殖民地记住双方标识和连接方式。该记录不含 TCP 密钥，不替换或复制存档。换电脑没有记录、Steam 账号更换或需要更换伙伴时请重新邀请。

### 其他开局功能

- 两人都在原版选星页调整游戏设置，包括沙盒。副机切换候选星不会重抽共同种子。云存档位置和个人衣柜不会传给对方。
- 副机会加载一次临时游戏场景以显示原版三人卡片。等待双方确认后自动载入房主提供的配对开局档。临时场景不作为后续游戏存档。
- 从暂停菜单返回主菜单或退出到桌面时，先停止联机再卸载场景。房主退游戏后原房间会关闭。
- 载人交割按科技标识对齐不同 DLC 的目录。只交换双方可用的已解锁结果和已探索格，保留各自的研究点数。遇到编号、身份或目录错误请停止操作，保留双方最近的交割存档和日志。已保存离站的火箭不要再次发射。

## 退房、重建和重新建图

- 房主离开 Steam 房间后，双方与原房间断开。重新建房后，好友需要接受新邀请。好友单独离开时，房主可以留在原房间再次发邀请。
- 尚未生成地图时，在选星页重建房间会清除上一局的好友选择和确认。等好友加入，再选星和调整间距。想换星群时，可用原版返回按钮回到星群选择。生成后的选人页保留当前地图和候选人，重建房间后好友需要重新确认。已生成地图后如要另开新图，请回主菜单。
- 已进档时重连原殖民地，双方保留各自的游戏，优先点“一键重连”。离房前请等交割保存完成。想开新档时，双方先分别保存并回主菜单，新房主建房后等好友加入，再点原版新游戏。
- Steam 建房和加入请求在 20 秒未完成时解除等待。若提示 Steam 未连接，请等 Steam 恢复在线再建房。已配置 TCP 的玩家也可以在双方均退出 Steam 房间后使用 TCP。
- 本次已使用两个本地游戏客户端测试 TCP。Steam 的本地清理路径经过模拟测试，同版双账号真实邀请和跨电脑仍需验证。

## 开局断线与重新确认

本版使用协议 55。两台电脑须一起更新，不能与旧版本混用。正在试玩旧版时请先完成该轮测试，保存退出后再切换版本。

- 好友仍只需点一次确认。房主收到好友端自动回执后才能继续。若有人改动星球、种子或距离，双方都要重新确认。
- 房主仍在同一开局房间时，检测到好友离开或连续 8 秒未收到有效开局联系，会保留当前选择并清除确认。选星时双方重新确认，选人时好友重新确认三人。连接异常后请核对当前名单，重抽、改名和确认不会自动重发。
- TCP 正常离房会尝试立即通知房主。网络中断时以房主检测到超时为准。Steam 重新加入后请核对所处的开局阶段。房主关房或退出游戏后，未生成的开局草稿不会保留。
- 请保持各自启用的 DLC 与原存档一致。更新时双方共同退出游戏并安装同版，再使用各自对应的联机档。

## 共同开局

双方在 Windows 安装《缺氧》（测试构建 766861），启用《眼冒金星》。关闭游戏，完整解压同版 ZIP 后运行 `Install.cmd`，可用 `Check.cmd` 核对。只启用 Galaxy Together，停用工坊 CGM、独立 CGM 和 GTDualStart，按游戏提示重启。

1. 在主菜单用 Steam 或 TCP 进入同一房间。等双方显示共有 DLC，房主再点击新游戏。
2. 房主通过原版星群列表挑选自己的主星。好友在原版星球列表中浏览，点击“选为我的初始星”。对方已选的星球不可重复选择。主星用标准打印舱，好友星用迷你打印舱。
3. 双方都能调整种子和距离。按实际星图格数计算，默认 3～6 格，最少 3 格。确认两颗星和间距无误后，好友点击“确认星球和设置”，房主点击“确认星球和距离”。任何一方修改开局设置都会清除双方的确认。房主看到双方确认后，点击原版开始按钮。
4. 房主在原版选人页选择自己的三人。好友在自己的原版选人页选择三人，可重抽、筛选和改名。好友先点击“确认我的三人”，随后房主点击原版出发按钮。出发前好友可取消确认重新选择。进入游戏后双方各自经营自己选择的星球。

单机仍可在原版选星界面手动打开双星和分页选人。联机开局期间不交换归属，进入游戏后保留原有的归属管理功能。

安装目录沿用 `mods/Local/GalaxyNativePreview`，保留本机房间和配对配置。旧目录备份至文档下 `Klei/OxygenNotIncluded/GalaxyNativeBackups/时间戳`。回退时先退出游戏，将新版移出 Local，再放回原目录。新功能仅影响新开局，双方须使用同一版本。

详细步骤见 [双人试玩说明](TRIAL.md)。以下为历史开发记录，旧安装方式已停用。

## 双人开局自动选择共有 DLC

双方使用 0.2.58-unified.1（协议 45），均须拥有并启用《眼冒金星》。冰霜、仿生、史前、水生内容包取两台电脑已安装、已启用的交集。个人装饰包不参与地图配对。

1. 双方先在主菜单连上同一个 Steam 或 TCP 房间。看到“共有 DLC”后，房主再点击新游戏，进入 CGM 自定义星图。
2. 列出的共有内容可以按原版方式选择。没有共同的可选包时仍能用《眼冒金星》开双星档。不必手动关闭多余的 DLC。若更换玩家或更改了启用内容，返回主菜单重新建房。
3. 续玩时双方各自加载自己的配对档。两份存档实际需要的游戏内容必须一致，双方都须启用这些包。已有地图不做删减，也不会自动补入后来购买的 DLC。

## 0.2.56-owner.1 房主改派星球和太空舱

双方安装 0.2.56-owner.1（协议 44），用 Steam 或 TCP 进入各自的配对档。建议先在“存档与恢复”建立共同回档点。两人暂停并等当前订阅和运输交割结束。房主打开左下角“联机” → “归属管理”，在目标行选择“交给好友”或“交给房主”，8 秒内再点一次。双方看到“交接完成”后再继续。好友可以查看列表，无法发起改派。

- 已归属的初始星球及后续殖民星球可改派。地面人员、物资、受支持的建筑和停靠火箭一同交接，交出方转为只读订阅。交出最后一颗星球后仍可在线查看，房主可以交还。
- 太空舱随整艘火箭移交，含舱内人员、设备和货物。在轨停航、停止采矿后可单独改派整艘火箭，接收方需有空闲、有效且上方空间充足的火箭平台供临时组装。母星仍有外出火箭时，请先结束航程或移交该火箭。
- 交接时勿退出。若意外断线，保留两端存档及配对目录，优先读双方最新交割确认档。仅交出端已保存时，接收端从同次 Galaxy-BeforeOwner 档重连，可按本机交接记录续传。记录不匹配时停止操作，恢复双方同一回档点，勿混用单边旧档。
- 单次交接原始包及压缩包分别限 32 MiB，地面最多 512 人，一次最多 24 艘火箭。地面沿用现有场景同步范围。施工中的工单、特殊设施内部状态及第三方对象未保证完整迁移。请保留共同回档点。

保留存档原始起始星编号和配对身份。归属变更随确认档写入，按星球切换本地模拟、订阅、只读权限和运输路由。交出端保存交接内容再发分片，接收端校验、恢复并保存后才回执。归属交接使用独立序号，不复用货物计数。房主仍负责公共星图。

## 0.2.55-chat.1 联机面板和聊天

两端需要一起升级到协议 43。Steam、TCP 均沿用原有房间连接。进入双人配对档后点左下角“聊天”，或按 Ctrl + Enter。Enter 发送，Esc 退出输入，再按 Esc 收起。收起时有未读数和 5 秒预览。每次配对保留最近 60 条，聊天内容不写入存档，不跨重连重发。

房间页显示当前、最近 30 次平均及最高往返耗时。由好友端从派发请求前计时，到游戏线程收到并处理完房主回复时结束，下次请求带给房主。两侧显示同一方向，可能相差一个采样，含排队和游戏处理时间。5 秒没有应答时暂时停止发新消息，仍使用原有 15 秒断线保护。

## 0.2.54-story.1 特别剧情与后期负载验证

双人档支持繁荣、太空考古、时空裂口、地热设施、Minnow 和摧毁灾星的影片提示。每名玩家独立观看或跳过，影片由本机游戏提供。原版实际事件、奖励和个人成就仍由原来的流程处理。双方更新至协议 42，保留 TCP 和 Steam。安装方法见 [试玩说明](TRIAL.md)。

接收火箭时，舱内储物箱已收纳且符合筛选条件的货物会按原版分类在接收方登记，防止重新读档时因资源未发现而自动落地。仅对新版交割生效，已经落地的物品仍由原版搬运工单处理。

后期负载测试的规模、时间和实测占用见工程中的 docs/LOAD_0254.md。测试脚本和测试存档不随本包安装。

## 0.2.53-production.1 舱内加工继续运行

接收火箭时，已开工的原版加工设备可以沿用原配方和进度。还原库存后调用原版 Storage.Transfer，将加工中的原料交还进料仓，再让原版队列选择并继续工单。单机、普通读档和发货端不做干预。协议仍为 41，双方同时更新。

## 0.2.52-owners.1 星球分组与舱内设备交割

双人联机档的右侧星球列表按房主、好友、未占领星球分组。每组可单独折叠，数字只统计已可见的星球。星图上已识别但不能切入的天体显示为名称行。已能切换的星球继续使用原版按钮。折叠状态留在本次界面，不改变发现、归属、操作权限或订阅。

交割时额外传递气液储罐、三类计量阀、自动通知器、门禁、自动运输和加工配方设置。协议升为 41，双方需一起升级。保留 Steam 和 TCP。安装及读档见 [试玩说明](TRIAL.md)。

## 0.2.51-return.1 高级火箭与轨道投放恢复

协议 40。双方一起升级，版本识别码会变。沿用原版发射、补给和落地操作，交割写盘和重连逻辑保持不变。断线后先等当前交割保存完成。意外退出后各读自己的安全存档，不要重复装货或再次投放。恢复步骤见 [试玩说明](TRIAL.md)。

## 0.2.50-transfer.1 原版交割对照

协议 40，双方请一起更新。星际发射器和轨道投放沿用原版装舱、分舱方式，修正按公斤误判载荷的问题。新增对动物蛋、脱水食品、药片、研究数据和食盐的传输支持。跨玩家降落时带回辐射粒子引擎余量和舱内部分自动化设置。测试范围见 [试玩说明](TRIAL.md)。

## 0.2.49-recovery.1 特殊货物恢复

协议 39。断线后按原运输编号恢复未确认的交割。签收货舱时在本地确认档中保留最近一批的清单摘要。相同货物重发只补回执，同一编号对应不同清单时停止交割。沿用原版存读档和现有联机面板，双方请一起更新。详见 [试玩说明](TRIAL.md)。

## 0.2.48-cargo.1 特殊物品运输

协议 38，联机双方需使用相同版本。仿生电池按实际交割时的状态传送，升级组件保留原版型号。装备还原各自的库存，即使同一件装备内有多个仓或另有一件装备，也不会把它们合并成一个仓。安装、升级及恢复见 [试玩说明](TRIAL.md)。

## 0.2.47-bionic.1 仿生乘员

协议 37。仿生乘员跨档时按原版内置仓位、升级槽和运行状态交割。沿用乘员事务与原版操作，双方请同步更新。详见 [试玩说明](TRIAL.md)。

## 0.2.46-saves.1 存档与迁移

配对协议 36。双方仍独立保存原版世界，新增房间及分支核对、换机包、双方暂停确认的共同保存点、按批次回档、历史交割档预览与归档。双方需同时更新。详见 [试玩与迁移说明](TRIAL.md)。

## 0.2.45-transport.1 特殊运输

请阅读 [安装和特殊运输说明](TRIAL.md)。两端使用协议 35。升级前请完成在途交割并各自备份存档和 GalaxyFreight，退出游戏再运行 Install.cmd。

- 侦察舱沿用原版轨道部署和地表选点。只在原版选点入口允许只读星球使用着陆工具。实际落地和释放探测车由目标端执行。
- 弃船保留原版最近可见星球、乘员装舱和残骸生成逻辑。每个跨玩家逃生舱或残骸货舱单独排队，带独立编号和两端确认档。原版会折损的部分不额外补偿。
- 小动物货舱分开恢复动物和副产物。未投放的侦察着陆器、探测车、先锋着陆舱和封存乘员可随火箭交割。只有实际载人的交割会触发科技和探索合并。载荷与本机预制体或仓位不匹配时暂停，按确认档恢复。
- 当前为可信好友双人试玩。未扩展传送设施和手动对接交易清单。以下为历史版本说明。

## 0.2.44-trial.1 双人试玩

请优先阅读 [本版安装、联机和恢复说明](TRIAL.md)。旧版章节中的安装范围、协议号和界面文字仅供查阅历史。

双端使用 766861、CGM Multi Start 6.6.2 修改版和联机协议 34。控制面板显示版本、配置码、连接状态、双星归属、订阅和交割状态。新增“存档与恢复”入口，可查看和备份本地最近确认档。读取确认档需要退出联机并再次确认。正常续玩仍然读取各自最新有效存档。

## 0.2.43-campaign.1 双人完整流程联调

保留原版界面、Steam、TCP 和协议 33。双方请一同更新。备份各自的存档和 GalaxyFreight，退出游戏，完整解压并运行 Install.cmd。安装包只更新 GalaxyNativePreview，需保留原有 CGM-MultiStart 和一致的 DLC 设置。

- 星际发射器会在消耗装载物资前重新检查发射方的航线。若目标可见但途中有未探明的区域，请先探索出一条可通行的路线。货物留在发射器中。
- 好友向房主发送货舱时，房主可以接收经过自己未探索区域的货物。入站货舱不会替房主开图。房主回送物资仍要有自己的可用航线。
- 单纯运货不会合并科技或探索。载人交割后，双方合并已解锁科技和已探索区域，保留各自的科研进度。之后的科研与探索仍独立。
- 火箭交割后由落地星球的玩家接手。再次发射产生新的航班编号。时空裂口胜利共享，个人成就由实际执行穿越的一方获得。

## 0.2.42-events.1 公共事件与独立时间

双人联机保留协议 33、Steam、TCP 和原版操作界面。双方请更新到相同版本。先备份各自的存档和 GalaxyFreight，退出游戏，完整解压后运行 Install.cmd。安装包只更新 GalaxyNativePreview，请保留原有 CGM-MultiStart 和一致的 DLC 设置。

- 同时拦截同一场陨石雨时，两枚导弹照常消耗，第一项有效结果生效。后续重复命中或抵达不会再触发一次，也不会按类型误删同一星球的另一场陨石雨。
- 同时启动时空裂口开启器时，共享房主确认的开启结果，仅触发一轮开启陨石季。已经启动的开启器沿用原版消耗。
- 联机时，陨石按目标星球玩家的游戏时间推进。房主只暂停自己时，好友的星球和飞向该星球的陨石继续运行。
- 房主断线后好友可继续经营自己的星球。需要房主确认的跨星操作暂停，好友端公共陨石航迹暂时停留在上次位置。恢复连接后从新时间基准继续，不补算断线期间的航程。

## 0.2.41-recovery.1 交割中断恢复

沿用配对协议 33、Steam、TCP 和原版操作。双方建议使用相同版本。更新前完成在途交割，备份各自存档及 GalaxyFreight，退出游戏后完整解压，运行 Install.cmd。安装包仅更新 GalaxyNativePreview，请保留原有 CGM-MultiStart 及相同的 DLC 设置。

**交割时意外退出怎么办**

1. 各自载入本机最近一次已确认的交割档或从该档继续保存的有效新档。双方的档名、时间和交割进度可以不同。保留各自的 GalaxyFreight 目录。
2. 若联机提示存档分叉，按提示在原版读档界面选择对应的本地存档。也可查看文档目录 Klei/OxygenNotIncluded/GalaxyFreight 中对应殖民地的 .head 文件，第二行记录已确认的存档路径。交割中断时，仅凭文件修改时间可能选到未完成的存档。
3. 按原有方式恢复配对。发货方已保存、收货方未保存的交易会使用原编号重试。已保存到站的交易可补回执。请勿重新发射同一份货物或复制好友存档。
4. 若提示记录缺失或不完整，保留现有文件，恢复同一殖民地相匹配的存档与交割记录。不要删除或编辑记录来绕过提示。

本版验证了双向载人火箭和星际发射器在交割保存前后进程异常退出的恢复。测试程序单独编译，不随正式模组发布。恢复范围以成功保存的游戏状态为准。

## 0.2.40-concurrent.1 双人并发验证版（历史版本）

本版沿用配对协议 33、原版工具、Steam 和 TCP。建议双方使用同一版本和相同 DLC，并单独启用 CGM-MultiStart。安装前完成在途交割，备份各自存档及 GalaxyFreight，关闭游戏，完整解压后运行 Install.cmd。安装包只更新 GalaxyNativePreview。

- 同时采集同一星图格时，房主按实际剩余库存分配资源。挖出的物质可能还漂浮在星图格里，需由货仓继续收集。原料消耗按实际采矿量计算。
- 双方同时申请无主星球时，以房主保存的归属为准。另一方可订阅查看。不会开启第二份本地模拟。
- 双向载人火箭降落前请给对方预留可用平台。中断后双方各自载入本地最新有效存档，再恢复原配对。如提示交割记录分叉，请按提示找回本地交割档，保留 GalaxyFreight。
- 本次用本机两个隔离客户端验证了并发采集与归属、两艘火箭及两枚货舱分别在飞行中断开后重载。测试工具不随模组安装。详细验证范围见工程 docs/PROGRESS.md。

## 0.2.39-story.1 地热设施与 Minnow（历史版本）

使用配对协议 33。双方都要更新，启用相同的 DLC 和配套地图模组 CGM-MultiStart。安装包只更新联机模组。先完成在途交割，备份各自存档和 GalaxyFreight，关闭游戏，完整解压后运行 Install.cmd。Steam 和 TCP 都保留。建议用包含对应原版设施的新地图测试。旧档中已经领过的奖励不会补发，也不回填历史进度。

- 在冰霜大陆，由所属玩家用原版界面发现、修复地热设施，排放高温物质疏通喷口，领取纪念品及喷口奖励。
- 在水生星球，由所属玩家依次或分别完成三处 Minnow 委托。照常确认原版提示，任务物品、纪念品、动物和新复制人都在任务当地生成。请让剧情镜头播完再退出。
- 展开联机面板可查看房主确认的各星球剧情结果。公共进度自动传递，不受手动订阅开关影响。好友不会再次播放剧情或领取同一奖励，个人成就各自记录。地表仍按现有只读订阅方式刷新，好友端不会生成可操作的 Minnow。
- 断线后请用同一对存档重连，避免单边回档。若出现归属或存档不一致提示，请暂停跨星球操作并检查双方使用的存档。

本机在眼冒金星模式下测试了冰霜大陆主星搭配水生附加星（种子 1239290179），以及水生主星搭配冰霜大陆附加星（种子 1239290188）。交换主星时可能需要换种子，水生主星在前一个种子下未能放置海滩设施。

## 0.2.38-impactor.1 大型撞击体（历史版本）

使用配对协议 32，双方须同时更新。先完成在途交割，备份双方存档和 GalaxyFreight，退出游戏并完整解压后运行 Install.cmd。保留 Steam 和 TCP，需双方启用相同的 DLC。只有包含原版大型撞击体季节、允许该事件的地图才会触发本剧情。

- 每个星系沿用原版单一大型撞击体任务。目标星球的所有者触发本地季节，房主统一登记并维护星图位置、航程、剩余生命和最终结果。朝好友星球飞行的撞击体及拦截导弹按好友实际经过的游戏时间推进，好友暂停或离线期间不按现实时间补算。
- 使用原版星图和导弹发射器防御。发射器在本地消耗弹药，远程导弹进入公共星图后由房主结算。剧情动画、地表撞击或后续铱陨石雨只在目标星球所属端执行，按原版提示完成剧情。房主发布摧毁产生的公共碎片矿区，个人成就仍独立。
- 星图事件不需要手动订阅。撞击后的地表按现有星球订阅设置刷新，仅手动模式可在剧情结束后点一次“手动订阅”。原版剧情播放期间请等结束再保存或退出。遇到断线请先恢复配对，勿单边回滚或手动触发第二次事件。

## 0.2.37-survival.1 双人共同失败（历史版本）

双方都要更新到配对协议 31。请先完成在途交割，备份各自存档及 GalaxyFreight，关闭游戏后完整解压安装包并运行 Install.cmd。Steam 和 TCP 均保留，自动和手动订阅设置不变。

- 在双人独立存档模式中，只要任一玩家在自己的星球或火箭中还有存活的复制人，整个房间就能继续。只有一方无人时，保留该方殖民地、星球归属和已有设施，仍按原规则模拟。没有救援倒计时，也不会凭空补人。
- 有人驾驶的好友火箭照常降落并完成跨玩家交割，接收方就能继续使用该乘员。把最后一名乘员送走的一方也保留殖民地。
- 双方通过联机消息复核存活情况，无需手动订阅。任一方状态未知、离线或乘员正在交割时暂缓判负。双方在线确认都无人后，由原版游戏显示失败界面。单机普通存档沿用原版判定。

## 0.2.36-events.1 建筑和库存增量采集（历史版本）

保留配对协议 30、Steam、TCP、原版操作界面和下方全部订阅设置。建议双方一起更新，解压完整安装包后运行 Install.cmd。无需重建殖民地或重新配置订阅周期。

- 连接后第一次采集建立对象索引。后续建筑注册、注销、开关信号、储物柜和普通散落矿物的变化会更新索引或标记对应记录。多次变化合并到下一次订阅。
- 仍在订阅时检查没有可靠事件的字段，包括管内流体和物品质量。复杂机器、动植物和特殊物品保留原采集路径。地形与原有的星球增量传输逻辑不变。
- 索引只保留在当前联机进程，断开时解除事件监听。自动和手动订阅都使用同一条采集路径。仅手动模式仍按原规则处理必要的交割更新。

## 0.2.35-subscribe.1 自定义订阅和星球增量

双方都要更新到配对协议 30。升级前请完成在途交割，备份各自的存档和 GalaxyFreight。解压整个压缩包后运行 Install.cmd，在游戏模组列表中核对版本。

### 如何订阅

1. 通过 Steam 或 TCP 进入配对殖民地，展开左侧 Steam Multiplayer 联机面板。首次连接及重新连接会先更新一次所有订阅星球。
2. 点击“远端星球订阅”旁的模式按钮切换“现实秒”“游戏周期”或“仅手动”。输入整数后点“应用”，下方显示已生效的设置。默认每 10 秒。现实时间可设 5 至 3600 秒，游戏时间可设 1 至 100 个本地周期。游戏周期按应用设置时刻开始计时，跟随本地暂停和倍速。现实秒不受游戏暂停影响。
3. 点击“手动订阅”即可立即请求一轮全部远端星球，自动模式下也可用。手动请求会重新计算下次自动更新时间。传输中按钮显示“订阅中…”，上一轮完成前不会叠加请求。慢速连接和多星球时，实际更新用时可能超过设定间隔。
4. 两侧的设置相互独立，保存在各自游戏数据目录的 GalaxySubscription.txt，作用于本机配对殖民地。仅手动模式仍保留初次同步、归属变更和必要的交割刷新。心跳、星图公共事件、自动化信号及货物交割继续按各自机制运行。火箭舱室预览随星球订阅刷新。

每颗星球独立维护传输基准。首次发送完整星球快照，后续优先发送变化的字节区间，接收方先还原并校验再更新只读场景。基准缺失或变化量大时可发完整星球。校验失败会中止配对并显示原因，请核对双方存档及版本后重新连接。不会定期重载整个殖民地存档。

下文是历史版本记录，请以本节的协议和订阅设置为准。

## 0.2.34-scale.1 大型殖民地订阅优化

双方都要更新到配对协议 29，旧协议无法混连。升级前请完成在途交割并备份各自的存档和 GalaxyFreight。解压整个压缩包后运行 Install.cmd，在游戏模组列表中核对版本。保留 TCP 和 Steam，原版操作方式不变。

- 常见建筑、管道和散落物使用紧凑记录。已进入场景记录的对象不再另附完整的原版序列化副本。经营者本地原版存档照常保存，订阅方仍按已有的字段还原只读场景。
- 首次接收大规模建设时，分多帧创建和更新远端对象。初次显示可能逐步完成，等待本轮写完后再提交版本。更新仍按星球轮转，单星快照上限 8 MiB，场景部分上限 4 MiB。
- 以下为历史记录，当前协议以本节为准。

## 0.2.33-stability.1 连续保存和断线恢复

两端请同时更新到配对协议 28。升级前先完成在途交割，分别备份本地存档和 GalaxyFreight。解压后运行 Install.cmd，在游戏模组列表中确认版本。仍使用原版自动保存、切星和操作界面。

- 已配对的分档发生临时网络中断时，跨星操作暂停。本地完成已开始的场景写入或交割保存，按 1、2、4、8 秒退避尝试重新配对，最长间隔 8 秒。TCP 重试期间可按 F8 取消。Steam 需要仍在同一房间，已经离开房间时由原房主重新邀请。连接恢复前不会续用旧航线许可。版本、归属或交割记录冲突时停止重连并显示原因。
- 自动保存如果碰到订阅场景更新，会等待本次更新完成。只收到部分分片时仍可保存之前的完整场景。重叠的延迟保存请求会依次执行，最多等待 16 个，同名且参数相同的待处理自动存档会合并。超过上限会提示该次未保存。重连丢弃旧分片，按星球重新接收。若要恢复游戏，双方各自读取最新有效本地档，含在途事务时以本地 GalaxyFreight 记录为准。
- 订阅按星球轮转，场景和星球快照在后台压缩和校验。每个方向只允许一份快照在处理，对端忙时暂停发送。房间能继续处理心跳和其他联机消息。交割记录、自动化信号不参与快照丢弃。未增加原版自动保存数量，未自动清理交割备份。
- 以下为历史版本记录，协议号以本节为准。

## 0.2.32-audit.1 星图交割和归属

双方都需升级至配对协议 27。保留 Steam 和 TCP。升级前先完成旧版在途交割，退出游戏并各自备份存档和 GalaxyFreight。解压后运行 Install.cmd，在游戏模组列表中确认新版生效。

- 用原版轨道货舱投放到自己的星球，仍由原版处理。投放到好友星球时，原版分舱后按整批交割，由好友端在目标星球生成原版降落货舱。沿用星际发射器支持的货物类型和属性，单批最多 128 组，受报文大小限制。断线、归属未定、交割繁忙或不支持的货物会暂停投放。确认货物仍在原舱后，可在条件恢复时手动再点投放。投放中断并锁定保存时按提示读回安全档。
- 两人争抢无主星球时按房主端先接受的有效申请决定。已为好友分配的星球，房主不能再占领。另一端等待归属发布，之后按订阅和跨玩家降落规则处理。收到预留通知时，原申请方需等本地降落继续，单靠预留不会取得本地经营权。
- 等待跨档降落的飞船不能改道航行、弃船、投货、继续采集或进入裂口。弃船时逃生舱和残骸会寻找本方可见星球，必要时返回起始星球。无人着陆器仅支持本方星球。传送设施只允许连接本方世界，不能向好友直接传人或连接库存。
- 本版仍是双人独立分档。联机操作入口沿用原版和已有的对接面板。下方旧版记录的协议号以本节为准。

## 0.2.31-boarding.1 对接后的复制人换乘

1. 双方将各自火箭停在同一已探索星图格。点击对方火箭，在左侧选择本船，按下方说明完成对接。查看舱室时先点“收起舱室”。
2. 发送方在乘员一栏点“换人”，选中本船舱内的复制人，再点“申请换乘”。一次申请一人。请给原船保留驾驶员，游戏不会自动补人。接收方查看姓名，确认自己的载人舱室有空间和生存条件后点“接收乘员”。同意前可撤回申请或解除对接。
3. 接收完成后复制人由接收方模拟，原船、目标船和其他乘员仍归各自玩家。受支持的随身物资与装备一同转移。原版可能把不再用于搬运任务的材料放在接收船舱内。新乘员登记到目标船原版乘员组，原船的建筑指派不会转移。请在目标存档重新检查排班和岗位。
4. 只有成功交割乘员才会合并当次双方已经解锁的科技和完全探索的星图格。未完成科研的点数、未探索完的格子进度、后续新发现与成就保持独立。仅对接、撤回或普通货仓转运不会触发合并。
5. 交割会保存双方本地进度。已离船的乘员不可重新发起换乘。中断后请各自加载最近有效的本地档，按 GalaxyFreight 内 .head 核对交割保存，重新配对。若提示等待登船，请把本方载人火箭停回原格，选择该格并点“接收乘员”。不要回滚或删除交割记录。

## 0.2.30-dock.1 公共太空站和火箭转运（历史版本）

此版使用配对协议 25。TCP 和 Steam 共用一套逻辑。升级前先完成旧版在途运输，各自备份本地存档和 GalaxyFreight。沿用第一阶段地图模组和双方独立分档。

1. 在原版星图把各自火箭停到同一个完全探索的格子，目的地设为当前格。点击格子查看对方火箭。上方箭头选对方船，“换船”选本船。展开舱室时先收起舱室，才能看见转运按钮。
2. 原版 Gravitas 太空站属于公共文物点。停在站点格后点“访问本站”，可以翻看本格库存和对方到访状态。退出访问不影响对方。文物、数据银行等仍需原版对应模块收集，房主管理公共库存和再生。原版站点没有可供进入的室内地图。
3. 空旷星图格也能对接。点“请求对接”，对方点“接受对接”或“拒绝”。一次只对接一对船。任一方可解除，改变航线、降落、失联会结束对接。对接只连接货运，不转移飞船、乘员或控制权，也不共享科技或探索。
4. 在自己的普通固体、液体或气体货仓中用“换货”选一整组原料，点“提出转运”。对方核对种类和质量后点“确认收货”。接收船至少有一个同类型货仓已勾选该资源，且剩余容量和玩家设置的上限允许整组入库。每笔独立确认，改选货物前可撤回未扣货提议。暂不转移特殊物品、复制人、舱内储物箱或燃料罐内容。
5. 扣货与入库复用原交割存档和编号。发货已保存后不能撤销或重复补发。中断时各自用最近安全存档恢复配对，优先按 GalaxyFreight 下本方 .head 文件记录的交割档核对。若提示待领取，派本方有空位的火箭停回提示格，点击该格选本船，再点“领取入库”。原版读档可能清除尚未发现的原料过滤项，领货前请核对接收方能否在原版列表中勾选该资源。若还没发现，请先在本地发现该资源，再勾选。重连需要重新对接才能发起下一笔新交易。请勿回滚任一方交割记录。

## 0.2.29-flightview.1 远端火箭只读查看（历史版本）

该版使用配对协议 24。保留 TCP、Steam 和第一阶段的共同开局。升级前请先结束旧版在途交割，各自备份本地存档和 GalaxyFreight。使用已配对的独立分档。

1. 打开原版星图，在完全探索的格子上单击标有“好友火箭”或“房主火箭”的六边格。左侧查看名称、所属方、状态、当前格、目的地、模块数、乘员人数、剩余航程。多艘同格时可循环选择。原版为自己的火箭选择目标时不会弹出查看面板。
2. 青色航线只画连续已探索的部分。未知目的地隐藏名称和坐标。对方移动时自动跟随选中对象，进入未探索格、退出星图或断开连接后结束查看。点击其他空格或关闭按钮也可退出。
3. 在“查看舱内”展开舱室俯视图。建筑、动植物和物资使用本机原版图标，乘员用所在格的人数标示。点格子可看物质、库存摘要、电量或开关等信息。界面不提供控制按钮，不会在本机生成复制人、载具或模拟世界。
4. 航线与状态随联机消息更新。舱室沿用星球发布批次，通常相隔约 10 秒，实际延迟受存档大小和网络影响。面板显示快照接收时间。查看图按格展示，不播放另一端的实时角色动画。
5. 当前支持双人配对，每名玩家最多发布 24 艘火箭，每条航线最多 128 格。火箭名称最多显示 48 个字符，超出的部分不影响原名称。迷雾限制作用于正常游戏界面，双方仍然交换星图与舱室数据，请与信任的好友配对。

## 0.2.28-cabin.1 复杂火箭交割（历史版本）

该版本使用配对协议 23，当前版本见上文。TCP 和 Steam 共用相同的交割逻辑。先结束旧版在途运输，各自保存并备份分档和 GalaxyFreight。首次建议使用测试殖民地。第一阶段地图模组按原有方式启用。

1. 按原版方式装载、指派乘员和选择目标。请确认乘员已经进舱。对方准备通电、空闲、上方畅通的火箭平台，等待最新订阅。若有多个平台，请确认所选位置仍然可用。
2. 航行中的舱室随所有者的星球发布。接收端只保存休眠快照，航行期间不会生成第二份乘员或运行另一艘火箭。同一玩家名下的星球之间仍走原版流程。
3. 跨玩家降落使用同一航次编号和最终舱室快照。接收端在自己的平台按模块恢复火箭，将舱内建筑、物质、乘员和设置迁移到新舱室坐标，保存成功才确认。接收后由当地玩家操作。原星球排班和舱外指派请重新检查。
4. 火箭模块按各自原版仓位交割，星际发射器原有 200 千克规则不变。单次载人交割含票据编号上限 2 MiB，航行快照合计上限 2 MiB，整次星球发布上限 8 MiB。嵌套载具、多仓装备等未覆盖的组合请先卸下。出现异常请保留双方保护档及记录，按下文恢复说明处理，避免再次派发。
5. 本版使用原版乘员存储和建筑创建流程。任务材料、优先级及可恢复的进度随舱交割，接手后由原版重新安排执行者。正在播放的动画、寻路和设备内部临时状态不保证逐帧延续。

实际验证使用双客户端 TCP，测试程序布置五模块火箭和两名乘员，缩短航行等待。房主已有另一艘火箭。到站及房主重载后检查了两人、穿戴背心、固液气货仓、箱内黄金、散落钻石、电池、开关、管道水、作物、哈奇和梯子蓝图。尚未覆盖自然全程飞行、每种设备和穿戴物、紧急逃生或 Steam 跨机。本轮有一次 TCP 超时，尚未专测这种复杂载荷的断线重连。

## 0.2.27-tear.1 时空裂口与共同胜利（历史版本）

该版本使用配对协议 22，当前版本请见上文。支持共同开局的独立分档，保留原版操作界面、只读星球订阅、TCP 和 Steam。升级前请备份双方各自的存档及 GalaxyFreight 文件夹。

1. 联机时，双方名下已激活的打印舱合计达到原版要求后，拥有开启器的玩家仍须按原版要求探索、保证视线和充能。在原版面板确认发射。请保持在线直至确认。
2. 同一个裂口只打开一次。另一端可以继续自己探索，收到开启消息不会揭开迷雾。开启引起的陨石雨在实际开启的星球按当地游戏时间进行。
3. 任一玩家都可以用自己的载人火箭前往已发现的裂口。抵达并停止航行后，使用原版穿越按钮。**穿越会按原版规则消耗火箭、舱内乘员和物资，无法返航。** 请先结束该火箭的其他交割。
4. 达到原版裂口胜利条件后，双方共享胜利结局。个人成就需要本机完成穿越，仍受原版成就规则限制。不会解锁对方的其他成就，也不会通过穿越交换科技和探索记录。其他胜利路线沿用原有规则。
5. 裂口消息与存档确认共用 Galaxy-Sky 保护档。升级前请在无在途事务的节点备份存档和 GalaxyFreight，优先用共同开局且尚未开启裂口的分档。

## 陨石雨跟随目标星球时间

- 使用原版陨石季和星图。陨石雨按最终目标星球归属，由该星球的玩家按本地原版日历触发。房主登记事件、推进公共航迹并裁定命中。好友能在本机可见范围内选中原版陨石雨，各自使用原版望远镜识别。没有配置陨石季的星球不会额外出现陨石雨。
- 在自己星球上配好原版导弹发射器、长程弹药和发射空间，在星图选择目标。地表扣弹和升空由本机执行。进入星图后由房主推进，好友侧在已探索格显示导弹位置提示。多个同类目标可以分别拦截。目标提前消失时已发射的导弹不会改打别的目标。
- 陨石雨和追踪它的星图导弹使用目标星球的模拟时间。好友暂停时，飞向好友星球的陨石和拦截弹都暂停。房主暂停而好友继续游戏时，飞向好友星球的航迹继续推进。同一玩家名下的星球共用该玩家的游戏时间。未拦截的陨石雨到达后交给目标星球的所有者。暂停中可以收到事件，恢复后地表才开始生成陨石。近程防御仍用本地原版逻辑。本版范围为普通星图陨石雨，不含大型撞击体剧情。
- 上述规则在联机期间生效。好友断线时，其所属星球的公共航迹冻结，重新连接从收到的首个时间样本开始，不补算离线时长。交割会自动生成 Galaxy-Sky 保护档。发生断线时保留双方存档和 GalaxyFreight，按各自 .head 第二行恢复最近的交割档或其后续存档再连接。请在上一版没有待交割任务和在途陨石雨时升级。分档进度不匹配时按提示恢复，勿删除 .head。

## 太空采矿、文物与公共库存

1. 双方用原版火箭前往已探索的太空资源点，配好钻石钻头、钻石及合适的货舱。停在目标格，沿用原版自动开采、过滤与收集界面。也可只派货舱去收集漂浮物。
2. 同一格可有多艘火箭。房主维护资源点剩余量、再生和公共库存。双方按实际开采量消耗钻石。产物先进入格子，任一方可用原版货舱收走，不保证开采者先取，也不平均分配。已经被拿走的份额不会再给第二艘火箭。
3. 好友端把原版工作量分批提交，连续工作时相邻请求至少相隔约 12 秒。不同倍速下按实际运行的模拟秒数计算，每模块最多积累 60 秒待处理工作。已提交的航班在交割确认前等待，不要强制拆除或更换模块。矿点再生按真实游戏在线时长计算，暂停仍计时，在线时仍可确认好友采集。
4. 断线后按 GalaxyFreight 中各自 .head 的第二行恢复最近交割档或其后续存档，再用原方式重新连接。保留原档和记录。不要从旧档重复派发。每批好友采集会写入请求、房主结算及好友入舱保护档，可能短暂停顿。每端本次会话只轮换本次创建且未被修改的 Galaxy-Mining 文件，保留最近三份，先前会话文件不自动清理。
5. 文物需要原版文物运输舱。让带空舱的火箭停在有文物的格子，等待自动收取。两艘火箭争抢同一件时，以房主实际扣除的结果为准。落空的一方不消耗舱位。一次性文物点生成后消失，文物仍可从该格收取。可再生点被取空后，在线时按房主游戏日恢复，离线时同批次充能进度重连取较大值。
6. 星球时间与火箭飞行沿用各自玩家的暂停和倍速。房主暂停时，好友仍可在本机推进飞行并请求现有库存。好友暂停时，不会自行积累新的采集工作量。交割回执和星图更新可以在暂停期间送达。
7. 请先结束上版在途交割再升级。双方须使用相同版本。

## 独立探索和公共星图

- 继续使用原版望远镜、星图、火箭和存读档。已知的开局区域保留。后续观察与航行分别揭开本机星图，加入房间或收到星球副本不会交换探索记录。新占领星球的订阅副本可在后台接收，待本地探索后才开放查看。
- 载人交割附带双方已完整探索的格子，时点与下方科研规则相同。未完成格子的进度彼此独立。已完成覆盖未完成，未知格附近沿用原版轮廓，合并不会额外产出数据磁盘。物资运输不会交换地图。
- 房主按联机消息发送星图格变化，重连时重发基线。矿点储量、文物充能与生成次数、漂浮库存和裂口标记独立于地表发布。未探索区域的实际内容不在原版地图上显示。双方继续模拟自己的飞行载具，已探索格可接收对方的载具位置提示。
- 当前共享的胜利路线仅限时空裂口。

## 载人交割与科研

- 正常游玩时，各玩家在自己的原版科技树选择研究项目。自己名下的星球共用本地科研。加入房间、查看订阅星球、传递货物、空载飞行及自己星球之间调动人员都不会合并科技。
- 复制人通过太空员舱或载人火箭从一个玩家交给另一个玩家时，两人共享一次已解锁成果。发送方以离站交割时为准，接收方以到站交割时为准。只发给对方，房主不会向其余玩家广播。以后新完成的项目保持独立，直到下一次载人交割。
- 不交换科研点数、未完成项目进度或队列。对方已经完成你正在研究的项目时，该项目会解锁并移出队列，已有投入留在该项目中，不退点。其余项目继续按本地顺序研究。
- 到站方保存后才回传解锁结果，发送方收到后会额外保存一份 Galaxy-Knowledge 存档。中断时按 GalaxyFreight 中各自最新交割记录恢复。请在上一版在途交割结束后再升级。
- 目前支持双人配对。普通房主统一模拟的旧入口没有独立科技树。

## 星际自动化

1. 在自己的星球建造原版星际信号发射器，接好自动化线并命名。建议名称包含星球名。天线须符合原版太空视野和运行条件。
2. 在自己负责的接收星球上建造原版接收器，在原版频道列表选择发射器。跨玩家新建或改名的发射器会随星球快照出现，若尚未更新，等订阅完成再重新打开列表。原版射程为星图 5 格。
3. 同一玩家名下星球间使用原版传输。跨玩家时，由房主登记并校验路线。选台后，信号变化随联机数据包独立发送，无需等待星球快照。接收器仍连接本地自动化线。不能在对方星球修改接线、选台或开关。

### 倍速、暂停与重连

- 每次红绿变化按顺序传递。接收端每个原版电路周期最多处理一次变化。不同倍速下保留变化次序，不保证两端持续时间相同。短到连原版发射器都未读到的开关变化无法传送。
- 接收方暂停时继续收取和缓存信号，恢复后依次输出。长时间暂停或持续高频振荡会增加延迟。本版每端最多 32 条跨玩家接收路线，每条最多暂存 8192 次变化，超限会提示并停止配对。
- 断线被检测到后频道失效，接收器保持上次输出，不自动发红。请勿依赖断线自动关闭设备。双方按下方步骤重新配对后恢复当前信号。离线期间和上次会话未播放的脉冲不会补发，游戏存档只保留频道绑定。
- 拆除重建的发射器有新的身份，即使在同一格重建也要重新选台。跨玩家传输范围为已归属的地表星球，飞行中舱室不参与远端频道登记。以下为旧版历史说明，版本及限制以本节为准。

## 0.2.19-readonly.1 只读订阅

该版本使用配对协议 14。联机包保留 Steam、TCP 和存档重连。共同开局、星球归属及运输沿用现有流程。升级前请备份各自的存档及 GalaxyFreight 目录，结束旧版正在进行的交割。

- 使用原版星球列表切换。在自己负责的初始星球或新占领星球上正常经营。
- 选择对方的星球后，左上角会提示「订阅星球 · 只读查看」。可移动镜头、选择建筑、查看属性和库存。复制人仍留在所属玩家的游戏中。
- 切入订阅星球会退出操作工具。建筑操作、优先级、拆除、建造、挖掘和储物筛选等受到限制。切回自己的星球后可重新选择工具。
- 断线时可查看上次收到的副本，仍然只读。重新连接后继续按星球接收数据。配对模式已移除额外的工单面板和指令转发。运输仍在发射方操作，并按原有归属及交割规则处理。

此模式适用于共同开局的独立分档。下方历史说明中，旧版统一模拟、早期配对和工单操作与本节冲突之处，以本节为准。

## 0.2.18-recovery.1 运输存档与重连

本节描述旧版协议 13 的恢复方式，新版本使用上方协议。建议升级前完成旧版运输，分别备份本地存档及游戏数据目录中的 GalaxyFreight。以下步骤适用于共同开局的独立分档。其他配对方式见 [PAIR.md](PAIR.md)。

1. 正常游玩时用原版保存。在途火箭、驾驶员、舱内物资和待交割的太空员舱、发射器载荷随本机存档保留。交割写入中会暂时阻止普通保存。等到提示交割已保存，再保存后续进度并退出。
2. 断线时不要重复派发。如果游戏还在运行，等待双方旧连接结束和本地写盘完成。如果退出过，双方各自加载最近的有效进度。拿不准时找到 GalaxyFreight 内本殖民地的 .head 文件，第二行是最近一次已提交的本机存档路径。请保留该文件及对应的 Galaxy-Freight 存档。Galaxy-Transit 是离站前的保护副本，交割提交后不可用它回滚。
3. 双方进入各自星球后，TCP 沿用各自的 native-room.txt，房主先按 F8，好友再按 F8。Steam 先离开旧房间，读档后由原房主重新建房并邀请好友。共同开局分档可从存档恢复配对信息，无需手写 native-pair.txt。若之前手动配置了该文件，它仍优先生效，详见配对说明。
4. 重连后尚未收到确认的运输会用原编号重试。出现交割分叉或保存失败时暂停跨星操作，保留全部记录，双方核对是否读回正确的交割档。不要删除 .head 或把好友整档覆盖到本地。暂停期间若有尚未完成的着陆动画，请恢复游戏时间以便写盘。

每笔跨玩家运输会在离站前另存一份保护副本，离站及到站仍会新建交割档，需留意磁盘空间。临时断线不会代替日常存档。未保存的普通模拟进度、断电损坏、丢失本地文件和手动回滚均不在恢复保证内。以下为历史版本说明，以本节为准。

## 0.2.17-transit.1 多星球运输

双方使用同一版本，Steam 和 TCP 共用协议 12。升级前完成旧版在途运输，备份双方最新存档和 GalaxyFreight 目录。建议先在测试殖民地试玩。

1. 等待新星球的归属保存及订阅完成。前往自己负责的发射星球，使用原版界面选择目的星球。航线、发射条件和平台要求仍按原版。
2. 两颗星球属于同一玩家时，火箭直接降落，太空员着陆舱直接出舱，星际发射器的载荷沿原版航线飞行。这类运输不产生跨档交割记录。联机期间的星图航段仍由房主确认。
3. 交给另一名玩家时，按实际发射和目标星球记录航次与载荷。火箭在目的星球上匹配所选平台，太空员着陆舱在目标格恢复，星际发射器优先使用目的地原版信标。接收端保存成功后才确认，不要在等待时重复派发。
4. 发现平台不符、归属冲突、缺失发射记录等错误时，保留双方交割记录，按下方存档恢复说明处理。仍为双人预览。PioneerLander 为太空员着陆舱，EscapePod 逃生舱不在本次范围。载具、装备与复杂库存仍有下文所列限制。

## 0.2.16-multi.1 多星球经营

房主和好友均安装本版，使用同源双初始星球分档。Steam 与 TCP 共用协议 11。升级前请完成在途交割并保留双方最近的交割档及归属记录。

- 归属保存后，新占领的星球自动进入所属玩家的发布队列。每轮先发初始星球，再逐一发新增星球。每轮间隔至少约 10 秒，场景大或星球多时会延长。每颗星球有独立版本、场景及存档副本，单颗星球发布包上限 8 MiB。
- 原版切星界面可查看已同步的星球。仅在自己名下的星球使用原版操作工具。
- 订阅星球复用原有地形、可见区域、建筑、库存、物品和动植物规则。副本不加载远端复制人，沿用物理、管道与建筑运行限制。实际执行由所有者的复制人完成。
- 本次扩展地表经营和工单。仍为两名玩家，新增星球数量不代表可加入的玩家数量。

## 0.2.15-crew.1 载人联机预览

双方安装同一版，使用同源双星分档和 Steam 或 TCP。联机协议为 10。升级前完成在途交割并备份双方存档。请用测试殖民地。下文旧版本的载人限制已部分解除。

- 在自己负责的星球建造火箭。接收方准备空闲、通电、上方畅通的原版火箭平台，等待订阅更新后选择目标。提示等待航线确认时，保持当前目的地，稍后重试。星图每一跳由房主确认，飞行速度、燃料、舱内活动在发射端按原版运行。对端保存舱内场景和乘员名册的休眠副本，暂不显示可操作的同步航行火箭。
- 载人火箭抵达好友星球后，原端发布模块、舱内格子、场景和乘员。对端按本地平台和舱内坐标恢复。太空员着陆舱 PioneerLander 使用原版下降与出舱。接收方独立恢复乘员和分配代理，原星球床位、排班及设备指派请重新检查。
- 联机时对无主星球发起着陆，由房主分配给发射者。离线时先核对并确认，落地后立即在本地经营。对方订阅归属记录。普通火箭仍需要可用平台，先用太空员着陆舱开拓。逃生舱 EscapePod 不在当前验证范围。
- 交割沿用 Galaxy-Freight 存档和 GalaxyFreight 目录。到站回执以接收端保存成功为准。离站后如目标平台被占用或提示版本分叉，请停止操作，保留交割记录，双方回到各自最近成功交割档。不要继续保存异常场景。到站后请自行保存后续进度。
- 本版优先测试双模块二氧化碳火箭、单名普通乘员和散装矿物。复杂舱内建筑、多仓设备、穿戴装备、动植物、独立嵌套载具和高级火箭未全面支持。建议卸下装备、清空复杂库存。单次载人交割上限约 512 KiB，单个模块仓位沿用货物编码上限。

## 0.2.14-local.1 星球内发射和收货

双方升级同一版本。以下内容仅适用于同源双星分档。原版建造星际发射器，确保已供电、上方畅通、星图目标可达，装入辐射粒子和物品。目的端可建造并供电给原版信标。落地后在原版货舱上指派开舱，复制人执行工单。

- 原版决定发射条件、装舱数量、粒子消耗和升空。好友的货舱离开本星球后把实际载荷交给房主，房主使用原版星图推进飞行。房主发往好友星球时，在到达目标星图格后把载荷交给目标端。当地原版游戏决定落点和卸货。双方都只发布自己负责的星球。
- 支持普通元素、食品、可种植种子和未穿戴的常规装备。按物品类型记录标签、材质、单位数、温度、病菌、腐败进度、调味、突变编号、分析标记、装备耐久、外观及气液库存。运行期间食物会按原版规则变质。装备不携带原玩家的复制人分配关系。特殊脚本、多仓装备和嵌套固体不在支持范围。
- 保留每个方向的交割编号和本地记录。发射与接收阶段会各自生成交割存档。交割与开舱是两件事。请定期单独保存开舱后的进度。跨机重连前按 PAIR.md 选择各自最新存档。两版协议不同，勿在旧版尚有未完成交割时切换。

### 存档恢复

- 每次离站和到站各自在当前存档所在目录新建一份 Galaxy-Freight- 开头的原版存档。保存可能短暂停顿，频繁发射会增加磁盘占用。请保留各自最新交割档和游戏数据目录 GalaxyFreight 内的本地记录。
- 断线后双方选用各自最新交割档或由其继续游玩的新存档，按照 PAIR.md 重新配对。每份 .head 文件第二行记录对应存档路径。已出站但未收回执的货舱会以同一编号自动重试，无需重新装货。若提示分叉，请停止发射并核对双方所选存档，勿删除记录强行重置。若交割保存失败，请返回上一次已成功保存的版本重连。

## 0.2.12-quiet.1 订阅星球模拟隔离

双方更新到同一版，支持 Steam 与 TCP。启用 CGM-MultiStart 和眼冒金星，按下方流程新建双星。旧分档不自动转换。

- 共同开局分档保留两颗星的原版建筑、物品、动植物和地形，仅保留自己负责星球的初始复制人。订阅数据不发送复制人和分配代理。
- 用原版星球行查看对方的星球。
- 订阅星球保留发现状态与原版显示。加载带无复制人标记的双星分档后，每个原生物理帧排除对方星球区域。切星、断线和读档不会主动解除过滤。仅限归属匹配、无远端复制人、原版活动列表包含本地星球和对应远端星球的情况。
- 订阅星球仍可在原版界面查看。按存档归属跳过建筑、物品、动植物的常规模拟、状态机和数值更新，过滤管道、轨道、端点和部分电力回调。切到对方星球时，自有星球继续运行。断流后仍按本地归属过滤。
- 只有所有者发布的快照用于更新该星球。订阅端的本地变化不上传、不合并、不做逐帧回滚。下一版快照覆盖支持的字段。显示动画和界面仍可刷新，请使用测试殖民地。
- 每轮约 10 秒开始发布所属星球，传输和场景刷新还需要时间。非地基格子更新元素、质量、温度和病菌。收到完整版本后，在游戏线程清理已经消失的对象、生成新对象，随后更新容器内容。无需重新载入存档。双方必须使用同一新版，推荐使用新的双星测试殖民地。
- 常规完工建筑按位置、朝向、材料匹配。更新非地基建筑温度、耐久、启用状态、电池电量、阀门流量、阈值传感器、信号开关和输出端口。生产机器按原版配方编号更新队列数量和进度值，各个储存组件按本机顺序分别接收固体、气体和液体。
- 管道按格更新气液内容，运输轨道单独接收货物。物品包括普通固体、瓶装气液和部分食品与蛋的状态，记录温度、病菌、新鲜度和孵化进度。普通物品与轨道货物分开计数。
- 动物优先沿用当次连接中已匹配的对象，再按种类就近匹配。更新位置、年龄、生命、热量、野性、繁殖权重等已有数值。可拔除植物同步成熟度、灌溉、施肥和突变编号。
- 仍有限制。全局电路结算、延时事件、自动化和第三方脚本等仍可能改动订阅副本。不会复制完整的 AI 行为、生产任务上下文、自动化网络内部历史、管网拓扑设置或全部遗传信息。火箭、打印舱、嵌套容器和特殊建筑不保证还原。建筑占位冲突会跳过本次创建。科研按本页顶部的载人交割规则处理。单星快照上限 8 MiB，其中场景最多 4 MiB。
- 分别保存自己的 Galaxy- 开头存档，联机恢复参考 PAIR.md。不同星图的手工配对不启用星球覆盖。

## 双人双星 · 本地模拟

双方使用同一版联机 Mod，均启用 CGM-MultiStart 和眼冒金星。在主菜单开房，共同选择恰好两颗初始星。选人页显示房主与好友的归属，默认主星归房主、附加星归好友。任一方可点交换归属，三名候选人跟随他们所在的星球。每次更改都需要好友重新确认。

房主完成欢迎流程后，程序从同一个初始星群分别生成 Host 和 Guest 本地档。两颗初始星都能查看。自己的星球使用原版工具，对方的星球只供查看。请使用 Galaxy- 开头且对应自己角色的存档保存进度。房主的原始共同开局档仍包含双方名单。

此入口面向新建双星。单星、三星及直接载入普通旧档继续使用下方的房主模拟模式。已有 native-pair.txt 会启用手工配对模式。分档后的联机恢复仍需依照 PAIR.md 重新绑定。两份档的后续进度独立，跨星运输限上文所列原版发射器，科研按本页顶部的载人交割规则处理。

## 房主统一模拟

两个《缺氧》客户端各安装同一版 Galaxy Together Native Preview。房主运行模拟，好友从主菜单自动下载并进入房主的双星世界。双方可独立切星，用原版工具挖掘、建造、拆除和调整工单优先级。好友当前查看的星球会更新工单、建筑、地形、散落的固体原料，以及存档中已有复制人的位置、朝向和动画。升级时房主与好友都需要安装新版。

## 新电脑安装

先关闭《缺氧》，完整解压 ZIP，再双击 `Install.cmd`。它用 Windows 当前的「文档」目录安装，只更新联机 Mod 文件。也可手动把压缩包内的 `GalaxyNativePreview` 整个文件夹复制到 `文档/Klei/OxygenNotIncluded/mods/Local`。最终 `Local/GalaxyNativePreview/` 下应直接看到 `mod.yaml` 和 `GalaxyNativePreview.dll`。游戏需要启用眼冒金星，模组菜单勾选 **Galaxy Together Native Preview** 后按提示重启。

## Steam 共同开局

1. 双方安装同一版联机 Mod，启用眼冒金星。房主启用已有的 `CGM-MultiStart`。使用本机已验证的游戏构建 766861。
2. 房主从 Steam 启动游戏，在主菜单左下点 **Steam Multiplayer → Create Steam room → Invite Steam friend**。叠层关闭时使用面板中的好友列表。好友在自己的游戏菜单接受邀请。
3. 房主正常选择新游戏，在目的地界面点 CGM 齿轮进入原版模组星图。好友看到「共同开局」，可搜索及添加或移除星球、将附加初始星设为主星、修改种子。房主继续在已有 CGM 界面操作。更改种子和星球成员均调用 CGM 自身逻辑。
4. 好友点「确认当前版本」，然后房主点 CGM 的生成按钮。原版地形生成完成后，两端进入共同选人。好友可以切换各初始星、重抽、改名，使用「筛选」选择原版兴趣和已启用 DLC 提供的体型。房主仍用原版候选卡。
5. 查看所有初始星的选人页后，好友确认当前版本，房主点出发。如果候选人或星图又被修改，当时的确认会失效。双星开局时，双方自动载入各自分配的本地档。
6. 房主也可以在 Steam 房间中正常载入已有殖民地，好友随后自动入档。已经绑定独立存档的配对模式继续遵循其原有操作。

好友的共同开局面板提供种子、星球成员、主星及候选人操作。六角格拖拽、故事特质和其他 CGM 高级项仍通过房主的 CGM 界面编辑。高级项的变化也会使旧确认失效。联机包仅含联机 Mod，房主保留现有 CGM 安装。

## 源码与复测

在工程根目录执行 `pwsh -File Coop/native/Build.ps1`。构建脚本核对已审计的游戏程序集哈希。发布包只包含 Mod 文件。

`Run-Steam-Lab.ps1` 使用独立配置启动一个客户端，验证实际 Steam 开房和邀请入口。`Run-Lab.ps1` 只给房主放置第一阶段 `Shack` 双星测试档，好友的存档目录为空。传入 `-VerifyWork -GuestWithoutMapMod` 可启用仅限实验用的原版工单和视图采样工具。

`SessionTest.cs` 在独立进程中使用真实回环 TCP 验证加入、两端指令顺序和分页、非法指令、错误存档、房间变化和无效游标，同时验证 Steam 消息封装、游戏握手以及启动参数解析。Steam 跨账号连接要在两个账号的真实客户端验收。使用 `Run-OpeningLab.ps1 -Lab ...` 可用两个隔离客户端复现 TCP 从零建档与共同选人。

## 0.3.39 · 在线协作预览 / Online cooperation preview

- 房主发起共同保存，当前在线玩家暂停。恢复部分席位共同档时请使用相同的在线阵容。缺席席位的交割记录需要保持一致。旧档不自动转换。
- 星球改派需要房主、原所有者和接收者参加。完成后重新建房。增员和火箭改派仍按原有规则。
- Steam 在请求之间探测更好的路径。房主离线时，好友可尝试旧版 P2P，若仍共享原 Steam 大厅，还可尝试大厅消息。没有公共大厅时无法走该通道。
- The host starts a group save. Online players pause. Restore a partial snapshot with the same online roster and unchanged records for absent players. Legacy saves retain their original rules.
- World reassignment requires the host and both parties. Recreate the room afterwards. Enrollment and rocket reassignment retain the original rules.
- Steam checks for better routes between requests. Without the host, peers can try legacy P2P and can use Lobby messages only while sharing the original Steam lobby.

## 0.3.38 · 观看、标记和语言 / Views, pins and language

- 联机 → 更多。默认启用自适应同步，可关闭。语言按钮按跟随游戏、中文、English 切换。两项偏好仅保存在本机 GalaxyDisplay.txt。
- 当前观看的星球优先。往返耗时达到 350 / 950 毫秒时，复制人动画上限为 5 / 2 Hz，Lobby 至少使用第一档。连续五个较好样本恢复一档。高负载下温度与病菌细节跟随定时快照，后台自动订阅进一步放慢。已关闭、手动项保持原设置。「立即刷新」直接请求所选图层，仍按带宽排队。
- 在游戏中按 Enter 输入，点击「标记画面中心」发送坐标。队友在聊天记录里点「定位」切换到已探索的位置。十字标记显示 15 秒。标记只用于查看，不下达指令。
- Co-op → More toggles adaptive sync and cycles Auto / Chinese / English. Manual settings remain intact. Refresh requests the enabled layers immediately, subject to transfer bandwidth.
- Press Enter to chat. Choose Map pin and click a cell or hold for 0.3 seconds and drag to share an area. Right-click or Esc cancels. Click Locate in chat to view a discovered location for 15 seconds. This does not issue orders.
