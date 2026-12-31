Galaxy Together V0.3.136 · 只读订阅与管网隔离 / Read-only previews and network isolation

中文

V0.3.135
- 完整订阅与实时更新中的气管、液管、运输轨道、电线及自动化线路改为只读显示。反复刷新不再为这些线路创建或拆除真实管网，也不写入管内库存。保留旧档已有实体。
- 复用游戏管线动画，按订阅数据显示连接方向、覆盖视图和管内物资。遇到异常连接仅隔离相关显示，按星球合并提示，联机继续。
- 修复协作者用原版剪刀框选只读线路时的范围和筛选问题。授权操作仍由星球主人执行，剪断后主动同步受影响格子的连接变化，避免误剪同格其他线路。

V0.3.136
- 管线改用原版连接显示组件，管内物资改用游戏自身的渲染器。按订阅快照显示内容物和质量，支持悬停查看名称、质量、温度及植物状态。
- 普通建筑、物品、动植物和旧双人模式的散落物改用只读动画组件，避免订阅对象注册到建筑换热、管网和实际模拟。调整火箭平台预览，保留正式交割、改派和舱内恢复流程。
- 保存最近的完整对象快照，读档后可在首次刷新前恢复显示，离线改派也可使用。切换星球、改派、增员及离房时清理相应显示或缓存。
- 修复地砖和装饰边逐格断开的问题。梯子、消防滑杆、背景墙、种植设施及装备柜等可拼接建筑随邻居变化更新端盖。关闭管网显示后仍可查看普通建筑的悬停信息。
- 联机协议仍为 74。建议所有玩家一起更新并重启游戏。旧档中已有的实体不会自动清除。

English

V0.3.135
- Full subscriptions and live updates now display gas and liquid pipes, conveyor rails, power wires and automation lines without creating or removing real networks or writing to their inventories. Existing objects in older saves are preserved.
- Native animations show connections, overlays and contents from snapshots. Invalid connections are isolated to the affected preview. Warnings are grouped by asteroid and multiplayer stays online.
- Fixed selection bounds and layer filtering for the native Disconnect tool on subscribed worlds. The owner applies authorized cuts and sends changed connections promptly, leaving overlapping lines on other layers intact.

V0.3.136
- Switched pipe connections and contents to native game visualizers. Contents follow subscription snapshots. Hover details include names, mass, temperature and plant status where available.
- Buildings, items, plants, critters and loose resources in legacy two-player previews now use display components without registering new simulation, heat exchange or utility objects. Updated rocket platform previews while keeping actual transfers, reassignment and cabin restoration separate.
- Saves retain the latest complete object snapshot for display before the first refresh and for offline reassignment. Relevant views or caches are cleared on world changes, reassignment, enrollment and room exit.
- Fixed disconnected tile faces and decorative edges. Ladders, fire poles, background walls, farming facilities, suit docks and other tileable buildings update their end caps when neighbors change. Building hover information remains available with network previews off.
- Protocol 74 is unchanged. Please update and restart the game together. Existing physical objects in older saves are not automatically removed.
