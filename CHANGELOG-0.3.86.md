Galaxy Together V0.3.86

中文更新说明

V0.3.82 · 只读订阅异常隔离
• 建筑耐久、工单进度、连接、库存布局、火箭预览、复制人动画和动植物状态分别处理。单个字段异常时尽量保留其余显示。
• 病菌数据异常时优先沿用适用的只读副本值，无可用值时清零。只读修正不影响所有者的模拟。实际交割不会推算缺失的质量、技能或身份，无法解析的货物仍交由玩家处理。

V0.3.83 · 减少交割存档卡顿
• 在一次交割存档内复用组件类型的序列化标记和编码后的名称，减少主线程重复工作。对象仍按原版顺序逐个保存，不复用对象数据。

V0.3.84 · 加快存档字段读取
• 复用高频原版字段的读取方法，每次保存都读取当前值。扩展模组字段和不支持加速的字段继续使用原版读取方式。后台压缩、写盘及确认顺序保持不变。

V0.3.85 · 双向物质传送器共用存档
• 同一对玩家收货时，已就绪的回程货物可共用本次存档和备份。双向交割各自编号、独立确认，写盘成功后才发送确认。修复意外退出后返程编号变化及过早发送小批货物导致额外写盘的问题。
• 收货不等凑单。合并后 12 秒内，未满载的普通拉取从上次发出起最多等 5 秒，原有更短时限优先。单向运输沿用原流程。人员、载具、不同玩家及待裁决货物不合并。

V0.3.86 · 交割恢复与连接稳定性
• 交割备份和独立存档恢复先写入同目录短文件名临时副本，落盘并校验后再替换目标。重试可修复未带凭据的截短副本，保留已有凭据的冲突存档。避免临时路径过长导致写入失败。
• TCP 握手期间对方提前退出时，房间继续接受后续连接。

联机协议仍为 74。建议所有玩家一起更新，重启游戏后核对联机面板版本。

English release notes

V0.3.82 · Read-only subscription recovery
• Building condition, job progress, connections, inventory layouts, rocket previews, Duplicant animations, plants and critters now recover field by field where possible. Other fields stay visible.
• Invalid germ data falls back to a usable local preview value or zero. Preview repairs leave the owner's simulation untouched. Transfers never invent missing mass, skills or identities. Players retain control over unresolved cargo.

V0.3.83 · Fewer stalls during transfer saves
• Reusing component flags and encoded names within each save reduces main-thread work. Objects are still saved individually in vanilla order with fresh data.

V0.3.84 · Faster field access
• Cached vanilla field accessors always read live values. Mod fields and unsupported fields keep the original read path. Background compression, disk writes and acknowledgement order are unchanged.

V0.3.85 · Shared checkpoints for two-way material teleporters
• Ready return cargo for the same pair can share the incoming save and backup. Each direction keeps its own ID and acknowledgement, sent only after a durable write. Fixed return IDs changing after an interruption and small early shipments causing extra writes.
• Incoming shipments never wait for a batch. For 12 seconds after a shared save, a partial pull may wait up to 5 seconds from the previous dispatch. Earlier deadlines still apply. One-way transfers are unchanged. Crew, vehicles, other player pairs and disputed cargo stay separate.

V0.3.86 · Transfer recovery and connection stability
• Transfer backups and independent save recovery use short temporary filenames beside the target. Copies are flushed and verified first. Retries can repair truncated unsealed copies while preserving conflicting sealed saves. Shorter paths prevent failures in deeply nested folders.
• TCP rooms keep accepting connections when a peer leaves during setup.

Protocol 74. Update together, restart and check the multiplayer panel.
