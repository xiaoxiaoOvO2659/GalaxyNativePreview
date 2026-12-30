Galaxy Together V0.3.123 · 订阅与重连稳定性 / Subscription and reconnect stability

中文

建议所有玩家一起更新。更新前请备份存档。若重启后联机面板仍显示旧版，请等待 Steam 下载完成，再重启一次游戏，并检查是否同时启用了本地版和工坊版。

V0.3.123 订阅与重连
- 每条连接逐颗请求星球，优先处理手动刷新和正在查看的星球。重连时复用现有只读场景并根据所有者数据重新核对。
- 建筑和物品分帧创建，减少快照复制。可用内存不足时缩小增量缓存，延后自动后台订阅，仍可手动刷新。
- 修复只读场景尚未加载完成时，重连误报需要完成交割的问题。重连请求会保留，待本次更新完成后自动继续。
- 本机低内存双客户端测试完成了连续占领、三次重连及旧档恢复。未观察到内存峰值明显下降，大型殖民地首次完整订阅仍需要时间和内存。

V0.3.122 星球占领与席位恢复
- 房主写入星球归属失败时，恢复原归属并自动重试，保存成功后再发布变更。
- 修复预留星用完且双方席位名单不同步时，原有玩家重连可能被误判为观众的问题。保留需要房主裁决的占领记录。

V0.3.121 联机与交割隔离
- 修正含观战席位的好友直连。其他玩家之间的归属差异不再限制无关连接。同一分支等待改派或选人时可继续一般通信。
- 公共结算等待确认期间，凭据一致的运输仍可继续。安全暂存的写盘重试不再阻止无关改派，实际写盘及人员迁移仍有存档保护。
- 订阅异常按星球单独重试，辅助任务分别恢复，合并重复提示。

English

Update all players together and back up your saves first. If the multiplayer panel still shows an older version, let Steam finish downloading and restart the game again. Check that the local and Workshop copies are not both enabled.

V0.3.123 Subscriptions and reconnects
- Each connection requests one world at a time, prioritizing manual refreshes and the world in view. Reconnects reuse existing read-only scenes and check them against the owner's data.
- Building and item creation is spread across frames with fewer snapshot copies. Under memory pressure, delta caches shrink and automatic background requests wait. Manual refresh remains available.
- Reconnecting during a read-only update no longer produces a misleading freight error. The request stays queued and resumes automatically when the update finishes.
- Two local clients under memory pressure completed consecutive claims, three reconnects and recovery from an older save. Peak memory did not drop significantly. Large first-time subscriptions still need time and memory.

V0.3.122 Colony claims and seat recovery
- If the host cannot save an ownership change, restore the prior ownership and retry. Publish the change only after saving succeeds.
- Fixed returning players sometimes entering spectator mode when rosters differed and no reserved worlds remained. Claims awaiting a host decision are retained.

V0.3.121 Connection and freight isolation
- Fixed direct peer connections with spectator seats. Unrelated ownership differences no longer restrict these links. Normal traffic continues on the same branch while waiting for reassignment or crew selection.
- Freight with matching records can continue during public settlement review. Safely staged write retries no longer block unrelated reassignments. Save safeguards remain in place for active writes and crew transfers.
- Failed subscriptions retry per world. Auxiliary tasks recover independently and repeated warnings are grouped.