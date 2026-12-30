Galaxy Together V0.3.127 · 新星球占领与流星雨修复 / Planet claims and meteor showers

中文

V0.3.127
• 修复占领新星球后，副机在星图目的地尚未就绪时生成流星雨导致的空引用。已复现氧石流星雨报错。副机会等待本地航线可用后再显示，不改变星球所有者的实际事件。
• 只读订阅跳过缺失或未启用的 DLC 内容、无法独立显示的树枝及不完整的反应堆记录。新增首次订阅和航线诊断，保留交割凭据与存档确认。

V0.3.126
• 选星、选人、增员和首次存档下载增加重试。分片中断后重试当前片，保护已有进度。房主保留初始席位副本，连续 180 秒无下载进展且副本核验成功后可继续。
• 共同存档、改派与恢复匹配可重试原请求，避免漏收通知后一直等待。

V0.3.125
• 接收方可在「更多 → 已搁置货物」中二次确认紧急拆船。先尝试整船恢复。拆船会永久放弃船体、内部建筑和环境，不返还建材。
• 优先安置乘员和可恢复库存，未知物品继续暂存。没有安全落脚点时保留原单。请勿重复发送，诊断包请勿公开。

V0.3.124
• 逐颗处理争议星球，清退前建立恢复点，失败时尝试回到本地完整存档。只读画面按星球重试，更新期间允许重连。
• 改进火箭清理等待、异常原因、重新检查、重试及诊断导出。删除火箭提醒仍保留整船。

建议所有玩家更新并重启游戏，在联机面板确认 V0.3.127。协议 74。

English

V0.3.127
• Fixed a guest-side null reference when a meteor shower arrives before a newly claimed asteroid is ready on the local star map. Reproduced with an Oxylite shower. The guest retries the visual track when a route becomes available. The owner's event continues.
• Read-only views skip unavailable DLC content, detached branches and incomplete reactor entries. Added first-sync and route diagnostics. Transfer receipts and save confirmations remain in place.

V0.3.126
• Retry planet selection, crew selection, late joins and interrupted initial downloads without overwriting existing progress. Hosts retain initial seat copies and may proceed after 180 seconds without download progress if the copies are verified.
• Retry group saves, reassignment and recovery matching after brief interruptions. A missed completion notice no longer causes an indefinite wait.

V0.3.125
• Receivers can confirm emergency salvage under More → Held Cargo. Try restoring the rocket first. Salvage permanently sacrifices the hull, interior structures and atmosphere without refunding construction materials.
• Rescue crew and recoverable inventory first. Keep unknown items in storage and retain the original shipment if no safe landing spot exists. Do not resend. Keep diagnostic packages private.

V0.3.124
• Resolve disputed planets individually. Save a recovery point before relinquishing a colony and attempt a local reload on failure. Retry previews per planet and allow reconnection during read-only updates.
• Improved rocket cleanup timeouts, failure explanations, rechecks, retries and diagnostics. Dismissing a rocket warning keeps the ship.

Update and restart on all clients. Check for V0.3.127 in the multiplayer panel. Protocol 74.
