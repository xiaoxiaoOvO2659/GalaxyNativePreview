Galaxy Together V0.3.129 · 交割与重连修复 / Transfer and reconnect fixes

中文

请所有玩家一起更新并重启游戏。联机协议仍为 74。继续使用原存档前建议先备份。

V0.3.128 · 火箭交割和重连
- 修复先锋着陆器等特殊载荷被当成普通物资拒收的问题。火箭预检和实际还原按同一套仓位规则处理。已核实的载人火箭缺少科技快照时，仍可接收人员和货物。
- 火箭分片缺失、顺序异常或校验失败时，丢弃不完整的缓存，等待从头重传。合并重复提示。清理延迟时保留原始错误和存档保护，允许网络继续运行。
- 减少其他玩家写盘对断线席位重连的影响。接收端正在保存已核实的火箭时，可保留交割记录并恢复连接。读入其他存档时，不再误触发另一份存档的共同恢复，原记录保留。
- 连接诊断新增恢复核对阶段和距上次游戏数据收发的时间，方便区分房间在线与游戏同步状态。
- 读档时若停留在队友的只读星球，优先返回自己的起始星球。无所属星球的玩家保留观战席位。
- 已搁置的火箭可由接收方在「更多 → 已搁置货物」核对编号，重试一次，成功后保存。回档重发可能产生新编号。若已到站，请勿再恢复同一艘船、重发或拆船。

V0.3.129 · 科技与实物交割分开处理
- 科技、星图快照或回执缺失、损坏、目录不同或导入异常时，提示并跳过受影响的知识交换。修复人员传送、火箭换乘、对接货运及星球改派因附带信息异常而卡住的问题。传送前后技能点核对差异记入日志。
- 普通物资中能还原的部分正常接收，无法解析的部分随收据暂存。整批生成失败且现场清理成功时，自动保留原始货物，后续交割可以继续。补齐内容后可在「更多」中单独重试。暂存表示数据已保存，物品尚未生成。
- 扩展读档视角检查，兼顾旧双人档、离线读取和镜头初始化较晚的情况。保留正常舱内视角和手动查看队友星球的选择。
- 保留交割编号去重、归属、数据边界与本地写盘检查。未成功保存不会确认到站。

English

Everyone should update and restart the game. Protocol 74 is unchanged. Back up your saves before continuing.

V0.3.128 · Rocket transfers and reconnection
- Rocket preflight and restoration now use the same storage checks for special payloads such as Pioneer Landers. A verified crewed rocket can deliver crew and cargo even if its research snapshot is missing.
- Incomplete, out-of-order or corrupt rocket fragments are discarded and retried from the beginning. Repeated warnings are grouped. Slow cleanup retains the original error and save protection while networking continues.
- Unrelated saves are less likely to block a disconnected player from rejoining. A verified incoming rocket can keep its manifest while reconnecting during a local write. Loading another save preserves pending joint recovery records without starting the wrong recovery.
- Diagnostics show recovery status and time since the last gameplay traffic separately from lobby contact.
- Loading a teammate’s read-only view returns you to a local planet, preferably your starting world. Players without planets remain spectators.
- For a held rocket, the recipient can check the ID under More → Held shipments, retry once and save after recovery. Resending after rollback can create a new ID. If the ship has arrived, do not restore it again, resend it or dismantle it.

V0.3.129 · Optional research exchange
- Missing, damaged or incompatible research and map data, reply errors and import failures now skip the affected knowledge exchange with a warning. This addresses stalls in Duplicant teleportation, boarding, docked cargo transfers and planet reassignment. Skill point discrepancies are logged.
- Valid cargo arrives normally. Unresolved entries are saved with the receipt. If spawning fails and cleanup succeeds, the original shipment is held automatically so later transfers can proceed. Retry it separately under More once missing content is available. Held cargo is saved but has not spawned.
- Camera recovery also covers older paired saves, offline loads and late camera initialization. Valid cabin views and subsequent manual visits to teammates are preserved.
- Transfer IDs still prevent duplicate retries. Ownership, data boundaries and local save checks remain in place. Arrival is acknowledged only after a successful save.
