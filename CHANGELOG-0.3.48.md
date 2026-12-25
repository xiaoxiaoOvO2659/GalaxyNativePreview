## V0.3.48 · 订阅性能、模组兼容与回档 / Subscriptions, mods and save history
自动订阅优先当前星球，后台轮换更新。合并同区域事件，复用同帧采集，减少增量计算和复制。保留手动设置与立即刷新。扩展模组可注册旧格式读取器，内容就绪后重试。历史档按类别分页，显示周期、人数、时间和大小，读取前再次核验。归属和分支一致时可选交割前的个人历史档。
Automatic updates favor the viewed world and rotate background worlds. Nearby events are batched, same-frame captures shared and delta processing streamlined. Manual settings and Refresh Now remain available. Mods can register older format readers and signal when content is ready. Filter and page through saves by cycle, crew, time and size. Files are rechecked on load. Personal saves can predate a delivery within the same ownership and branch.

## V0.3.47 · 观众与写入恢复 / Spectators and save retries
续玩时身份或星球列表核对失败可先旁观。房主可批准领取分档时预留的空席位，已占用席位保持原样。交割写入失败保留待处理数据，可重试，保存成功后才确认。
Players with mismatched credentials or world lists can spectate. Hosts can approve an unused seat reserved when splitting a save. Occupied seats stay intact. Failed writes retain staged transfers for retry. Receipts follow successful saves.

## V0.3.46 · 统一异常处理 / Consistent review options
连接、初始化与交割提醒提供重试、继续、搁置和删除，按提示说明处理范围。无法识别的数据片段单独留存，清除提醒不会删除人员和载具。自动化信号拥堵时保留待发数据。
Connection, startup and transfer warnings offer Retry, Continue, Hold and Delete with scope shown. Unrecognized fragments are stored separately. Clearing a warning preserves crew and vehicles. Automation messages stay queued under pressure.

## V0.3.45 · 局部故障恢复 / Targeted recovery
隔离单条连接的消息读写异常。收到损坏的增量或截断的订阅数据时，重新请求受影响的星球。无法核实的交割不发成功确认。
Isolate message errors per link. Damaged deltas or truncated updates trigger a fresh request for the affected world. Unverified transfers remain unacknowledged.

## V0.3.44 · 保留扩展物品 / Keep custom cargo
缺少物品定义或检测到其他联机模组时给出提示。对可识别的货物交割，选择继续可将暂时无法解析的物品原始数据随接收方存档保存。补齐模组后可读档重试或在“更多”中重试。删除会丢弃整笔纯货物。
Missing definitions and other multiplayer mods trigger warnings. For recognized shipments, Continue saves undecodable items in the recipient’s save with their original data. After installing the mod, retry on load or under More. Delete discards the entire cargo-only shipment.

## V0.3.43 · 二次确认与记忆规则 / Confirmation and remembered choices
纯货物可按异常组处理。继续和删除均需二次确认，可选择对同一玩家的同类异常沿用决定。默认不记忆，可在“更多”中清除。
Review cargo by error group. Continue and Delete require confirmation. Optionally remember matching decisions per player. Rules are off by default and can be cleared under More.

## V0.3.42 · 交割提醒 / Transfer warnings
交割核对异常时可搁置或重试，并可从提示进入诊断和存档管理。
Hold or retry a flagged transfer and open diagnostics or save management from the warning.

## V0.3.41 · 只读订阅隔离 / Read-only view isolation
分别处理建筑、复制人动作、舱室、航线与聊天异常。解码失败或缺少基准数据时重新请求，避免单项显示错误中断联机。
Building, animation, cabin, route and chat errors are handled separately. Failed decoding or missing baselines trigger a fresh request to keep the session running.

请所有玩家更新至 V0.3.48，启用《眼冒金星！》，避免同时启用本地版和工坊版。
All players should update to V0.3.48, enable Spaced Out! and use only one copy of Galaxy Together.