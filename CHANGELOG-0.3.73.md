## V0.3.73 多人开局 / Larger groups

- 2～4 人为常规模式，5 人及以上为实验性功能。按实际加入人数开局。新档传送器默认 2～3 人关闭、4 人及以上开启，房主可调整。启用时每两人一组，先选第一组，其余按席位顺序配对。奇数时最后一人不配对，八人四组。旧档配对不因离线重排。
- 扩展 Steam 和 TCP 大厅、席位码、昵称、开局进度、选星选人、共同 DLC、故事分配及扩展星图选址。星图仍须有足够位置和间距，人数受平台、编号及机器性能限制。
- 扩展星球归属与改派、协作、成就、订阅、直连和重连、存档迁移与历史匹配、交割和异常恢复。聊天和中转数据按包容量轮转，5 人以上的交割通道异常仅提示相关双方。保留旧档，建议全员同步更新并先备份。八人完整流程仍待验证。
- Standard play supports 2–4 players. Groups of 5+ are experimental. The roster locks at start. Teleporters default off for 2–3 and on for 4+ in new games. The host can change this and choose the first pair. Remaining seats pair in order, leaving the last odd seat unpaired. Eight players get four pairs. Disconnects preserve saved links.
- Expanded Steam and TCP lobbies, seat codes, names, setup progress, asteroid and crew selection, shared DLC, story distribution and placement on larger maps. Spacing, available sites, platform limits, IDs and hardware still constrain group size.
- Extended ownership, reassignment, collaboration, achievements, subscriptions, direct connections, reconnects, save migration, history matching and transfer recovery. Chat and relayed data rotate within packet budgets. In groups of 5+, transfer channel warnings go to the pair involved. Back up existing saves and update together. Full eight-player runs remain unverified.

## V0.3.72 交割重建与管线替换 / Transfer recovery and pipe replacement

- 传送器停运时，先确认双方在线，查看联机面板的具体提示。若提示公共结算记录不同，请房主在「房间与改派」核对星图资源，可以先选「稍后处理」。选择「确认使用房主公共资源」会采用房主的公共资源记录。单纯的公共结算差异无需重建交割。
- For a stalled teleporter, check that both players are online and read the multiplayer status. For a shared settlement warning, the host can review the starmap resources in Room, defer the decision, or choose Use host resources. A public settlement mismatch alone does not require a transfer reset.
- 只有交割记录持续异常且无法通过重试或匹配存档恢复时，双方更新至本版，打开「存档 → 交割记录 → 重建交割关系」，选择队友并发送请求。收到请求的人可以拒绝、稍后处理或同意并再次确认。双方保存成功后恢复核对，其他玩家无需参加。
- If retrying or loading matching saves cannot resolve a transfer error, update both players to this version. Under Saves, open the transfer log, choose Rebuild transfers, select the teammate and send the request. The recipient may decline, defer or confirm twice. Both players must save successfully. Other players need not participate.
- **重建前请各自留档。** 双方保留当前殖民地、人员、载具及库存。旧记录归档，未抵达的人员、载具或物资停止自动续传，不会退款。如果要找回这些内容，请先尝试读取匹配的历史安全档。
- **Keep a save on each side before confirming.** Both players keep their current colonies, crew, vehicles and inventories. Old records are archived. Undelivered crew, vehicles and items will no longer be resent or refunded. Load matching historical safe saves first if you need them back.
- 修正订阅、改派及火箭舱室交割还原替换蓝图时的创建顺序，避免施工对象占用原有管道的图层。沿用联机协议 74。
- Replacement plans now use the correct layer from the start when restoring subscribed worlds, reassigned colonies or rocket interiors. The original pipe stays registered. Network protocol 74 is unchanged.
