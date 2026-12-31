Galaxy Together V0.3.137 · 火箭交割与存档恢复 / Rocket handoffs and save recovery

中文

- 火箭交割现在按原交割编号收集分片。乱序、重复或只读预览异常时保留已收到的有效分片，收齐后仍需核对整船数据并保存到站记录。
- 修复舱内动植物交割时遗漏材质编号的问题。旧交割缺少材质时沿用该物种的材质。读取旧联机存档时，尝试用本地物种定义恢复材质编号为 0 的生物，避免触发换热报错。
- 手动及自动保存后，模组在后台核对历史副本的正文和本次存档编号。写入未完成时自动重试，避免将只有文件头的副本标为可恢复。已经截断的文件无法补齐，请保留完整存档。
- 协议仍为 74。建议所有玩家一起更新并重启游戏。如果火箭已离站但尚未签收，请保留双方最新完整存档并重连，等待原交割续传，无需重复发射。

English

- Rocket handoffs now collect fragments under the original transfer ID. Reordered or duplicate fragments and preview errors no longer discard valid parts already received. The full payload is still checked and the arrival saved before acknowledgement.
- Fixed missing material IDs for plants and critters aboard rockets. Legacy transfers retain the species material when the ID is missing. When loading older multiplayer saves, the mod attempts to restore zero material IDs from local species definitions to prevent heat exchange errors.
- After manual saves and autosaves, the mod checks the history copy’s contents and save ID in the background. It retries unfinished writes so a header alone cannot be marked as a recovery point. Existing truncated files cannot be reconstructed. Keep your complete saves.
- Protocol 74 is unchanged. Please update and restart the game together. If a rocket departed without a receipt, keep both players’ latest complete saves and reconnect to resume the original transfer. Do not launch it again.
