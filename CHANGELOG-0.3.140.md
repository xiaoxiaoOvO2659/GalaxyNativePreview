Galaxy Together V0.3.140 · 交割与重连 / Transfers and reconnection

中文

V0.3.138 · 星图火箭交割
- 星图底部新增交割卡片，显示航向、收发席位、当前归属、交割短编号、等待或异常原因和签收状态。点击可切换多笔交割，读档后根据当前记录和在轨火箭恢复显示。较早的记录可在交割历史中查看。
- 发送端显示本轮已准备发送的分片数，接收端按实际收到的不同分片计数。接收方保存并返回凭据后才显示已签收。修复第五席及以后玩家的交割记录在写入或读档时缺失的问题。

V0.3.139 · 只读星球显示
- 修复队友星球已完工地砖和农用砖上残留水和岩石的现象，切换星球、重新订阅和载入旧缓存时也会校正。仅处理会替换格内物质的已完工地基，保留蓝图和可透液建筑的正常显示。沿用原版渲染，保持换热和管网隔离。

V0.3.140 · 联机与交割保存
- 交割记录写盘时可按原席位重连，房主可接回原玩家。优化好友直连、返回房主房间及单个连接异常时的重试。进房后可核对记录，必要时双方再协商重建交割关系。
- 写入失败时保留原货物和交割编号，自动重试。仅在保存成功后确认交割。等待写入或重试中的记录不会被重建操作覆盖。
- 细分重连等待原因，提示增员读档、存档恢复、星球改派、实体还原或星球导入进度。交割核对和重建界面会说明写入状态，失败时显示交割短编号。
- 建议所有玩家一起更新并重启游戏，确认联机面板显示 V0.3.140。协议仍为 74。

English

V0.3.138 · Rocket handoffs on the starmap
- A card at the bottom of the starmap shows the route, sending and receiving seats, current custody, short transfer ID, delays, errors and receipt status. Click to cycle through transfers. After loading, the card uses current records and rockets in orbit. Earlier entries remain in transfer history.
- The sender counts parts prepared in the current round. The receiver counts distinct parts received. Delivery is confirmed only after the receiver saves and returns a receipt. Fixed missing transfer log entries for seats five and above when recording or reloading them.

V0.3.139 · Read-only planet views
- Fixed stale water and rock showing through completed tiles and farm tiles on teammates’ planets, including after switching worlds, refreshing subscriptions or loading old cached views. Only completed foundations that displace matter are corrected. Blueprints and permeable structures keep their normal appearance. Native rendering and isolation from heat exchange and conduit simulation remain in place.

V0.3.140 · Reconnecting during transfer saves
- Rejoin your original seat while transfer records are being written. Hosts can accept returning players during a write. Improved retries for direct peer connections, returning to the host and individual link failures. Review records after rejoining and agree on a rebuild with your teammate if needed.
- Failed writes keep the original cargo and transfer ID for automatic retry. Confirmation still requires a successful save. Rebuilding cannot overwrite a pending write or retry.
- Reconnection messages distinguish new seat loading, save recovery, planet reassignment, entity restoration and world imports. Transfer review and rebuild screens explain write status and show the short transfer ID on failure.
- All players should update together, restart the game and confirm V0.3.140 on the multiplayer panel. Protocol 74 is unchanged.