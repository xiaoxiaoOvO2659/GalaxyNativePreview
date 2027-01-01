Galaxy Together V0.3.143 · 流星雨与星图事件同步修复 / Meteor shower and starmap sync fixes

中文

- 修复房主尚未探索目标星球时，释气海牛流星雨等事件生成时可能报空引用的问题。按真实星球位置核对目标，保留星图迷雾和火箭导航规则。
- 每条未就绪的航迹独立重试，其他流星雨继续同步。修复重新寻路时读取空缓存的问题。灾星初始化也会检查目标和路径。
- 读档后重新检查已有航迹，恢复缺失的路径，保留原有事件编号。无需重新开局。
- 在低内存双客户端测试中，模拟单条航迹异常期间仍能订阅设施并完成物资交割。断线重连、重新读档后，两端三条航迹的编号一致。
- 联机协议保持 74。建议所有玩家更新后完全退出并重启游戏。

English

- Fixed a null reference when Gassy Mooteors or other showers spawned before the host had explored the target asteroid. The mod checks the actual asteroid location and preserves fog of war and rocket navigation rules.
- Pending routes retry independently while other showers continue to sync. Fixed a second error when recalculating a route with an empty cache. Demolior also checks its target and path during setup.
- Loading a save now checks existing routes and restores missing paths while keeping event IDs. Existing colonies can continue.
- In a low-memory two-client test, facility subscriptions and cargo transfers worked while one route was unavailable. Both clients retained the same three event IDs after reconnecting and reloading.
- Multiplayer protocol remains at 74. All players should fully exit and restart the game after updating.
