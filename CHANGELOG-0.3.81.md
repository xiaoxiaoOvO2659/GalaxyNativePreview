Galaxy Together V0.3.81

联机温度异常自动修正
• 修复同步数据中的无效温度可能进入原版建筑热交换的问题。覆盖建筑、物品与库存、管道、火箭和地形温度。
• 遇到异常值时优先沿用可用的原温度，否则采用材料或建筑默认值，必要时使用 293.15 K。正常温度和真空格零温度保留。
• 自动修正仅限频写入日志，无需确认，不因温度异常断开联机。协议仍为 74，交割存档保护不变。建议所有玩家一起更新。
• 隔离双客户端测试中未再向建筑热交换传入异常温度。尚未复现玩家报告的完整报错，其他原因仍有可能。

Automatic recovery for invalid temperatures
• Fixed a path that could pass invalid synchronized temperatures to the game's building heat exchange system. Covers buildings, items, inventories, pipes, rockets and terrain.
• Keeps the previous valid temperature when available, then tries material or building defaults, with 293.15 K as a last resort. Valid temperatures and zero-temperature vacuum cells are preserved.
• Recovery writes rate-limited log entries without prompting or disconnecting players. Protocol 74 and transfer checkpoint safeguards are unchanged. Please update all players together.
• No invalid temperatures reached building heat exchange in our isolated two-client test. We have not reproduced the exact reported error, so other causes remain possible.
