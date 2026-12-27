Galaxy Together V0.3.71 · V0.3.70–V0.3.71

更新前请各自备份存档，全员更新后重启游戏。需要《眼冒金星》，联机协议仍为 74。工坊下载后若面板仍显示旧版，请在主菜单等检查完成再退出重开，避免同时启用本地版和工坊版。
Back up each save, update everyone and restart. Spaced Out! is required. Protocol 74 is unchanged. If the panel still shows an older build, wait at the main menu for the Workshop check, then quit and reopen the game. Enable only one copy.

### V0.3.71 · 星球改派与传送器 / Teleporters after reassignment

- 改派星球时，复制人传送器保留发现状态、出口使用记录和剩余冷却进度。新所有者读档后可以继续充能。物资传送器保留激活、待激活状态及气、液、固三仓的物质、质量和温度。
- 只移交本星球两台设备自己的库存，配对端库存不受影响。原端在封存数据后清空已交接库存，确认清空后保存。两颗星球改归同一人后，已激活的接收器可先排出已到账的物资，即使发送器还未被发现。
- 星球配对不随改派改变。房主及交接双方参与即可，无关的搭档可以离线。交接有传送器状态的星球时请收发双方都使用 V0.3.71。未确认接收端支持时只暂缓该笔改派，更新后可重试。中断恢复沿用改派凭据中记录的交接格式，仍可读取旧凭据。

- A reassigned colony keeps its teleporter discovery and receiver use history. Recharge resumes from the saved point after reload. Both supply endpoints keep activation and pending activation, plus the elements, quantities and temperatures in all three storage bins.
- Only the two endpoints on the transferred world give up their cargo. The paired world keeps its stock. The source seals the payload, clears the transferred bins and checks them before saving. When the same player owns both worlds, an activated receiver can dispense delivered cargo even if the sender is still hidden.
- Pairings stay with the planets. Only the host and the two parties need to participate. Update both parties to V0.3.71 to transfer teleporter state. If receiver support is unconfirmed, only that reassignment waits. Update and retry. Recovery remembers the agreed transfer format and still reads older receipts.

### V0.3.70 · 共同开局、双组传送器与异常恢复 / Starting worlds, two pairs and recovery

- 2 至 4 人可以选择同款初始星，包括房主选中的类型。按席位和实际世界分档，每人拥有独立的星球、打印舱和所选复制人。启用的故事特质在全星图各分配一次。提前按原版规则清理无效 DLC 混搭，减少重复确认。选星和选人进度移到右侧，可拖动、收起，空间不足时自动缩起。
- 四人新档默认开启两组双向传送器。房主选第一组两人，另两人自动配对，所有人可见。开关同时控制两组。复制人、气体、液体、固体分别按路线交割。同一玩家有两条线路时轮流更新状态，离线或失效的线路独立暂停。双组需全员 V0.3.70 或更高版本。两人、三人及旧档沿用原配对。
- 同款史前星同时触发灾星时，保留全星图唯一的灾星和原目标，另一颗星球的有效请求也会获得确认，避免卡住交割。修复公共进度空消息误报房主采集记录分叉的问题。
- 交割记录按玩家独立核对。损坏、席位不符或在途记录分叉时显示原因，暂停相关路线，聊天、订阅和其他路线继续。修复记录后可重试，也可搁置。「继续」和「删除」均需二次确认。缺少定义的物品可保留原始数据，分叉归档不会自动签收。没有明确货单时删除仅清提醒，人员、载具和原记录保留。
- 普通货舱、多舱或管道投放中断时，撤回可安全识别的本次投放，保留原货单。凭据被占用时按原编号自动重试写入，其他路线可先保存。游戏存档和凭据均落盘后才确认，避免重复投放或提前签收。
- 星球和火箭改派可从匹配的检查点按原编号恢复。核对席位、分支、交割记录、存档和载荷，保留未写完的存档供排查，修复深目录下暂存路径过长。人员或载具变更无法安全撤回时，保护本机存档并提示重读安全档。
- 按 Enter 或打开聊天，点「通知历史」查看本次联机最近 100 条通知。日常交割直接收纳，公共结算、协作、团队成就及共同存档单独提示。30 秒内同来源、同类别、同内容的通知合并计数。聊天框不再上下跳动，草稿和未读数独立保留。旧版发出的纯文本仍可能显示在聊天中。

- Two to four players can pick the same starting type, including the host's choice. Each seat gets a distinct world, Printing Pod and selected crew. Each enabled story trait appears once across the cluster. Invalid DLC mixes are cleared before confirmation. Drag or collapse the right-side progress panel during world and crew selection. It collapses when space is tight.
- New four-player games enable two bidirectional teleporter pairs by default. The host picks the first pair and everyone can see both. One switch controls both pairs. Duplicants, gases, liquids and solids follow their own routes. Links to the same player report status in turn and pause independently when offline or stale. Both pairs require everyone on V0.3.70 or later. Two- and three-player games and existing saves keep their original pairings.
- Concurrent Demolior triggers keep one impactor and its original target. The other valid request is acknowledged so transfers can continue. Empty progress messages no longer cause false host mining history conflicts.
- A damaged log, wrong seat or conflicting in-flight record pauses the affected route with an explanation. Chat, subscriptions and other routes continue. Repair the record and choose Retry, or Defer it. Continue and Delete require confirmation. Unresolved cargo can retain its raw data. Archiving a conflict does not confirm delivery. Without a matching shipment, deleting a warning keeps crew, vehicles and records.
- Interrupted single-pod, multi-pod and conduit deliveries undo only identifiable changes from that attempt and keep the manifest. Locked receipts retry under the original ID while other routes can save. Acknowledgements wait for both the game save and the receipt, preventing premature confirmation or duplicate delivery.
- Resume interrupted rocket or asteroid reassignments from matching checkpoints with the original ID. Recovery checks seats, history, receipts, save and payload. Incomplete saves are kept for diagnosis. Shorter temporary paths help on deeply nested installs. Unsafe partial crew or vehicle changes block local saving and prompt a safe reload.
- Press Enter or open Chat and select Notification history for the last 100 notices in this session. Routine transfers go there directly. Settlements, assistance, team achievements and shared saves appear separately. Identical notices from the same source and category merge for 30 seconds. Chat stays in place, with its draft and unread count intact. Plain text from older clients may still appear in chat.

### 验证范围 / Test coverage

双端核对了灾星撞击与拦截、地热与 Minnow 奖励、改派和读档。四端核对六种故事奖励。两组人员和三类物资同时传送使用本机 TCP 四客户端精简四星图，未测四台独立电脑。
Two clients verified impact, interception, geothermal and Minnow rewards, reassignment and reload. Four clients checked six story rewards. Concurrent crew and cargo tests used four local TCP clients on a compact four-world map. Four separate computers were not tested.
