# Galaxy Together V0.3.53 · 读档自动联机 / Auto-connect on load

请所有玩家更新后重启游戏，分别载入自己在同一局中的存档。已有配对记录的玩家通常不再需要点击重连、发送邀请或交换房号。首次共同开局流程不变。
Update and restart the game on every PC. Each player loads their own save from the same game. With a valid local pairing, no button, invitation or room number is normally needed. Initial setup is unchanged.

## V0.3.53 · 自动连接与离线游玩 / Automatic connection and offline play

- 多人档完成席位核对后约 3 秒，沿用上次的 Steam 或 TCP 连接。房主自动开房，副机自动查找房主。等待期间可继续本地经营，临时网络故障会自动重试。TCP 沿用原地址和席位码。
- 等待连接时可在「存档」或房间页选择「离线游玩」。已连接时可关闭或离开房间并离线游玩。本机按存档和席位记住选择，重新读档仍然有效，不影响其他存档。正常退出游戏不关闭自动连接。
- 「存档」保留「一键重连」，可跳过等待并恢复自动连接。新增中英文状态提示，改善 Steam 发布房间信息失败后的重试。缺少、损坏或不匹配的配对记录会提示手动配对。换电脑后如无本地记录，请先重新配对一次。
- About three seconds after the seat check, the host opens a room and guests reconnect using the previous Steam or TCP connection. Local play continues while waiting. Temporary network failures are retried. TCP reuses the saved address and seat code.
- Choose Play offline in Saves or the room panel while waiting, or close or leave an active room to play offline. This choice persists on this PC for this save and seat only. Quitting normally leaves automatic connection enabled.
- Reconnect in Saves skips the wait and re-enables automatic connection. Added Chinese and English status messages and improved retries after Steam room announcements fail. Pair manually if the record is missing, invalid or mismatched, including after moving to another PC without the local record.

## V0.3.52 · Steam 一键重连 / Steam lobby rediscovery

- 修复房主退出后重建房间，好友仍尝试连接旧房号的问题。续玩房间允许 Steam 好友加入。房主发布新房号及配对标识，副机按当前存档查找，加入后复核房主、房间和存档标识。离房时清理发布信息。
- 沿用旧配对记录，无需转换存档。首次成功配对后在本机记住房主身份。多个好友同时主持同一存档时，请接受指定房主的邀请。Steam 好友状态暂不可用时会尝试原房间。保留手动邀请、房号加入、TCP 和好友直连。
- Fixed guests retrying an expired room number after the host reopened the game. Recreated Steam rooms allow friends to join. The host advertises a new lobby ID and pairing tag. Guests search by save and verify the host, lobby and tag on entry. The announcement is cleared on exit.
- Existing pairing records work without save conversion. The host identity is remembered locally after pairing. If several friends host the same save, accept the intended host’s invitation. If Steam friend presence is unavailable, the previous room is tried. Manual invites, room numbers, TCP and direct peer connections remain available.

## 验证范围 / Verification
本机 TCP 双客户端验证了自动联机、离线、手动重连、保存和退出。Steam 单账号验证了房主读档自动建房及发布。副机查找使用模拟好友数据，尚未完成跨电脑双 Steam 账号验证。
Two local TCP clients verified auto-connect, offline play, manual reconnection, saving and exit. One Steam account verified automatic hosting and announcement. Guest discovery used simulated friend data. A two-PC, two-account Steam test remains pending.
