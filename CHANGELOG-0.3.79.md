Galaxy Together V0.3.79 | V0.3.74–V0.3.79

建议所有玩家备份存档并一起更新。五人及以上仍为实验性支持。
Back up your saves and update together. Groups of five or more remain experimental.

V0.3.79 跨玩家火箭降落 / Landing on a teammate’s planet
• “任意平台”使用目标星球所有者发布的平台，关闭建筑订阅也能降落。原版下拉框仍需可见的平台才能单独选台。选择“任意平台”会清除旧选择。
• 所有者按实际占用、启用状态、火箭各模块尺寸和上方地形检查落点。多人档不再因平台信息超过 5 秒就判定无法降落。等待匹配回包，遇阻提示并重试。交割前跳过不可用平台，指定平台则等待原址。到站再次核实，保留交割编号和已提交落点。双方更新后启用完整检查。
• First Available uses the owner's pad reports even with building previews off. Individual pads still need to appear in the native dropdown for manual selection. First Available clears the previous choice.
• The owner checks occupancy, operational status, module dimensions and overhead clearance. Reports older than five seconds no longer block multiplayer landings on age alone. Rockets wait for a matching reply and retry when obstructed. Automatic selection skips unavailable pads. Explicit choices wait for the selected site. Arrival checks the committed pad again without changing the transfer ID. Both clients need the update for full checks.

V0.3.78 交割存档 / Background transfer saves
• 游戏线程生成快照，后台低优先级压缩、写入主体并计算摘要，等待时减少磁盘访问。刷盘、校验和交割记录提交完成后才确认。未启用压缩、其他补丁修改压缩方法或写入失败重试时沿用同步保存。大型殖民地仍可能短暂停顿。
• The game takes a snapshot, then a lower-priority worker compresses, writes and hashes it. Waiting no longer polls the disk every frame. Receipts wait for durable storage, verification and journal commit. Uncompressed saves, patched compression methods and failed-write retries use synchronous saving. Large snapshots can still cause pauses.

V0.3.77 订阅补货 / Receiver requests
• 接收方经营者自动订阅或立即刷新配对发送星球时，可同时请求已有气液固库存，无需对方观看。沿用交割凭据和原版出料，重复刷新不会重复发货。满仓、断线或暂停交割时等待。定时和满仓发送仍有效。清理接收仓零质量气液空包。
• Automatic and manual refreshes of the paired source planet request staged gas, liquids and solids. The sender need not watch the destination. Native outlets drain local storage. Receipts prevent duplicate deliveries on refresh. Full buffers, disconnections or paused transfers defer delivery. Timers and near-full dispatch remain active. Empty fluid packets are cleared.

V0.3.76 存档与积压 / Checkpoints and backlogs
• 内部交割档跳过预览图和末尾强制内存回收。先写临时文件，刷盘后再改名，崩溃留下的 .partial 不用于恢复。积压时给当前订阅增加每帧处理时间，等完整应用后再存档。原版手动和自动存档不变。
• Internal checkpoints skip preview images and forced garbage collection. Temporary files are flushed before renaming. Incomplete .partial files are excluded from recovery. Backlogs give active previews more processing time per frame. Saving waits for the whole preview. Manual saves and autosaves are unchanged.

V0.3.75 物质传送器 / Buffered teleporters
• 跨玩家传送器将气体、液体、固体暂存在原版库存，合批交割。发送端分别可存 60、600、200 kg，接收端容量翻倍，上一批可继续排出。按目标星球订阅节奏调度，刷新可在 4 秒后触发。低流量按秒模式等待 6–30 秒，手动或按周期最长 30 秒。达九成容量或 100 堆可提前发货，单批最多 128 堆。
• 关闭订阅仍能运输。双方分别落盘确认。暂停、离线、满仓或等待回执会延长实际等待。恢复后续传。旧端使用原容量，超额暂存需双方更新。同一玩家经营两端时保留原版运输。
• Cross-player teleporters batch gas, liquids and solids in native storage. Senders hold 60, 600 and 200 kg respectively. Receivers hold twice as much so the previous batch can keep draining. Destination refreshes can trigger dispatch after four seconds. Low-volume timers use 6–30 seconds, or up to 30 seconds for manual or cycle settings. Dispatch can start at 90% capacity or 100 stacks, with up to 128 stacks per batch.
• Transport works with previews off. Both players save before acknowledging. Pauses, outages, full buffers and pending receipts may delay delivery. Transfers resume when ready. Older peers use native capacity. Update both sides for oversized buffers. Locally owned pairs retain native transport.

V0.3.74 多人界面 / Multiplayer UI
• 五人起名单双列，改派对象每行四位，八人同屏，更多玩家可滚动。昵称、状态、延迟分栏，15 秒内无样本显示横线。TCP 房主点击队友行复制席位码，改派时悬停看昵称。
• 统一聊天、订阅、改派和星球列表的玩家配色。大房间默认展开自己，其余玩家可点击展开，分列显示状态和数量。五人起开启传送器时，选星和选人页可切换进度与配对表。配对规则不变。中英文界面同步更新。
• Larger rooms use two roster columns and four reassignment choices per row, with eight players visible and scrolling for more. Names, status and ping are separate. A dash replaces samples older than 15 seconds. TCP hosts can click a row to copy a seat code. Hover over reassignment targets for names.
• Chat, subscriptions, reassignment and world lists share player colors. Larger rosters expand your own worlds first and separate status from counts. With teleporters enabled in groups of five or more, switch between progress and pairing views during asteroid and crew selection. Pairing rules are unchanged. Both Chinese and English UI text was updated.