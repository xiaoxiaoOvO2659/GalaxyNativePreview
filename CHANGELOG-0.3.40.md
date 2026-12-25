Galaxy Together V0.3.40 · 含 V0.3.39 / Includes V0.3.39

中文

V0.3.40 · 物品材质与订阅稳定性
- 修复金属移动电源等制品使用实际原料时误报“物品与材质不匹配”的问题。订阅、库存和交割按实际固体材质还原，已有副本也会更新。保留质量、温度、病菌和适用的物品状态，电池同步电量、耐久、上次用电间隔及适用的剩余寿命。
- 地面物品、容器、运输轨道、管道内容、工单显示和缓存采样遇到单件异常时尽量跳过该项。记录日志，界面提示去重，间隔至少 30 秒。实时场景无法解码时重新请求受影响星球。
- 只读跳过不会替代实际交割确认。原料、文物、组件、数量、归属和存档写入仍需校验，无法安全还原的货物不会被当成已收到。
- 本机双客户端验证了仿生开局、原版工作台制作铁矿电池、订阅异常隔离、跨星交割及读档重连。未穷举第三方物品，尚未跨电脑验证 Steam。

V0.3.39 · 在线协作与连接恢复
- 房主可与当前在线玩家共同保存，记录本次参与名单。恢复时使用相同在线阵容，缺席玩家的相关交割记录必须一致。旧共同档保留全员规则，个人档不强制转换。
- 星球改派由房主发起，房主、原所有者和接收者参加并暂停。完成后读取新档、重建房间并重连。其他玩家重连时补齐非本人星球的归属映射，不直接覆盖自己经营的星球。增员和火箭改派仍按原有规则。
- Steam 在请求间切换新版 P2P、旧版 P2P 和大厅备用通道，后台探测更优路径。房主离线时好友可尝试旧版 P2P，仍共享原大厅时也可使用大厅通道。忽略重复响应，失败请求可重试，不保证在途分片原位续传。
- 改进连接诊断、共同保存、恢复与改派的中英文提示。隔离异常建筑和远端人物显示，单星订阅失败时请求完整刷新。交割提交前异常优先暂停相关收发通道，写入中断仍走恢复流程。
- 新增 GalaxyContent.Register<T> 接口，扩展模组可按稳定标识和版本注册组件采集、校验与还原逻辑。缺失内容可跳过只读显示，实际交割仍检查接收能力。审查特殊剧情、奖励、生物和扩展世界边界，未承诺兼容全部扩展。

English

V0.3.40 · Crafted materials and reliable subscriptions
- Fix false material mismatches for metal power banks and other crafted items. Views, storage and transfers now use the actual solid material, including when refreshing existing replicas. Preserve mass, temperature, germs and supported state. Batteries carry charge, health, time since last draw and remaining lifetime where applicable.
- Skip faulty display entries where possible across loose items, storage, rails, pipes, order displays and cached sampling. Log details and deduplicate warnings, with at least 30 seconds between on-screen alerts. Request a fresh view of the affected world if a live scene cannot be decoded.
- Skipping a visual never confirms a delivery. Raw materials, artifacts, components, quantities, ownership and durable saves remain checked. Unrestorable cargo is not acknowledged as received.
- Two local clients tested bionic starts, native iron ore battery crafting, fault isolation, delivery and save/rejoin. Third-party content coverage is partial. Cross-PC Steam testing is pending.

V0.3.39 · Online cooperation and connection recovery
- Hosts can save with the currently online players. Restore with the same roster and unchanged transfer records for absent players. Older group saves still require everyone. No forced personal save conversion.
- World reassignment requires the host, sender and recipient to pause. Load the new saves and recreate the room afterwards. Rejoining players can refresh ownership mappings for other worlds without overwriting their own. Enrollment and rocket reassignment rules are unchanged.
- Steam can switch between modern P2P, legacy P2P and Lobby messages between requests, probing for better routes in the background. Without the host, peers can use legacy P2P or the shared Lobby if still available. Duplicate replies are ignored. Requests can retry, but in-flight fragments may need resending.
- Improved diagnostics and bilingual save, recovery and reassignment prompts. Isolate faulty building and remote Duplicant visuals and request a full refresh for a failed world. Pre-commit errors pause the affected transfer link where possible. Interrupted writes still require recovery.
- GalaxyContent.Register<T> lets mods register versioned component capture, validation and restore handlers. Unsupported visuals can be omitted. Real transfers still check recipient support. Reviewed story, reward, creature and custom world boundaries. Compatibility varies by mod.

眼冒金星 / Spaced Out! · 766861 · 协议 / Protocol 74
请所有玩家一同更新并重启游戏，工坊版和本地版只启用一份。更新前请备份存档。
Update and restart on all clients. Enable only one copy, Workshop or Local. Back up saves before updating.