## V0.3.51 · 氧气、食物与复制人提醒 / Oxygen, food and duplicant alerts

- 个人诊断按星球归属隔离，包括食物、呼吸、压力、农业、温度和电力。查看好友星球时，电路及自动化过载按故障线缆所在星球判断。保留陨石诊断、公共事件、大型撞击体间歇泉和时空裂口开启器就绪提醒。
- 氧气日报从本次加载起排除好友的产氧和呼吸记录，历史汇总不变。制氧设施检查和点击定位、食物生产、厕所、消毒和医疗检查忽略好友设施。查看好友星球时，食物和冷藏检查回到本方有复制人的星球。

- Personal diagnostics follow world ownership, including food, breathing, stress, farming, temperature and power. Power and automation overloads follow the affected wire. Meteor diagnostics, shared events, impact geyser eruptions and temporal tear opener readiness remain visible.
- New oxygen report entries exclude teammates’ production and breathing. Past totals stay intact. Oxygen generator checks and navigation, food production, sanitation and medical checks ignore peer facilities. While viewing a peer world, food and refrigeration checks use a local world with duplicants.

## V0.3.50 · 星球通知隔离 / World-specific notifications

- 建筑缺料等提醒在原版合并同名通知前按归属筛选。切星和断线不改变提醒归属，改派后重新核对仍有效的通知。保留建筑状态图标、联机提示、公共消息及无法定位来源的汇总提醒。
- Alerts such as missing building materials are filtered before identical titles are grouped. Changing the camera or going offline keeps ownership intact. Active alerts are checked again after reassignment. Building status icons, multiplayer prompts, shared messages and summaries without a known world remain visible.

## V0.3.49 · 部分在线改派与交割恢复 / Reassignment and transfer recovery

- 改派星球或在轨火箭只需房主及交接双方在线并暂停。其他玩家可离线或继续经营。接收火箭仍需空闲平台。改派前后存档按参与者核对，完成后留在原房间刷新订阅和重连记录。短暂归属版本差异提示等待核对。
- 星球的暂存、搁置货物随归属迁移，保留原始属性数据、来源、编号和状态。在「更多」中可重试单笔、继续自动还原、搁置或删除。继续和删除均需二次确认。删除只丢弃所选货物，保留人员及载具。处理后请保存。
- 单笔交割恢复失败时独立重试。若崩溃前交割档已写完但尚未确认，重新读取原存档会检查匹配的本地恢复档，重连后沿用原编号续传。手动选择历史档优先。临时记录不能单独生成实体或确认交割。若磁盘持续写入失败，请保留存档和 GalaxyFreight 目录，先解决存储问题。

- Only the host, sender and recipient need to be online and paused to reassign a world or orbiting rocket. Others can keep playing or stay offline. A spare landing pad is still required. Checkpoints follow the participants. Subscriptions and reconnect records refresh in the same room. A brief ownership mismatch shows a wait notice.
- Deferred and held cargo moves with its world, preserving raw attributes, origin, ticket and status. Under More, Retry handles one shipment, Continue enables automatic restoration, Hold keeps it queued and Delete discards only the selected cargo. Continue and Delete require confirmation. Crew and vehicles are retained. Save after changes.
- Failed repairs retry independently. If a crash interrupted confirmation after a transfer save completed, reopening the original save checks for a matching local checkpoint. Reconnect to resume with the original ticket. Explicit history selections take precedence. A temporary record alone cannot create objects or acknowledge delivery. If writes keep failing, keep the saves and GalaxyFreight folder and resolve the storage issue first.

请全员更新至 V0.3.51 并重启游戏，尤其在改派含暂存物品的星球前。
All players should update to V0.3.51 and restart the game, especially before moving a world with held cargo.