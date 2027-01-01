# Galaxy Together · 0.3.145 实验版 / Experimental

## V0.3.145 建筑动画去重 / Building preview deduplication

查看队友星球时，按占用范围和图层合并重复的建筑或蓝图显示。管线预览会暂时隐藏重叠的旧动画。保留正常替换蓝图。修正偶数格建筑的半格偏移，隐藏旧建筑关联仪表和仪表占位符。

Duplicate building and blueprint previews are filtered by footprint and layer. Network previews temporarily hide overlapping legacy animations. Replacement plans stay visible alongside completed buildings. Corrected half-cell offsets on even-width buildings and hid legacy linked meters and meter placeholders.

## V0.3.144 只读建筑去重 / Read-only building display

查看队友星球时，同一位置的旧建筑与订阅快照只显示一次。切回后恢复旧建筑显示，保留建筑与库存。

Show a single building when a cached preview matches an existing building in an older save. Restore the original visual when leaving the view. Buildings and inventories remain intact.

## V0.3.143 星图事件与流星雨 / Starmap events and meteor showers

修复房主尚未探索目标星球时，释气海牛等流星雨可能在生成时发生空引用的问题。单条航迹尚未就绪时独立重试，其他流星雨继续同步。灾星初始化也会核对目标与路径。保留星图探索、火箭航行和交割规则。

Fixed a spawn error affecting Gassy Mooteors and other showers when the host had not explored the destination asteroid. Pending routes retry independently while other showers sync. Demolior also checks the target and route during setup. Exploration, rocket navigation and cargo rules are unchanged.

## V0.3.142 传送器暂存库存 / Receiver inventory

选中自己星球的供给传送器输出端，打开「传送器暂存库存」查看各通道的物品、重量和出料状态。交割记录区分已到站、已输出和已手动释放。确认释放会将当前通道所有页的物资放到地面，气液保留在容器内。库存变化后需要重新确认。

Select a supply teleporter output on your planet and open Receiver inventory to inspect items, mass and outlet status. The transfer log distinguishes arrival, output and manual release. Confirm to drop all pages of the selected channel at the receiver. Fluids stay bottled. If contents change, confirm again.

## V0.3.141 星球通知隔离 / Planet notification isolation

在通知入队前识别来源，避免队友星球的植物凋亡等提示在暂停时积压。队友星球的自动化警报器不会暂停本地游戏或移动镜头。保留本地同名提示和公共事件。

Check the source before queuing notifications to prevent alerts such as plant deaths on other players’ planets from accumulating while paused. Remote logic alarms no longer pause your game or move your camera. Local alerts with matching titles and shared events remain visible.

## V0.3.140 传送器交割与重连 / Teleporter transfers and reconnects

交割写盘期间可按原席位重连。写入失败时保留该笔货物和编号，自动重试，写入成功后才确认。进房后可核对交割记录。重连等待提示会说明具体原因。

Reconnect to your seat while transfer records are being saved. Failed writes retain the original cargo and ID and retry automatically. Receipts still require a successful write. Review transfers in the room and see specific reasons for reconnect delays.

## V0.3.139 只读星球图层 / Read-only planet layers

修复查看队友星球时，已完工地砖和农用砖上仍显示旧液体或岩石的问题。切回星球和载入旧订阅画面时同样校正。继续使用原版渲染，不为预览创建实体地基或管网。

Fixed stale liquids and rock showing through finished tiles and farm tiles on a teammate’s planet, including after switching worlds or loading a cached view. Previews still use the native renderer without registering physical foundations or conduit networks.

## V0.3.138 星图交割动态 / Rocket transfers on the starmap

星图下方显示火箭航向、发送和接收席位、交割编号、等待原因及签收结果。多笔时点击切换。发送端显示本轮分片发送进度，接收端显示收到的不同分片数。只有接收方保存并返回凭据后，发送端才显示已签收。交割记录支持第五席及以后的玩家。

The starmap shows the route, seats, transfer ID, waiting reason and receipt. Click to cycle through multiple transfers. Outbound progress tracks parts prepared for transmission. Inbound counts reflect distinct parts received. A receipt confirms the receiver saved the transfer. The log now includes seats five and above.

## V0.3.137 存档副本校验 / Save copy verification

保留舱内动植物材质，兼容旧交割与已保存的零材质生物。火箭交割支持跨轮次收齐乱序和重复分片，按原编号验收。原版保存后在后台核对存档正文和本次历史编号。后台写入未完成会重试，避免将只有文件头的副本标为可恢复。

Preserve cabin organism materials and recover legacy zero-element creatures on load. Rocket handoffs now assemble reordered and repeated fragments across retries under the original transfer ID. Native save copies now wait for the save body and matching history ID. Background writes are retried so a header alone cannot become a recovery point.

## V0.3.136 原版只读显示 / Native subscription rendering

- 修复只读地砖、装饰边及可拼接建筑的连接显示。
- Restore connected tiles, decorative edges and end caps on tileable buildings in read-only previews.

- 使用原版管线动画、管内物资渲染和地砖连接显示。订阅建筑、管线、物品、动植物仅创建显示组件，不注册到真实管网或建筑换热。管内物资按订阅快照更新。读档后可以恢复最近的完整对象快照。
- Read-only previews use native pipe animations, contents renderers and tile edges. Buildings, lines, items, plants and critters use display components without registering with real utility networks or building heat exchange. Contents update on subscription snapshots. The latest complete object snapshot can be restored on load.

## V0.3.135 只读管网 / Read-only networks

- 气管、液管、运输轨道等只读管线使用游戏动画显示。完整订阅与实时变化不再建立对应的模拟管网。异常提示按星球合并。
- Gas pipes, liquid pipes, rails and other read-only lines use game animations. Full previews and live changes no longer create simulation networks for those lines. Warnings are grouped by world.

## V0.3.134 传送器只读显示 / Teleporter previews

- 在订阅页选择配对的队友星球可查看实时端口状态。暂停订阅仍可运输。仅订阅管线与设施时，已探索的传送器不再依赖本地地形可见性。
- Select a paired teammate world to see live port status even with previews paused. Discovered teleporters can be shown with the network layer alone. Transport remains independent of previews.

## V0.3.133 传送器配对 / Teleporter pairing

- 修复双人旧档中本机只扫描到己方输入端时卡在 1/2 的问题。诊断报告增加配对、端口和交割状态。
- Fixed 1/2 stalls when a two-player save sees only its own sender. Diagnostics now include pairing, port and transfer state.

## V0.3.132 共有 DLC / Shared DLC

- 全员更新并启用眼冒金星。新开局按就绪名单取已启用内容的交集，装扮不参与。房主可在大厅查看交集，悬停查看各席情况。不会改动个人设置。
- 房主保留混搭选择。初始星球和预留星球仍会带上必要的科技标记。续玩、增员时以存档需要的内容为准，多余的包不影响加入。
- 中途添加前请另存。房主从暂停菜单添加已知各席都支持的包。其他玩家按提示用暂停菜单确认同一项，游戏会保存并重新加载。新内容不会重建已有地形。
- 新玩家首次公共结算完成后，若增员档仍是最新存档，会另存一份已结算的副本供原版「继续游戏」使用。之后仍请正常保存。
- Update every client and enable Spaced Out! New starts use the gameplay packs enabled by everyone. The host can hover over the shared list for details. Cosmetics and individual preferences are unchanged.
- Host mixing settings are preserved. Selected starts and reserves retain required research flags. Late joins and reconnects need the packs used by the save. Extra packs are fine.
- Save a separate copy before adding content. The host can add packs supported by all known seats via the pause menu. Other players confirm the same addition there when prompted. The game saves and reloads without regenerating terrain.
- After the first public settlement for a new player, Continue can use the settled copy if the original joining save is still the latest. Keep saving normally after that.

## V0.3.131 后台重连 / Background reconnect

Steam 自动重连保留联机面板的展开或收起状态。Steam reconnects now leave the multiplayer panel open or closed as you left it.

## V0.3.130 DLC 一致性和科技树 / DLC matching and research

- 开局、增员和重连时请统一启用的游戏内容 DLC。选星所需的内容会随档启用，其他星球仍按原混合设置生成。
- 旧多人档在加载时按实际星球补齐本机已启用的 DLC 标记。正常另存后生效，不赠送研究进度。开局不再弹出模组安装成功列表。
- Match enabled gameplay DLC before starting, joining or reconnecting. Starter worlds retain their required DLC independently of cluster mixing.
- Loading a legacy multiplayer colony restores missing enabled world packs in memory. Save to a new slot to persist the repair. Research progress stays local. Successful mod installation notices no longer cover setup.

## V0.3.129 交割与科技隔离 / Optional knowledge exchange

科技、星图信息异常时跳过该项，货物与人员仍按原交易编号核对和保存。读档视角优先返回本人可经营的星球，保留正常的舱内视角。

Research and map errors no longer hold up physical receipts. Cargo and crew still use durable transaction IDs. Loading a remote view returns to a local colony without overriding a valid cabin view.

## V0.3.128 火箭交割与读档 / Rocket deliveries and loading saves

- 载入多人档时，若镜头停在队友的只读星球，优先返回自己的起始星球。没有所属星球时保留观战。
- 火箭预检按实际仓位核对先锋着陆器等特殊载荷。已有搁置记录时，接收方可在「更多 → 已搁置货物」核对编号，点一次「重试」，成功后保存。请勿重发或拆船。回档重发会产生不同编号，同一艘船只恢复一笔。
- 载人火箭已验证但缺少科技快照时，仅跳过该次科技交换。分片缺失或校验失败时等待重传。未完成本地保存不会确认到站。
- 读取其他存档时保留原共同恢复记录。连接诊断区分恢复核对和游戏数据收发。

- Loading a co-op save while viewing another player's planet now returns the camera to a locally owned world if available. Spectators keep their role.
- Rocket checks now validate special payloads such as Pioneer Landers against their storage slots. For a held rocket, the recipient can check its ID in More, retry once, then save after recovery. Do not resend or dismantle it. If a rollback created different IDs for one trip, recover only one.
- A verified crewed rocket can arrive without a research snapshot. Only that exchange is skipped. Incomplete or corrupt fragments are retried. Arrival is acknowledged only after the local save succeeds.
- Loading a different save preserves pending joint recovery records. Diagnostics distinguish recovery checks from gameplay traffic.

## V0.3.127 新星球占领与首次订阅 / Claims and first subscriptions

- 副机在星图上找不到流星雨航线时，暂缓创建该航迹，下次同步时重新检查。星球所有者的实际事件不变。
- 只读订阅跳过本地缺少或未启用的内容、无法独立显示的树枝和不完整的反应堆记录。保留交割凭据及存档确认流程。
- A missing local meteor route defers just that mirror until a later update. The owner's event continues.
- Read-only views omit unavailable content, detached branches and incomplete reactor entries. Transfer receipts and save acknowledgements are unchanged.

## V0.3.126 掉线恢复 / Disconnect recovery

- 选星、选人时请求超时会重读房间状态。请核对选项再确认。增员下载及首次确认也会重试。
- 初始档分片下载失败会重试当前分片。副机先检查文件再安装，已有不同进度的档不会被覆盖。房主在 GalaxyFreight/Four/Opening 下保留初始席位副本。连续 180 秒没有新分片进展且缺席副本核验成功，房主可继续。仅向从未进图且没有存档的玩家私下提供对应席位文件，切勿整包分享。
- 共同存档、改派和安全档匹配在原连接短暂中断后重试相同请求。共同存档完成通知丢失不会无限等待。若房间已关闭，请读自己的存档重连。人员、物资及星球交接仍核对原记录。

- After a timeout during map or crew selection, check the refreshed choices before confirming. Late-join downloads and first crew approvals retry automatically.
- Interrupted initial downloads retry the current chunk. Validated files are installed without overwriting different saves. The host retains initial seat copies under GalaxyFreight/Four/Opening. After 180 seconds without new chunk progress, the host can proceed once missing copies are verified. Share only the matching seat file privately with a player who never entered the colony and has no save.
- Brief interruptions during group saves, reassignment and recovery matching retry the same request. A missed group save notice no longer holds the session indefinitely. If the room closed, reload your own save and reconnect. Crew, cargo and ownership changes still require their original records.

## V0.3.125 火箭紧急拆船 / Emergency rocket salvage

- 接收方从「更多 → 已搁置货物」选择火箭。优先修复缺失内容并尝试整船还原。如需保留排查数据，先导出诊断包，包内含玩家数据和原始交割记录，请妥善保管。
- 如无法还原整船，点「紧急拆船」并确认。救援会放弃船体、舱内建筑和环境，不返还建材。乘员与可还原库存送至目标星球打印舱附近，找不到位置时尝试当地复制人附近。找不到落脚点时保留原单。
- 暂时无法解析的物品单独保留。补齐对应内容后重启，必要时用「更多 → 还原暂存物品」。如意外退出，请读取最近一份完整的本机存档，核对搁置列表后处理，不要让发送方重发。
- On the receiving side, open More and select a held rocket. Try restoring the ship first. Export diagnostics before dismantling if needed. Keep the package private because it contains the original transfer and player data.
- Confirm Salvage to permanently give up the hull, cabin buildings and atmosphere without a construction refund. Crew and compatible inventory move near the destination Printing Pod or a local Duplicant. Without a safe spot, the original shipment stays on hold.
- Missing items remain in storage. Restart after installing the required content and use More → Restore cargo if needed. After interruption load the latest complete local save and check the held list. Do not resend the ship.

## V0.3.124 联机与异常恢复 / Multiplayer recovery

- 多颗争议星球可分别裁决。清退前保存恢复点，清退期间保护普通存档，清退或写盘失败时尝试读取清退前的本地存档。
- Resolve disputed planets independently. Save a recovery point before relinquishing a colony, protect intermediate state and attempt a local reload on failure.
- 只读画面异常按星球重试，允许在应用只读订阅时重连。实际写盘和实体交割仍需完成安全核对。
- Retry failed previews per planet and reconnect during read-only updates. Real transfers and pending writes retain their safety checks.
- 火箭还原失败时按清理进度延长等待。缺少模块时请先安装对应内容，再到更多中的已搁置货物重试。无需重新发送火箭。
- Allow more time while a failed rocket import is being cleaned up. Install any missing content and retry the held rocket under More. Do not send it again.

- 接收方打开「更多」中的「已搁置货物」查看原因。补齐内容后重新检查并重试。继续会请求自动还原，失败后回到列表。删除火箭提醒需确认，仍保留整船。诊断包仅供诊断，请勿公开或重发。
- Open More and select held cargo on the receiving side. Fix the indicated issue, recheck and retry. Continue schedules automatic recovery. Failed attempts return to the list. Dismissing a rocket reminder requires confirmation and preserves the ship. Keep rescue copies private for diagnosis.

## V0.3.123 订阅内存优化 / Subscription memory

- 逐星球请求，重连时沿用本地只读场景并重新核对。分帧创建建筑及物品，内存紧张时延后自动后台请求，手动刷新仍可用。
- Pull one planet at a time and revalidate existing read-only scenes on reconnect. Spread object creation over frames and defer automatic background pulls under memory pressure. Manual refresh stays available.

## V0.3.122 占领与席位恢复 / Colony claims and seat recovery

- 房主保存占领归属失败时恢复原归属并重试，保存成功后再发布。修复预留星耗尽且席位名单不同步时老玩家误入观战的问题。
- Failed ownership saves roll back and retry before publication. Returning players can reclaim their existing seats when rosters differ and no reserved worlds remain.

## V0.3.121 联机与交割隔离 / Multiplayer fault isolation

修正含观战席的好友直连。只涉及其他人的归属差异不再限制这条路线。同一分支等待改派或选人时穿插普通通信。公共结算等待确认时，凭据一致的运输可继续。已安全暂存的写盘重试不再阻止无关改派。订阅异常按星球重试，辅助任务延后恢复并合并重复提示。实际写入与人员迁移仍保留保存保护。建议所有玩家更新。

Direct peer links now support spectator slots and tolerate ownership differences between other players. Same-branch assignment and crew selection can exchange regular traffic while waiting. Freight with matching records can proceed during public review. Safely parked writes allow unrelated assignments. Failed previews retry per world, and independent tasks retry with grouped warnings. Save protection remains active during live changes and crew migration. Update all clients.

## V0.3.120 订阅历史与观战席 / Subscription history and spectators

首次或重新建立基线时发送完整历史。后续增量只带存档根编号、上次基线编号和新增记录。回档、分支改变或基线丢失时重新同步。不会删除本地历史。

有未发放的空席时，房主可以先批准观战。对方载入空席档后，在「房间与改派」选择该玩家，再选择预留星球并确认。对方此时进入原版选人，完成后沿用原席位。已有殖民地的普通改派不会补生复制人。建议双方均更新本版。

A new baseline includes full history. Incremental updates carry the root, the previous cursor and new records. Rollback, divergence or a missing baseline triggers a refresh. Local history is preserved.

If an unused seat exists, approve it for spectating. After the guest loads that save, select them in the room assignment panel and confirm a reserved world. They choose their crew on the original game screen and keep the same seat. Regular transfers of settled worlds do not generate new crew. Update both clients for this flow.

## V0.3.119 交割异常隔离 / Transfer recovery

接收火箭前先核对模块、仓位、舱内内容及随身物品。遇到无法解析的内容，接收端将完整清单随交割记录存档，写入后才签收。签收代表安全接收，火箭仍可能等待还原。打开「更多」中的「已搁置货物」，补齐缺失内容后重试。继续会转入自动还原，删除火箭提醒仍保留整艘火箭和乘员，可在「还原暂存物品」中手动恢复。普通货物确认删除会永久丢弃。普通货物内容异常等待约 20 秒仍未选择时，自动搁置整笔。写盘失败仍等待重试，无法安全清理的现场需重读安全档。

Rocket modules, storage layouts, cabin contents and carried items are checked before assembly. A receipt is sent only after the complete manifest is saved. A received rocket may still be on hold. Use More → Held shipments to retry after installing missing content. Continue enables automatic restoration. Dismissing a rocket reminder preserves the entire craft for manual recovery. Confirming deletion of ordinary freight permanently discards it. Unresolved goods reviews move to the held list after about 20 seconds. Failed writes still wait for retry. Reload a safe save if a partial scene cannot be cleaned up safely.

## V0.3.118 火箭在轨交割 / Rocket handoff in orbit

在星图上把好友经营的星球设为火箭终点。双方使用本版时，火箭抵达目标星格并停航后自动移交给好友，无需提前建造或腾空平台。途经星球、停在相邻星格或已经改道的火箭不会移交。若对方离线，保留目的地，重连后会重新核对。

接收方在星图上接管火箭，乘员和物资仍在船上。没有可用平台时火箭留在轨道，请注意舱内氧气和食物。平台可用后，接收方可以选定平台，也可以等原版自动尝试降落。双方版本不同时，旧版接收方仍按原有平台条件交割。已有的在途交割沿用原编号和交割方式。

Choose a teammate's asteroid as the final destination. When both players use this version, the rocket transfers to the recipient once it stops at the destination hex. No pad is required for handoff. Passing through, stopping in an adjacent hex or changing course will not transfer the rocket. If the recipient is offline, keep the destination selected for a fresh check after reconnection.

The recipient takes control on the starmap with crew and cargo aboard. Monitor oxygen and food while waiting for a pad. The recipient can select an available pad or let the game retry landing automatically. Older recipients still require a suitable pad. Pending deliveries keep their original transaction IDs and delivery method.

## V0.3.117

只读订阅丢包、校验失败或历史变化时，自动重新请求受影响的星球。争议星球暂不接收实时增量，归属明确后重新订阅。房间先恢复连接，再核对归属。遇到跨分支的离线改派，请核对星球编号，再选择备份接收、交出或离线游玩。改派失败时，若场景已经变化，游戏会尝试重新载入改派前的本地备份。

占领裁决每页最多八人，分两行显示。清理交割档时按收发双方分别核对，保留在途记录、恢复引用和每组最近三份交割档。全员历史档单独管理。

If a read-only update fails verification or its history changes, the client requests a fresh view of the affected world. Live updates skip disputed worlds until ownership is resolved. Reconnection can proceed while ownership is checked. For offline transfers from another save branch, check the world ID before accepting, releasing the world or playing offline. If a failed transfer has already changed the scene, the game attempts to reload the local backup made before the transfer.

Claim decisions now show up to eight candidates per page in two rows. Each pair of trading partners can clean up old transfer saves independently. Pending records, recovery references and the three most recent transfer saves per pair are retained. Shared history is managed separately.

## V0.3.116

手动转入好友直连后会自动寻找原房主。若原 Steam 房间失效，客户端会重新查找同一存档的房间。选择「离线游玩」可停止自动连接，点击「一键重连」或重新加入好友直连可恢复。TCP 地址变化时请填写新的房主 IP。正在保存或核对归属时，请等待操作完成。

Clients now look for the original host even after a manual switch to a direct peer connection. If the old Steam lobby expires, clients look for the current lobby for that save. Choose Play Offline to stop automatic connections. Reconnect or join friends directly to resume. Enter the new host IP if the TCP address changes. Allow pending saves and ownership checks to finish.

## V0.3.110

已有玩家可登陆尚未分配的预留星，使用自带的人员，不重新选人。离线争议由房主裁决。涉及预留星占领时请全员更新。
Existing players can settle unassigned reserves with their own crew. The host resolves overlapping offline claims. Update all players before claiming a reserve.

## V0.3.109

梦境合成仪运行时，在线队友共享原版增益。多个来源不叠加。来源停机、离线或超过 15 秒没有更新后，若已无其他来源，加成自动移除。建议全员更新。
An active Somnium Synthesizer shares its original bonus with online teammates. Sources do not stack. If the last source stops, disconnects or sends no update for 15 seconds, the shared bonus expires. Update all players for this feature.

交割等待核对时，已配对好友仍可保存直连记录，太空舱列表按最近收到的有效舰队信息显示。
Paired peers can retain reconnect routes and see recent valid cabin updates while freight is under review.

## V0.3.108

公共结算分歧保留提示。双方交割记录核对通过后，可以继续使用物质传送器和其他独立交割。相同弹窗在五分钟内合并计数。请双方更新。
Public settlement differences remain visible. Supply teleporters and independent transfers can continue after both freight ledgers match. Repeated popups within five minutes are grouped with a count. Update both clients.

## V0.3.107

协作使用游戏原版建筑预览和管线动画。授权协作增加剪刀。查看好友星球时向所有者发送访客提示。
Native construction previews and pipe animations for assistance. Authorized helpers can disconnect utilities. Owners receive a visitor notice when a friend views their planet.

## V0.3.106

协助建设时立即显示临时标记，按批发送。所有者核验授权、科技和材料并执行原版工单，实际进度随订阅返回。
Immediate local assist previews and batched orders. The owner checks permission, research and materials and executes native orders. Subscriptions deliver the actual progress.

## V0.3.105 仿生交割 / Bionic transfers
- 传送器及换乘使用原版仿生仓位保存增幅块、电池和氧气。双方请更新后再交割。
- Warp and boarding transfers preserve bionic slots, batteries and oxygen. Update both ends before transferring.

## V0.3.104 原版画面实验 / Native view experiment
- 恢复 .100 订阅画面，隔离远端建筑换热参数，订阅收包停滞后自动重新请求。
- Restores .100 visuals, isolates remote building heat parameters and retries stalled views.

## V0.3.100 植物订阅 / Plants
- 标准档包含植物，动态档加入动物。植物和动物可分别设置间隔。
- Standard includes plants. Dynamic adds animals. Each has its own refresh interval.

## V0.3.99 星球列表周期 / Cycles in the asteroid list
- 恢复原房间成员布局，在右上角星球列表的玩家名后显示各自周期。
- Restore the previous room layout and show cycles beside player names in the asteroid list.

## V0.3.98 成员周期 / Player cycles
- 房间成员行显示个人周期，订阅设置移除重复的成员栏。
- Each room member now shows their own cycle. Subscription settings no longer repeat the roster.

## V0.3.97 绿叶星传送器 / Forest warp facilities
- 绿叶星必需传送设施选址失败时，逐步扩大搜索范围，保留原版地形和安全检查。
- Retry required Forest Moonlet warp facilities farther from spawn only after vanilla placement fails. Keep biome and safety checks.

## V0.3.96 开局操作 / Setup controls

- 开局使用与经营时一致的联机状态、延迟、拖动柄和聊天入口。队友确认后房主可以直接点击原版开始游戏，保留原有分档时序。
- Setup now shares the colony status and chat controls. Once guests confirm, the host can use the vanilla Start button directly. The initial save sequence is unchanged.

## V0.3.95 独立选星 / Individual starter selection

- 星群由房主确定。副机原版随机按钮只刷新自己的初始星特质。保留每个席位已选星球的特质，距离或共同规则改变时重新确认。
- The host chooses the cluster. Guests use the vanilla shuffle button for their own starter traits. Each seat retains its selected traits. Changes to shared rules or distances require confirmation again.

## V0.3.94 预留星球列表 / Reserved planet list

- 主机在开局的「预留」页展开可滚动的星球列表，选定类型后点 + 添加。可重复添加同款，按 W 编号点 × 单独删除。移除后编号依次前移，其他完整配对保留。
- Hosts can scroll through available starter types in the Reserve tab. Pick a type and press + to add it, including duplicates. Use × beside a world number to remove just that entry. Later IDs shift down and intact pairs stay together.

## V0.3.93 古迹星灾星计时 / Demolior flight clock

- 灾星以目标星球经营者的模拟时间推进。主人暂停或离线时航程暂停，重连不补算断线空档。房主负责公共星图，房主与目标星球主人恢复通信后继续同步。
- 时间倒退、跳变或长时间没有有效采样时重新对时，单独的时钟异常不再触发公共资源覆盖。已有的资源、交割及事件记录仍按原规则核对。
- Demolior follows the target owner's simulation clock. Pausing or disconnecting freezes the remote flight. Travel resumes without offline catch-up once the owner and host communicate again.
- Clock resets, discontinuities and long gaps rebase timing without requesting a resource overwrite. Resource and event ledgers retain their existing checks.

## V0.3.92 开局聊天、重连与 DLC 选星 / Setup chat, reconnection and DLC starts

- 进房后按 Enter 或点聊天，拖动左侧手柄调整位置。大厅、选星和选人共用本次开局的聊天记录。建议房主与玩家全部更新。
- 开局中断线时保留当前选择并重试，请保持游戏和原房间开启。恢复后核对并重新确认。退出游戏、主动离房或房主关闭原房间不能靠这项功能续接。
- 各席可选大家共有的 DLC 初始星球，不要求房主先打开对应的混搭选项。原版混搭仍控制其余星图内容。
- 进图后清除增员选人页的残留引用。中文选词时区分提交文字和发送，补收输入法整词提交，避免重复输入。
- 右侧名单统一订阅状态样式，收到有效订阅后可展开并查看新增席位的初始星球。
- Clear the late-join crew screen reference after selection. Handle IME word commits separately from sending and avoid duplicate input.
- Keep subscription labels consistent and reveal late joiners’ starting worlds after receiving their snapshots.
- 公共结算差异改在房间页底部处理，展开后仍保留成员及延迟。已结束的同一撞击体的旧航迹不再触发核对，陨石航迹显示失败单独重试，保留事件交割及公共结算检查。
- Review public settlement differences below the roster without hiding player latency. Ignore late tracks for the same resolved impactor and isolate meteor track errors while retaining event ledger checks.
- Press Enter or click Chat after joining. Drag the left grip to move it. Lobby, asteroid and crew selection share a temporary history. Update all clients.
- Leave the game and original room open during connection loss. Verify and reconfirm your choices on reconnect. Quitting, leaving or closing the room ends automatic setup recovery.
- Shared DLC starters are selectable independently of the host's mixing options. Vanilla mixing still applies to the rest of the cluster.

## V0.3.91 开局特质与联机界面 / Starting traits and multiplayer panels

- 共同开局时，副机可在确认前点击「随机特质」，只重抽自己的初始星球。已经确认时先取消确认。固定特质星球可能没有其他组合。该选择不包含在原版星图坐标里，请各端使用 0.3.91。
- 游泳特质按各自星球的水生标签判断，保留原版仿生人例外。房主可切换间距、传送器和预留设置。TCP 大厅默认只展示下一个空席位，点击「全部席位码」可展开。
- Before confirming, guests can reroll traits for their own starting asteroid. Undo confirmation first if needed. Some worlds have no alternate set. Vanilla coordinates do not encode personal rerolls. Use 0.3.91 on all clients.
- Swimming follows each player's aquatic start, with the vanilla bionic exception. Host settings use separate tabs for spacing, teleporters and reserves. The TCP lobby shows one open seat by default. Expand the code list to see the others.

## V0.3.90 断点续传和旧档恢复 / Resume and recovery

- 房主分配后，新人确认选人前星球继续休眠。房主可在「房间与改派」二次确认撤销，再重新分配。断线后请在同一台电脑的主菜单重新加入原房间，使用原席位码并再次请求分配。已保存选人结果的玩家请读取自己的最新档。
- 保留 GalaxyFreight/Four/Enrollment 与 Invites，勿公开其中的身份信息。房主读取旧档时，只在原有席位、归属和历史分支均相符时补入已确认的席位。不会恢复其他玩家的本地进度。旧版没有的增员记录无法补建。
- Reserves stay dormant until crew confirmation. The host can revoke a pending offer in the room panel with a second click. After an interruption, rejoin from the same profile and request the seat again using the original invitation. Once the crew is saved, load your latest personal save.
- Keep GalaxyFreight/Four/Enrollment and Invites private and intact. Loading an older host save restores committed seats only when the previous roster, ownership and branch match. This does not restore other players’ local progress or reconstruct records from earlier versions.

## V0.3.87–89 预留星球与在线增员 / Reserve worlds and live enrollment

- 建图时添加预留星球并按世界编号设置传送器配对。已有存档不能凭空新增预留星球。
- 在线分配预留星球只需要房主和新玩家。其他玩家可继续经营，离线玩家下次连接房主时自动补齐新增席位。使用此功能的玩家请先更新至 0.3.90。房主在「房间与改派」邀请 Steam 好友，或点击「复制新玩家席位码」并单独提供 TCP 地址和新码。
- 新玩家从主菜单加入后点击「没有本人存档 · 等待房主分配星球」。房主核对访客名称，点击「分配预留星球」，选择 W 编号并确认。房主等待本机保存完成。新玩家留在房间中，收到存档后自动载入，再独立选人。
- 若自动发档中断，按上方步骤重连。不要将房主档或席位码公开。未选择在线访客的手工增员仍沿用原分档流程。

- At world creation, add reserve worlds and pair teleporters by world ID. Existing maps need an unused reserve.
- Live reserve assignment requires only the host and newcomer. Other players can keep playing. Offline members receive missing seats when they reconnect to the host. Use 0.3.90 on all clients for this feature. Invite the newcomer via Steam or privately share the TCP address and new player code from the room panel.
- Join from the main menu and request a planet. The host checks the visitor name, chooses Assign reserve, selects the world ID and confirms. Keep the room open while the game saves. Only the newcomer loads a file and selects a crew.
- If delivery fails, follow the reconnection steps above. Manual enrollment without a visitor still uses the earlier file-based flow.

## V0.3.86 正式版前稳定性审查 / Pre-release stability review

- 交割备份与独立存档恢复时先校验临时副本，再写入目标位置。重试可修复未签封的截短副本，已签封的冲突存档保留。TCP 建连期间对方提前退出时，继续等待后续连接。
- Transfer backups and independent recovery copies are verified before publication. Retries can repair truncated unsealed copies without replacing conflicting sealed saves. The TCP listener keeps accepting connections if a peer leaves during setup.

## V0.3.85 双向传送器交割合并存档 / Shared saves for two-way teleporter transfers

- 同一对玩家的物质传送器在正常收货时，如返程也有可发送的货物，可共用一次交割存档。收发各有编号及回执，持久化成功后才对外确认。不等待凑单，单向运输和人员、载具交割仍按原流程处理。
- When receiving a shipment, an eligible return load on the same pair of material teleporters can share its checkpoint. Each direction keeps its own ID and acknowledgement. Both wait for durable storage, with no delay to fill a batch. One-way shipments, crew and vehicles retain their existing flow.

## V0.3.84 交割存档字段读取优化 / Faster field access in transfer saves

- 对多人交割存档中高频读取的原版字段复用读取方法，每次仍保存当前值。扩展模组字段和无法加速的字段沿用原版读取流程。交割编号、后台写盘及双方确认顺序不变。
- Multiplayer transfer saves reuse accessors for frequently read game fields and always serialize live values. Mod fields and unsupported fields use the original reflection path. Transfer IDs, background writes and acknowledgement order are unchanged.

## V0.3.83 交割存档优化 / Transfer save optimization

- 在同一次多人交割存档中复用组件类型的序列化标记和名称编码，减少主线程卡顿。仍按原版顺序逐个保存对象，保持交割编号、写盘和确认流程不变。
- Multiplayer transfer saves reuse component type flags and encoded names within a single save to reduce main-thread stalls. Objects are still saved individually in the original order. Transfer IDs, disk writes and acknowledgements are unchanged.

## V0.3.82 只读数据容错 / Read-only recovery

- 异常的耐久、进度、病菌、动植物状态及火箭预览尽量按字段处理。只读修正不改变所有者的模拟，不推算交割数量。
- Invalid health, progress, germ, plant, critter and rocket preview data are handled per field where possible. Preview recovery never changes the owner's simulation or estimates transfer quantities.

## V0.3.81 温度异常恢复 / Temperature recovery

- 联机还原建筑、库存、管道与火箭时，异常温度自动使用有效缓存、材料默认值或备用值。仅记录日志，无需确认。保留真空格零温度和交割存档保护。
- Invalid temperatures in synchronized buildings, inventories, pipes and rockets use cached, material-default or fallback values. Recovery is logged without prompting. Vacuum cells and transfer checkpoint safeguards are preserved.

## V0.3.80 联机与存档 / Connectivity and saving

- 队友在线状态独立更新。游戏暂时禁止保存时，稳定世界仍可交换只读订阅。火箭舱清理期间等待世界稳定，交割继续等待安全存档。长时间不能保存时查看通知历史。
- Presence updates independently. Stable worlds keep exchanging read-only views while saving is blocked. Views wait during rocket interior removal. Transfers still require safe saves. Prolonged blocks appear in notification history.

## V0.3.79 跨玩家火箭降落 / Landing on a teammate’s planet

- 选择任意平台时，即使关闭建筑订阅也可以使用对方发布的平台。指定平台时沿用原版选台界面，保留目标位置。
- 接收方使用实际平台、火箭模块宽高和当地地形复核占用、启用状态及净空。发货前等待对应的确认，接收前再次检查。暂时受阻时等待重试，已离站的火箭仍使用原交割记录和目标位置。
- 建议双方更新，旧版无法执行新增的净空检查。个人星球、普通存档和订阅档位不变。
- First Available can use the owner's platform reports even when building previews are off. Explicit choices use the original selector and keep their target cell.
- The owner checks occupancy, operational status and flight clearance using local terrain and module dimensions. Departures wait for a matching response. Arrivals recheck the committed site without changing the transfer ID. Temporary obstructions can clear without resending the rocket.
- Update both clients for the new clearance checks. Local landings, ordinary saves and subscription preferences are unchanged.

## V0.3.78 交割存档 / Transfer saves

- 多人交割的内部存档在游戏线程生成快照，后台压缩并写入主体数据。写入、校验和记录提交完成后才确认交割。手动保存、自动保存和订阅设置不变。
- 游戏未开启压缩或发现其他补丁也修改压缩方法时，沿用同步保存。大殖民地生成快照时仍可能短暂停顿。
- Multiplayer transfers now compress and write the serialized save body in the background. Receipts still wait for durable storage, hashing and journal commit. Manual saves, autosaves and subscription settings are unchanged.
- Uncompressed saves and patched compression methods retain the synchronous path. Taking the initial snapshot can still cause a pause in large colonies.

## V0.3.77 订阅时补货 / Subscription-triggered deliveries

- 接收端每次订阅配对发送器所在星球，都会同时请求发送器已有的气、液、固库存。自动订阅和立即刷新都生效，无需发送端同时观看。仅配对星球的实际经营者可以触发补货。
- 物资仍按原交割规则确认，进接收端本地仓后由原版输出口供料。重复刷新不会重复发货。接收端已满、暂停交割或断线时等待恢复。原定时与满仓发送保留。
- 清理接收仓中原版输出口留下的零质量气液空包，避免长期使用后占满堆数。

- Each automatic or manual refresh of the paired source planet requests its staged gas, liquid and solids for the receiving player. The sender does not need to view the destination.
- Deliveries use existing checkpoints and receipts. Native outlets draw from local receiver storage. Repeated refreshes do not duplicate cargo. Full buffers or unavailable connections defer deliveries. Timed and high-water dispatch remain active.
- Empty gas and liquid chunks left by native dispensers are retired from receiver storage so they do not exhaust the stack budget.

## V0.3.76 交割存档性能 / Transfer checkpoints

- 多人交割内部档跳过殖民地预览图和存档末尾的强制内存回收。保留原版序列化与压缩。原版手动、自动存档不变。
- 先写临时文件，刷新到磁盘后在同目录改名。交割凭据与确认流程不变。若进程意外退出，未写完的 .partial 文件不能当作存档使用。
- 传送器积压时适度增加当前订阅每帧的处理时间，缩短等待。仍不会在星球只应用了一部分时存档。大存档和首次完整订阅仍可能造成停顿。

- Multiplayer transfer checkpoints omit the preview image and the forced garbage collection at the end of a save. Native serialization and compression are retained. Manual saves and autosaves are unchanged.
- The checkpoint is flushed to disk before it is renamed in the same directory. Existing receipt and acknowledgement rules still apply. Do not load a leftover .partial file after a crash.
- A backed-up teleporter gives the current preview a larger per-frame processing budget. Saving still waits for the whole preview to finish. Large saves and initial previews may still cause stalls.

## V0.3.75 物质传送器 / Material teleporters

- 双方更新后，跨玩家传送器在原版库存暂存气体、液体、固体，合并为一笔交割。发送端各可暂存 60、600、200 千克，接收端容量为两倍。已入库的上一批可以继续排出。对方离线、下游满仓时仍会停送。
- 跟随发送方对目标星球的订阅刷新。低流量按秒设置等待 6–30 秒，手动或按周期订阅最长等 30 秒，接近满仓时提前发送。等待时间按现实秒计算，不含暂停、断线和交割核对。订阅关闭不影响运输。双方各自保存后才确认。
- 与旧版本联机时使用原容量。若已有超出旧版容量的暂存货物，请双方更新后继续。两星由同一玩家经营时使用原版运输。

- When both players update, cross-player transmitters buffer gas, liquid and solids in native storage and ship them together. Sender limits are 60, 600 and 200 kg respectively. Receivers hold two batches so the previous delivery can keep draining. Offline peers and full outputs still apply backpressure.
- Batches follow subscription refreshes for the destination. Low-volume traffic uses a 6–30 second timer, or up to 30 seconds for manual and cycle settings. Nearly full buffers dispatch early. Pauses, outages and pending receipts may delay delivery. Transport works even with previews disabled. Each side still saves before acknowledging.
- Older peers use the original capacity. Update both clients to resume oversized buffered shipments. Locally owned pairs retain native transport.

## V0.3.74 多人界面 / Multiplayer UI

- 五人起房间名单分两列显示，八人同屏。昵称、连接状态和延迟分栏显示。没有近期样本时显示横线。TCP 房主点击好友行复制席位码。
- 改派时，八位接收人分两行显示，悬停查看昵称。右侧星球列表默认展开自己，点击其他玩家展开。聊天、名单和星球列表统一玩家颜色。
- 五人以上启用传送器时，选星和选人面板可切换进度和配对视图。所有配对沿用原有规则。五人及以上仍为实验性支持。
- In groups of five or more, the two-column roster fits eight players. Names, routes and latency have separate columns. A dash means no recent sample. TCP hosts can click a teammate to copy their seat code.
- Eight recipients fit in two rows. Hover for a name. Your world group opens by default. Click another player to expand their group. Chat, roster and world headings use consistent player colors.
- With teleporters enabled in groups of five or more, switch between readiness and pairings during setup. Pairing rules are unchanged. Groups of five or more remain experimental.

## V0.3.73 多人开局 / Larger groups

- 2～4 人为常规模式，5 人及以上为实验性功能。按实际加入人数开局。新档传送器默认 2～3 人关闭、4 人及以上开启，房主可调整。启用时每两人一组，先选第一组，其余按席位顺序配对。奇数时最后一人不配对，八人四组。旧档配对不因离线重排。
- 扩展 Steam 和 TCP 大厅、席位码、昵称、开局进度、选星选人、共同 DLC、故事分配及扩展星图选址。星图仍须有足够位置和间距，人数受平台、编号及机器性能限制。
- 扩展星球归属与改派、协作、成就、订阅、直连和重连、存档迁移与历史匹配、交割和异常恢复。聊天和中转数据按包容量轮转，5 人以上的交割通道异常仅提示相关双方。保留旧档，建议全员同步更新并先备份。八人完整流程仍待验证。
- Standard play supports 2–4 players. Groups of 5+ are experimental. The roster locks at start. Teleporters default off for 2–3 and on for 4+ in new games. The host can change this and choose the first pair. Remaining seats pair in order, leaving the last odd seat unpaired. Eight players get four pairs. Disconnects preserve saved links.
- Expanded Steam and TCP lobbies, seat codes, names, setup progress, asteroid and crew selection, shared DLC, story distribution and placement on larger maps. Spacing, available sites, platform limits, IDs and hardware still constrain group size.
- Extended ownership, reassignment, collaboration, achievements, subscriptions, direct connections, reconnects, save migration, history matching and transfer recovery. Chat and relayed data rotate within packet budgets. In groups of 5+, transfer channel warnings go to the pair involved. Back up existing saves and update together. Full eight-player runs remain unverified.

## V0.3.72 交割重建与管线替换 / Transfer recovery and pipe replacement

- 传送器停运时，先确认双方在线，查看联机面板的具体提示。若提示公共结算记录不同，请房主在「房间与改派」核对星图资源，可以先选「稍后处理」。选择「确认使用房主公共资源」会采用房主的公共资源记录。单纯的公共结算差异无需重建交割。
- For a stalled teleporter, check that both players are online and read the multiplayer status. For a shared settlement warning, the host can review the starmap resources in Room, defer the decision, or choose Use host resources. A public settlement mismatch alone does not require a transfer reset.
- 只有交割记录持续异常且无法通过重试或匹配存档恢复时，双方更新至本版，打开「存档 → 交割记录 → 重建交割关系」，选择队友并发送请求。收到请求的人可以拒绝、稍后处理或同意并再次确认。双方保存成功后恢复核对，其他玩家无需参加。
- If retrying or loading matching saves cannot resolve a transfer error, update both players to this version. Under Saves, open the transfer log, choose Rebuild transfers, select the teammate and send the request. The recipient may decline, defer or confirm twice. Both players must save successfully. Other players need not participate.
- **重建前请各自留档。** 双方保留当前殖民地、人员、载具及库存。旧记录归档，未抵达的人员、载具或物资停止自动续传，不会退款。如果要找回这些内容，请先尝试读取匹配的历史安全档。
- **Keep a save on each side before confirming.** Both players keep their current colonies, crew, vehicles and inventories. Old records are archived. Undelivered crew, vehicles and items will no longer be resent or refunded. Load matching historical safe saves first if you need them back.
- 修正订阅、改派及火箭舱室交割还原替换蓝图时的创建顺序，避免施工对象占用原有管道的图层。沿用联机协议 74。
- Replacement plans now use the correct layer from the start when restoring subscribed worlds, reassigned colonies or rocket interiors. The original pipe stays registered. Network protocol 74 is unchanged.

## V0.3.71 星球改派与传送器 / Teleporters after reassignment

- 多人档改派星球时，复制人传送器保留发现、使用和充能状态，物资传送器保留激活状态及各自的气体、液体和固体库存。原配对跟随星球，其他玩家无需上线。
- Reassigning a planet in a multiplayer save now carries over teleporter discovery, use and recharge progress, plus the activation state and gas, liquid and solid inventories of both supply endpoints. Pairings stay with their worlds. Uninvolved players may remain offline.
- 两颗配对星球归同一人后，接收器可先输出已到账的库存，即使另一端的发送器尚未被发现。
- When both worlds come under one owner, the receiver can dispense delivered cargo even if the sender is still hidden.
- 沿用联机协议 74。改派有传送器状态的星球时，请收发双方更新到本版。若接收端尚未确认支持，暂缓该笔改派并提示，其他联机功能照常。
- Network protocol 74 is unchanged. Update both participants before moving worlds with teleporter state. If receiver support is unconfirmed, only that reassignment waits. Other multiplayer features remain available.

## V0.3.70 交割异常隔离与恢复 / Transfer isolation and recovery

- 两到四人可以选同一种初始星球。每人拥有一颗独立的星球，启用的故事特质在整张星图中各分配一次。选星、选人进度移至右侧，可拖动或收起。
- Two to four players can choose the same starting asteroid type. Each player gets a separate world. Each enabled story trait is assigned once across the cluster. Drag or collapse the progress panel on the right during asteroid and crew selection.
- 选星时先按原版规则清理无效的 DLC 混搭选项，避免开始游戏时需要再次确认。同款史前星同时触发灾星时，保留星图上已生成的唯一灾星和原目标，另一颗星球的有效请求也能收到确认，交割可继续。
- The host applies the game's DLC mixing rules before players confirm their choices. If two prehistoric colonies trigger Demolior at the same time, the cluster keeps one impactor and its original target. The other valid request is acknowledged so transfers can continue.
- 四人开局默认开启两组传送器。房主点第一组的名字选择搭档，另两人自动成组。选星、选人时所有人都能看到配对。每组单独传送复制人、固体、液体和气体。玩家离线或星球改派不会改变连接的星球。关闭传送器会同时关闭两组。两人、三人及旧档的原有配对不变。四人双组开局请所有人使用本版本。
- New four-player games start with two teleporter pairs enabled. The host picks two names in Pair 1. The remaining players form Pair 2. Both setup screens show the pairs. Each pair handles duplicants, solids, liquids and gases separately. Connections stay with the original worlds after a disconnect or reassignment. Disabling teleporters turns off both pairs. Two- and three-player games and existing saves keep their previous setup. All four players should use this version for two pairs.
- 日常交割记录直接收进通知历史。相同来源、类别和内容的重复通知在 30 秒内合并计数，聊天框位置保持不变。
- Routine transfer messages go to notification history. Repeated notices from the same source and category with identical text are counted together within 30 seconds. The chat panel stays in place.
- 打开「聊天」或按 Enter，点右上角「通知历史」查看本次联机最近 100 条通知。公共结算、协作、团队成就与共同存档提示单独显示，不占用聊天记录和未读数。返回聊天时保留草稿。旧版队友发出的纯文本仍按聊天显示。
- Open Chat or press Enter, then select Notification history in the top right to see the last 100 notices in this session. Settlement, assistance, shared achievement and group save notices appear separately without affecting the transcript, unread count or draft. Plain text from older clients stays in chat.
- 一名玩家的交割记录损坏时，暂停与该玩家的交割。聊天、订阅和其他玩家之间的交割可继续。修复原始记录后点「重试」重新核对。
- 货舱装载异常时撤销本次尚未完成的投放，保留原货单。回执文件被占用时自动重试写入，原版存档和回执落盘后才确认。其他路线可以先处理。
- 星球和火箭改派中断后，读取匹配的改派检查点可以按原编号恢复。遇到回档分叉、改派档不匹配或无法安全撤销的场景变化时，请核对存档，必要时重读安全档。
- 「重试」重新核对，「搁置」留待处理。「继续」与「删除」需要二次确认。无法解析的货物可选择保留原始数据。没有可确认的货单时，「删除」只清除提醒，不会删除人员、载具或原始记录。
- A damaged transfer log pauses transfers with the affected player. Chat, subscriptions and transfers between other players can continue. Choose **Retry** after repairing the original record.
- If loading a pod fails, the game rolls back that delivery attempt and keeps its manifest. A locked receipt file is retried without landing the cargo again. Other routes can proceed. Acknowledgements wait for the game save and receipt to reach disk.
- Interrupted asteroid and rocket reassignments can resume from matching checkpoints with the original transfer ID. If the histories disagree or a change cannot be safely undone, check the saves and reload a safe checkpoint when prompted.
- **Retry** checks the record again. **Defer** leaves it for later. **Continue** and **Delete** require confirmation. You can keep the original data for unreadable cargo. Without an identifiable shipment, deleting a warning keeps all crew, vehicles and records.

## V0.3.69 协作邀请、聊天与房主回归 / Invitations, chat and returning hosts

- 需要帮忙时，切到自己经营的星球，打开聊天并点「请求协作」。在线队友各自接受或拒绝，未回应的邀请 2 分钟后失效。接受后请切到邀请中的星球，使用当地科技、材料和复制人施工。双方都需更新。
- 授权只对受邀的星球有效，持续 30 分钟。星球所有者可在聊天中取消请求或结束协作，帮忙的人可退出协作。已下达的工单保留。换线重新配对后需重新邀请。
- 左下联机栏缩短四分之一。房主不在时，已直连的队友可用回车聊天。切换连接时保留本局已显示的消息和未发送的草稿，未送达的消息不会自动重发。
- 三至四人档中，原房主回归时优先接回仍由同局队友保留的 Steam 房间。原房间失效时会另建房间，房间号可能改变。TCP 通过原有配对信息重新核对房主。
- On your own planet, open chat and choose **Request assist**. Online teammates have two minutes to respond individually. After accepting, visit the named planet and use the owner's research, materials and local crew. Both players need this update.
- Access lasts 30 minutes on that planet only. The owner can cancel the request or end assistance. Helpers can leave through chat. Existing orders remain. A new connection requires a fresh invitation.
- The in-game dock is 25% shorter. Connected peers can chat with Enter while the host is away. Messages already shown and unsent drafts stay visible during route changes within this session. Unconfirmed messages are not resent.
- In three- and four-player saves the host first tries to reclaim the Steam lobby retained by verified teammates. A replacement lobby may have a different number. TCP rechecks the original host using the existing pairing.


## V0.3.68 协作建造与成就 / Cooperative construction and achievements

- 双方更新后，切到好友星球，在聊天栏请求协作。获准后用原版建造菜单逐项选材，用原版旋转快捷键调整朝向，按住鼠标拖动铺设管线。使用拆除工具时请检查右下角的图层筛选。
- 建造按目标星球所有者的解锁项目和可用材料核对，由当地复制人施工。访问者不会因此解锁科技。旧版协作仅支持原有基础蓝图。
- 联机面板 → 更多 → 成就。默认互通游戏内已达成的成就。切换到独立后，本席停止收发并隐藏团队结果，恢复互通可再次查看。个人进度、Steam 成就、奖励和剧情触发仍按各自游戏规则处理。
- 房主离线时，左下角的状态也会参考正在通信的好友。过往的交割提醒不会持续覆盖当前核对状态。
- 在游戏内加载存档时，等待正在执行的保存完成，重新绑定新档的联机和传送器。修复已发送货物的存档重新加载时可能出现的空引用。若读档后仍有真实结算差异，请在存档页核对。
- Update both clients. Visit another player’s planet and request assistance in chat. Once approved, select each material in the original build menu, rotate with the usual controls, or drag to lay utilities. Check the layer filter before dismantling.
- The owner checks local research and materials. Local duplicants carry out accepted orders. Visiting a planet grants no research. Older clients retain basic plans only.
- In Multiplayer → More, team achievements are on by default. Solo mode stops sending and receiving and hides team results until re-enabled. Personal progress, Steam achievements, rewards and story triggers remain separate.
- The connection indicator accounts for active peers while the host is away. Past transfer notices no longer mask the current check.
- Loading from a running game waits for pending saves, then rebinds the room and teleporters to the selected save. Fixed a possible null reference when loading a save after sending goods. Review genuine settlement discrepancies in Saves.

## V0.3.67 跨星球协作 / Planet assistance

- 双方更新后，在好友星球的聊天栏点「请求协作」。所有者可在弹窗允许或拒绝，授权最长 30 分钟，随时可用聊天栏撤销。掉线或改派后需重新请求。
- 使用原版工具连续挖掘、批量放置下列七种基础蓝图、取消挖掘与施工、标记拆除或撤销拆除。所有者的复制人负责实际工作。取消也能影响所有者已有的工单。
- 授权只提供目标方的基础建造选项和建材用量。所有者逐格复核位置、科技与用料。协作不会赠送科技或科研进度。
- Update both clients. On a friend's planet, request assistance in chat. The owner can allow or decline in a dialog, and revoke in chat. Access expires after 30 minutes or on disconnect or reassignment.
- Use native tools to drag dig orders, place batches of the seven basic blueprints below, cancel construction or digging, mark buildings for demolition or undo those marks. This includes the owner's existing orders. Local workers do the work.
- The owner checks placement, research and materials per cell. Assistance never grants research points or unlocks.

## V0.3.66 订阅与授权协作试用 / Subscription and assistance preview

- 建材修订版需双方更新。授权后，原版建造菜单显示目标星球可用的基础建材，约每 5 秒更新。只供选材，提交时由所有者复查，不转移库存或解锁材料。
- Both players need the materials fix. After approval, the build menu shows available basic materials on the target planet, refreshed about every five seconds. The owner checks each order again. This does not transfer inventory or unlock resources.

- 接收端按帧处理只读场景。普通物体共用匹配索引，只有同位置同类型重叠时额外分组。缓存只保留清空后的常规容量。
- TCP 换址后，在联机存档的 TCP 连接页输入可信房主的新内网或虚拟局域网 IPv4，点「用原席位码连接此 IP」。未配对或房主重发了席位码时请改用新码。
- 双方使用本版并在线。查看好友星球，打开聊天，点「请求协作」或输入 /assist。所有者核对请求人和世界编号，输入 /allow 编号 或 /deny 编号。单次授权 30 分钟，同一对玩家同一方向只保留一个目标。/revoke 撤销全部授权，回自己星球也可以在聊天框点「撤销全部协作」。掉线、换房或改派需要重新请求。
- 开放原版挖掘和基础蓝图（梯子、塑料梯子、砖块、隔热砖、网格砖、透气砖、储存箱）。采用默认朝向、单材料、优先级 5。所有者检查位置、科技和材料后放置，完成时间取决于当地复制人。沙盒仍只放工单。队列满时请分小批重试。
- Read-only updates are sliced across frames and reuse cleared matching buffers. After a TCP address change, enter the trusted host’s new private IPv4 and select “Use saved seat at this IP”. Use a fresh code if the host replaced the previous seat.
- Both players need this version. View a teammate’s planet and choose Request assist in chat or type /assist. The owner checks the sender and world, then can also type /allow NUMBER or /deny NUMBER. Access lasts up to 30 minutes for one world per direction. Use /revoke to revoke all. Reapply after disconnect, room changes or reassignment.
- Only dig orders, ladders, plastic ladders, standard, insulated, mesh and airflow tiles and storage bins are supported. The owner checks research, location and materials. Orders use a single material, default orientation and priority 5, even in sandbox. Wait for local workers. Retry smaller batches if busy. Other tools remain read-only.

## V0.3.65 订阅接收端分帧处理 / Frame-budgeted subscription updates

- 大型只读星球的场景数据在后台解包，原版对象校验、查找和更新仍在游戏线程分帧执行。没有移除或创建对象时跳过对应等待。
- 每次继续应用前复核订阅归属。可恢复异常仅重试对应星球，不提前确认刷新。手动刷新、存档格式和交割凭据保持不变。
- Large read-only world previews unpack in the background. Validation, matching and updates of game objects run in slices on the game thread. Updates skip unnecessary waits when no objects are removed or created.
- Each slice rechecks ownership. Recoverable failures request a fresh preview for the affected world without acknowledging an incomplete update. Manual refresh, save formats and transfer receipts are unchanged.

## V0.3.64 分区域采集 / Regional capture

- 多人只读订阅按星球、32×32 格区域和图层记录变化。复用符合条件的基础建筑、散落原料和动植物的采集结果。仍检查位置、管网连接和流量等动态数据，复杂设备和扩展物品沿用原有处理。
- 首次订阅和无基准请求重新核对对象。连续复用最多 11 次，超过 60 秒的缓存下次采集时重新核对。交割、存档、订阅选项和网络格式保持不变。
- Multiplayer previews track changes per world, 32×32 region and layer. Eligible structures, loose materials, plants and critters reuse cached data. Position, utility links and flow remain live. Complex equipment and extended items retain the existing capture path.
- Initial and baseline-free requests recheck objects. Cached entries are rechecked after 11 consecutive reuses or 60 seconds, whichever comes first at capture time. Transfers, saves, subscription controls and wire formats are unchanged.

## V0.3.63 分区更新与交割记录 / Regional updates and transfers

- 多人只读订阅按 32×32 格跳过未变化的地形。立即刷新、图层变更、基准丢失和定期核对仍走完整解析。相同请求和基准可共用压缩任务。
- 「存档 → 交割记录」查看最近 256 条本地动态、收发玩家、编号和状态。异常沿用原处理入口。记录仅供查阅，不用于重放货物或替代存档。
- Multiplayer previews skip unchanged 32×32 terrain regions. Manual refreshes, layer changes, missing baselines and periodic checks retain full parsing. Identical requests can share compression.
- Saves → Transfers shows up to 256 local events with participants, IDs and status. Review pending issues through existing controls. The log is informational and cannot recreate cargo or replace a save.

## V0.3.62 Steam 动态切换 / Live Steam failover

- 联机中请求超时会尝试其他可用通道。新版和旧版 P2P 都不通时使用 Lobby。更优通道连续探测成功后，在请求完成时切回。切换沿用原请求编号，重复请求复用响应。
- Stalled requests can move between modern P2P, legacy P2P and Lobby. After repeated successful probes, the client returns to a preferred path between requests. Retries reuse the original sequence and cached response.

## V0.3.61 联机异常隔离 / Multiplayer fault isolation

- 争议星球暂停跨星交割、传送与只读更新。无关玩家可以聊天和使用其他已核实的路线。房主及当事人保留归属裁决、回档和放弃入口。共同保存、改派等需要稳定归属的操作仍需等待。
- 改派或共同保存准备期间超时、解除暂停时，取消本次准备并保留原归属。房主可以暂停后重试。写入已经开始时保留交割记录，等待保存，无法安全完成时请核对安全档。建议所有人同时更新以支持取消回执。
- 好友直连时后台探测房主。TCP 核对房间探测响应，Steam 等待房间身份和通信握手，安全切换前保留好友连接。
- 单个直连、传送器扫描或订阅对象异常优先局部处理。核对提醒支持重试、继续、搁置和删除，继续和删除需再次确认。删除普通提醒不删除人员和载具，也不代替保存确认。

- Disputed worlds suspend transfers, teleportation and read-only updates. Chat and verified routes elsewhere stay available. Ownership decisions remain with the host and claimants. Shared saves and new assignments still require settled ownership.
- A timeout or unpause during preparation cancels that attempt without changing ownership. The host can pause and retry. Once writes begin, keep the transfer record and wait for a durable save. Check safety saves if recovery is needed. Update all players together for cancellation acknowledgements.
- Peer sessions stay available during host discovery. TCP checks the paired probe reply. Steam checks lobby identity and a transport handshake before switching when safe.
- Individual route, teleporter scan and subscription errors are handled locally where possible. Review notices offer Retry, Continue, Defer and Delete. Continue and Delete require confirmation. Removing a notice never removes crew or vehicles or confirms an unsaved transfer.

## V0.3.60 房主离线自动联机 / Automatic peer reconnect

- 好友直连时聊天和连接指示以好友的有效消息计时。只接收请求的玩家显示已连接，主动轮询的玩家显示实际往返时间。
- 三、四人存档中曾经一起联机并保存过有效直连信息的好友，读入各自分档后优先找房主。房主不在线时自动尝试连接同档好友，不用再点好友直连。第一位上线的玩家可以边经营边等待。
- 这是同档玩家间的直连组，不会另设房主。仍按原有席位、分支、星球归属和交割凭据核对。公共资源等原房主回来再结算。选择离线游玩可停止自动连接，一键重连可恢复。
- TCP 需要彼此地址可达，房主返回时使用原地址和席位码。Steam 需要原账号和可用的好友通信，房主上线后根据配对信息及 Steam 好友状态寻找并核对当前房间，等本地保存完成后切换。隐身、好友状态不可见或缺少直连记录时可能仍需邀请。手动切换直连时保留手动返回入口。
- Chat availability follows verified peer traffic while the host is away. Polling players see measured round-trip latency. Responders without a latency sample see Connected.
- In three- and four-player saves, load your own seat as usual. If the original host is away, previously paired guests automatically try to reconnect to each other. The first guest can play while waiting.
- Guests form a peer group without electing a new host. Ownership, branch and delivery checks still apply. Shared settlement waits for the host. Choose offline play to opt out and Reconnect to resume.
- TCP needs reachable peer addresses and the original host address and seat codes. Steam uses the paired account, friend presence and lobby metadata. The automatic group returns after local saves finish. Hidden presence or missing routes may require a new invitation. Manual direct mode still offers manual return.


## V0.3.59 标记、输入法与特殊设施 / Pins, input and world sites

- 在聊天右侧点击“标记”，单击地图标点，长按拖动框选，右键取消。输入法按聊天光标位置定位，窗口缩放后重新计算。更多页显示当前语言模式。网络忙时降频会让复制人动画降低刷新频率，并优先更新当前看的星球，保留手动请求和游戏倍速。
- 本地诊断的“导出提示词”将只读排查步骤复制到剪贴板，并保存到 GalaxyDiagnostics 目录。粘贴给本机智能体，补充故障时间和现象即可。不会自动上传日志。
- 订阅页直接显示各玩家的周期、分档设置和立即刷新按钮。右侧星球列表的玩家名后显示经营、订阅或离线状态。「房间与改派」的在线房间列表也包含自己。好友离线后在本次会话中标明离线，保留最后收到的周期。没有样本时等待同步。周期只用于显示，游戏倍速仍各自独立。
- 按预期负载从左到右选择。暂停订阅保留通信，停止远端画面更新。仅地形更新固体。低负载增加气液、建筑、工单和喷泉。标准增加管线、自动化、剧情设施、物品库存和遗迹。动态增加动植物与 2 Hz 的复制人动画。完整再加温度、病菌，人物动画上限调至 8 Hz。网络忙时可能自动降频。
- 新配置默认使用标准档。原有设置按原开关、频率保留，组合不对应新预设时显示自定义。未请求的普通图层可能保留上次画面。特殊设施仅显示已揭露对象的外观和动画，不运行任务、奖励或物理。建议双方同版。
- Click Pin beside Chat, then click a tile or hold and drag for an area. Right-click cancels. The IME follows the caret. More shows the language setting. Slow link assist prioritizes the current world and reduces remote animation updates without changing local speed or manual requests.
- Diagnostics → Export prompt copies read-only instructions and saves them under GalaxyDiagnostics. Paste them into your local assistant with the incident time and symptoms. No logs are uploaded automatically.
- The subscription tab shows cycles, presets and refresh controls. The asteroid list shows each player’s management, subscription or offline status. The room roster includes you. Offline seats retain the last known cycle for this session. This display never controls anyone's clock.
- Presets run from lower to higher expected load. Paused keeps communication active. Terrain updates solids. Light adds fluids, buildings, errands and geysers. Standard adds networks, machines, goods and relics. Motion adds wildlife, plants and 2 Hz Duplicants. Full adds temperature and germs and raises the animation cap to 8 Hz.
- New profiles default to Standard. Existing layers and timers stay intact, with unmatched combinations shown as Custom. Unrequested layers may retain their previous view. Revealed sites use display-only animations without running quests or rewards. Use matching versions.
- Mod API · Call GalaxyCoop.Native.GalaxyContent.RegisterSiteView(prefabId) on both clients before loading a colony for standalone saved POIs with a native animation controller. This does not register transfer data or scripts.

## V0.3.58 公共结算恢复与水泉显示 / Settlement recovery and geyser views

- 在线搁置公共结算约 15 秒后，双方自动重新核对。临时差异消失时恢复正常，仍有冲突则再次提醒房主。重新核对不会自动批准覆盖。
- 新占领的星球优先请求完整订阅，首次成功接收后可在星球列表中查看，不额外解锁星图。多人模式的建筑订阅可显示已揭露的水泉等喷泉动画，观看端不生成真实喷泉。双方建议使用同版。
- Deferred settlements are checked again after about 15 seconds online. Transient differences can clear automatically. Remaining conflicts return to the host for review. A retry never approves an overwrite.
- Newly claimed worlds request a fresh view and appear in the world list after receipt without revealing extra chart tiles. Multiplayer structure subscriptions display revealed geysers using native animations without running another emitter. Use the same mod version on both ends for these features.

## V0.3.57 游戏版本兼容 / Game build compatibility

- 以本机运行时构建号为准。仅程序集标识不同可直接联机。构建号与 766861 不同或读取失败时，可选择继续联机或保持离线，重新打开联机面板可再决定。本次同意仅在当前游戏进程有效。
- 诊断中分别显示构建号、程序集标识、联机协议、选择及未加载的补丁。单个补丁加载失败时继续安装其余补丁。不同版本的游戏可能无法读档或交割，请备份双方存档。仍需眼冒金星和兼容的联机协议。
- The running game build is checked separately from the assembly ID. A different ID alone is allowed. On an unknown or untested build, choose whether to connect for this session or stay offline. Reopen Multiplayer to reconsider.
- Diagnostics list the build, module ID, protocol, decision and skipped patches. A failed patch does not prevent later patches from loading. Back up both saves first. Save loading and transfers may fail across builds. Spaced Out! and a compatible network protocol are still required.

## V0.3.56 共同开局进度 / Shared setup progress
- 选星和选人时，侧栏显示所有玩家的初始星及确认状态。↔ 标出传送器连接的两名玩家。拖动标题可移动面板。
- 房主可以提前确认自己的名单，也可以沿用原版出发流程。选人确认与选星确认分开计算。
- 按 Enter 后可直接输入，Esc 收起。中文组词期间的回车不发送。Windows 候选框跟随光标，具体显示取决于输入法。
- Press Enter to type and Esc to close the chat panel. Enter during IME composition does not send a message. Windows candidate placement depends on the active IME.
- Both setup screens list every player's starting asteroid and readiness. A ↔ marks each end of the teleporter link. Drag the title to reposition the panel.
- The host can mark their crew ready before launch or proceed as usual. Map and crew confirmations are separate.

## V0.3.55 联机容错 / Connection resilience
- 远端显示、订阅调度、诊断采样等独立重试。Steam 房主信息短暂缺失时保留房间。仍需核对身份和交割凭据。
- Retry display, subscription scheduling and diagnostic tasks independently. Keep the room through brief Steam owner lookup failures. Identity and transfer checks remain in place.

## V0.3.54 公共结算与断线恢复 / Public settlement and reconnect

房主可选择「稍后处理」，在房间页点「重新核对公共结算」返回。等待时可以继续经营、聊天、查看订阅和本地保存。冲突双方的交割与公共结算需等核对完成。采用房主星图资源会丢弃该次冲突的旧公共结算记录，保留各自殖民地和库存。

房主确认后等待好友当前连接的回应，双方分别保存后才报告完成。未完成的选择会随原配对重连继续。记录变化则重新询问。请所有玩家一同升级，旧版副机无法回应新版确认请求。

Choose Review later to keep playing and return via Review public settlement in Room. Local play, chat, read-only views and local saves remain available. Transfers between the affected seats and their public settlement wait for resolution. Choosing host resources discards old conflicting public records and keeps local colonies and inventories.

The host waits for a live response and both local saves before reporting completion. Reconnect with the same pairing to resume a pending choice. Changed records require a new choice. Update every player together. Older guests cannot answer the new confirmation request.

## V0.3.53 读档自动连接 / Auto-connect on load

- 载入有本机配对记录的多人档，核对席位后约 3 秒自动沿用上次的 Steam 或 TCP 连接。房主自动开房，副机自动查找。新电脑、从未配对或记录不可用时先手动建立一次连接。
- 连接期间或在房间中选择「离线游玩」，当前电脑会记住这局游戏中该席位的选择。正常退出游戏不会关闭自动连接。在「存档」点击「一键重连」即可恢复。主动离线不会删除重连记录。
- After loading a paired save, the host reopens the room and guests reconnect over the last Steam or TCP connection after about three seconds. Pair manually once on new machines or if no valid local record exists.
- Choose Play offline to stop automatic connections for this save and seat on this PC. Quitting normally keeps auto-connect enabled. Select Reconnect in Saves to turn it back on.

## V0.3.52 一键重连 / Steam reconnect

- 双方更新后，各自载入同一局的席位档，打开「存档」点击「一键重连」。房主重建的续玩房间会允许 Steam 好友加入，好友无需重发房号或邀请。首次共同开局仍按原流程。建议房主先点。
- 沿用已有重连记录。旧档首次按存档标识查找，成功配对后在本地记录房主。好友状态不可用时尝试原房间，仍可手动邀请或使用房号。多个匹配房间请接受指定邀请。未保存过重连记录的席位需要首次配对。
- Both players should update, load their own save for the same game and choose Reconnect on the Saves tab. Start with the host. Recreated Steam rooms allow friends to join. Initial setup is unchanged.
- Existing reconnect records work without conversion. The client looks up the save among Steam friends, checks the lobby and remembers the host locally on pairing. If discovery is unavailable it tries the saved room. Use an invitation for ambiguous matches or if there is no reconnect record.

## V0.3.51 氧气、食物与复制人通知 / Oxygen, food and duplicant alerts

- 订阅星球的个人诊断不触发本方警报，保留陨石诊断及公共事件。电路及自动化过载按实际线缆位置过滤。
- 氧气日报从本次加载起过滤远端生产和呼吸记录，保留历史日报。制氧设施、食品生产、卫生及医疗检查排除好友设施。观看好友星球时，冷藏检查使用本方有复制人的星球。
- Suppress personal diagnostics on subscribed worlds and keep meteor and shared event alerts. Trace circuit overloads to the affected wire. Exclude peer oxygen sources and breathing from new report entries. Tutorial checks use local facilities and a populated local world when inspecting a teammate's planet. Existing reports are unchanged.

## V0.3.50 星球通知隔离 / Local colony alerts

- 通知栏按星球归属显示建筑缺料等原版对象提醒。切到好友星球时继续显示自己负责的星球通知。相同标题只统计本方来源。改派后重新核对仍有效的通知。
- 保留建筑状态图标、公共消息和联机提醒。缺少可定位来源的全局汇总仍由原版显示。
- Filter world-specific alerts before the game groups them by title. Viewing a teammate’s planet does not switch your alerts. Recheck active alerts after ownership changes. Status icons, shared messages, multiplayer prompts and notices without a known world source remain available.

## V0.3.49 部分在线改派与交割恢复 / Transfers and recovery with absent players

- 改派星球或在轨火箭时，房主、移交者和接收者需在线并暂停。其余人可以离线或继续本地游戏。接收火箭仍需空闲平台。完成后刷新订阅和重连记录。请所有玩家一起更新，尤其是改派含暂存货物的星球时。
- 目标星球的暂存和搁置货物随改派转移。原始数据、交割编号、来源和处理状态保留。打开「更多」管理搁置货物。重试只处理这一笔，继续转入自动还原，搁置保留原状。继续和删除均需二次确认，删除仅丢弃该笔纯货物。处理后请保存。
- 若原版交割档已写完、回执尚未发出，从原来载入的同一份存档进入时自动核对可恢复的交割档。通过模组历史页明确选择的回档优先。无完整存档时不凭临时文件生成实体或签收，重连后由双方已保存的交割记录续传。磁盘持续不可写或世界写入中断时，请先排除存储问题，保留各自存档和 GalaxyFreight 目录。
- The host, sender and recipient pause to reassign a world or orbiting rocket. Other seats can be offline or keep playing locally. Rockets still need a spare pad. Subscriptions and reconnection records refresh after completion. Update all players together.
- Held and unresolved cargo follows its destination world, including raw bytes, original ticket and status. Under More, Retry attempts one shipment, Continue enables automatic restoration, Hold leaves it queued and Delete discards that cargo only. Continue and Delete require confirmation. Save after making changes.
- If a transfer save was flushed before a crash, loading the exact original file checks for a matching recovery checkpoint. Explicit history selections take precedence. A pending file alone never creates objects or confirms delivery. Reconnect to resume from durable records. Keep the saves and GalaxyFreight folder if storage or world writes fail.

## V0.3.48 订阅、扩展内容和本席回档 / Subscriptions, content and local saves

- 自动调节开启时，优先刷新当前观看的星球，轮流处理同一玩家的其他星球。后台策略为降频且使用默认实时周期时，离开三分钟后会进一步降频。首次同步、手动刷新、自定义间隔和按游戏周期计时保留。实时变更按 16 × 16 格和图层组合打包，最早的变更优先。
- 同一帧的相同星球及图层请求共用一次采集。压缩与差量仍按照各连接独立计算。重连首次重新获取完整基准，避免应用错误的回档前版本。
- 扩展模组可以显式注册旧数据读取器。注册内容或通知内容就绪时，重新检查未解析物品。玩家明确搁置的货物仍须手动恢复。没有匹配的物品、组件或格式时保留原记录。
- 存档页按当前世界和本席列出本地备份、交割记录和共同存档。点击分类切换，用左右箭头翻页。离房后双击确认读取，最终载入前重新校验。共同档由房主在共同回档流程中核对。独立历史档允许交割记录不同，回档可能使本地实体和对方已收内容同时存在。
- With adaptive mode enabled, the foreground world gets priority while background worlds rotate. Timed defaults slow further after three minutes away. The live event queue groups nearby changes by layer. Matching readers share capture work and retain individual baselines.
- Local content providers can opt into reading previous revisions. Deferred items retry on registration or notification. Explicitly held shipments stay held.
- Use the category and arrows on Saves to browse local backups, transfer points and group saves. Leave the room to load a local save. Group restore stays host-coordinated. Independent rollback can reintroduce previously transferred entities.

## V0.3.47 观众与交割队列 / Spectators and held shipments

- 房主读入已有多人档并开房。没有本人档的好友从主菜单进房，选「没有本人存档 · 以观众身份等待分配」。房主在「房间与改派」批准空席位。副机载入空席档后，房主用原有改派功能交给对方星球。
- 只发放本次单人转多人时生成、尚未签发的无星球好友档。房主须保留原 Invites 目录。TCP 使用对应席位码。房间没有可用空档时只能等待或使用原有增员流程。请勿把同一份好友档另行交给其他玩家。
- 续玩首轮席位凭证或本地模拟归属对不上时，保留本地进度，转为等待。游戏中收到空档请先保存当前游戏，再按提示载入。多人房间仍最多 4 人。0.3.46 仅支持共有的基础协议，建议所有人使用本版。
- 可辨认的异常货物选「搁置」会把整批原文存入接收方存档，写入后才签收。在「更多」中还原或二次确认删除。删除和恢复后请保存。人员、载具和破损通信片段不能当作普通货物签收。
- 写入失败保留当前交割，自动重试。请保持客户端运行并检查磁盘空间及目录权限。未成功保存时请勿强制退出。临时记录不能单独还原整个存档。
- Join a running host from the menu and request spectator access. The host can issue an unused empty invitation from the original solo split and assign a planet after the guest loads. Keep the Invites folder and use the matching TCP seat code. Never distribute the same save twice. Four participants maximum.
- An unverified initial seat or conflicting local ownership keeps the local save separate. Save your current game before switching to a downloaded seat. Update both peers for visitor support.
- Hold saves the raw shipment before acknowledgment. Restore or confirm deletion in More and save afterward. People, vehicles and unidentified frames are excluded. Disk failures retry while running. Keep the game open and check storage permissions. A pending record is not a full save.

## V0.3.46 异常处理 / Review actions

联机面板显示「待处理」时，可重试、继续、搁置或删除。「继续」与「删除」需二次确认。请先看提示中写明的处理对象。

- 已核对编号、路线和类型的纯货物，即使整批无法拆解，也能继续接收并暂存原始数据。确认删除会放弃整笔纯货物。保存后才签收。真正损坏的内容可能无法还原。
- 只有通信残片时，继续将它保存在 GalaxyFreight/Four/Unparsed 内供排查。删除只放弃残片。都不产生签收，双方仍按原交割记录继续核对。勾选记住后只匹配本次连接同一玩家的完全相同残片。请勿公开原始数据。
- 没有可接收货物的提醒，继续保留进度，删除只清理错误提示。搁置后重新打开联机面板可再次处理。待签收的原交割仍可能占用同一对玩家的线路。
- 未通过身份、归属、版本或分支核对的操作不能执行。写入中断仍需读取安全档。重试时会重新核对或打开对应入口，不替你确认回档。

Retry, Continue, Hold and Delete are available in review prompts. Continue and Delete require confirmation. Check what the prompt refers to.

- Verified cargo-only transfers with unreadable contents can be saved intact or discarded as a whole. A receipt requires a successful save. Corrupt data may never decode.
- For an incomplete message, Continue archives the fragment under GalaxyFreight/Four/Unparsed. Delete discards only that fragment. Neither acknowledges goods. Remember applies only to identical fragments from this peer for this connection. Keep raw files private.
- For notices, Delete clears the alert only. Reopen Multiplayer after Hold. A pending delivery may still occupy its pair. Failed ownership, identity, version or branch checks and interrupted writes require resolution.

## V0.3.45 单项异常处理 / Isolating individual failures

多人房间中，交割数据不完整时打开联机面板查看受影响的玩家。可以先搁置，其他玩家继续收发，稍后点「重试该交割」。如果能识别出独立的异常货物组，仍可选择「继续」暂存或「删除」并二次确认。无法识别边界的数据不会被当作货物签收。

已知边界的实时画面错误、只读星球分片损坏和自动化信号解析异常分别处理。星球画面会请求刷新，异常信号等待后续更新。交割过程中已改动本地世界但未成功保存，仍须按提示恢复安全档。身份、席位、分支和归属异常不能强行确认。

For an incomplete transfer, open Multiplayer to review the affected player. Hold the transfer or retry it later. Other links remain available. Individually identifiable cargo can still be deferred or discarded after confirmation. Unframed data never counts as a receipt.

Read-only snapshots can refresh after a damaged slice. Invalid automation signals wait for the next update. Interrupted writes after local mutation still require safe save recovery. Identity, seat, branch and ownership checks remain mandatory.

## V0.3.44 异常物品暂存 / Deferred cargo

多人纯货物交割不再按对方的物品目录预先拦截。遇到异常，接收方可以重试或搁置。二次确认「继续」后，正常物品照常接收，暂时无法解析的组连同嵌套库存按收到的原始数据写入接收方存档。即使整批都无法解析，也能暂存。安装相应模组并重启读档后会自动尝试还原，也可在「更多」点击「还原暂存物品」。无法还原时仍保留数据。只有确认「删除」才会丢弃整笔纯货物，无法退款。记住处理方式默认关闭。人员和载具不参与货物删除。请勿使用旧版覆盖含暂存物品的存档。

Cargo transfers no longer require matching item catalogues. Retry or hold a shipment, or confirm Continue to receive valid items and store unresolved rows with their serialized contents in your save. Install the required mod and reload to retry automatically, or retry via More. Failed rows remain stored. Confirming Delete discards the entire cargo-only shipment without refund. Remembering a choice is optional. Never resave deferred cargo with an older build.

检测到其他联机模组时可自行决定是否继续。好友直连核对失败后，单独等待 10 秒再尝试建立连接。交割仍须核对身份、归属和存档，保存成功后才签收。

Other networking mods trigger a warning with a choice. Failed direct peer checks retry after ten seconds. Transfers require valid identities, ownership and saves. Receipt follows persistence.

## V0.3.42 核对提醒 / Review options

联机入口出现「待处理」时，打开面板查看原因。多人交割写入前的校验错误可以搁置，处理后再重试原交割。搁置不会签收或删除物资。版本、席位或存档核对失败时，可查看连接选项、存档与恢复或本地诊断。写入中断时请重新读取安全档。关闭提醒不会放行不兼容的数据。

Open multiplayer when the launcher says Review. Hold a failed pre-commit transfer or retry the original after fixing the issue. Holding it does not acknowledge or discard cargo. Check connection settings, saves or diagnostics for seat or protocol conflicts. Reload a safe save after an interrupted write. Dismissing a notice does not accept incompatible data.

## V0.3.41 只读订阅故障隔离 / Read-only subscription recovery

单个建筑、物品、复制人外观或火箭预览异常时，跳过受影响的显示并限频提示。星球数据无法解码时重新请求。异常聊天和延迟样本可单独忽略。实际交割仍须完整还原，数据帧损坏和归属冲突仍受保护。

A failed object or crew preview is skipped with a rate-limited warning. A damaged view triggers a fresh subscription. Invalid chat and latency samples can be ignored independently. Actual handovers still require complete data and valid ownership.

## V0.3.40 物品显示与交割

金属矿电池等物品按实际制作材质同步。只读星球出现异常物品时，跳过该物品并限频提示。若实时场景包无法解码，重新请求对应星球。实际交割仍需接收方能还原货物，避免错误签收。

Items such as metal ore power banks retain the material used to make them. Invalid display items are skipped with a rate-limited warning. A failed live scene decode requests a refresh for the affected world. Deliveries still require a valid payload before acceptance.

## 连接状态

多人存档进入游戏后，联机面板顶部显示通道和往返延迟。收、发为最近约 2 秒的房主通道业务速率。房主看合计，副机看与房主之间的流量。大订阅分批传输，聊天和交割优先。

## Steam 房间号和邀请

房主先点「创建 Steam 房间」。默认仅限邀请。需要绕过聊天邀请时，点「开放好友并复制房号」，把数字发给好友。此操作允许 Steam 好友和受邀者加入，不公开列出。房间关闭后号码失效，重新建房请重新复制。

好友在联机大厅或续玩档的「房间与改派」中选择「Steam 房间号」，粘贴后点「加入 Steam 房间」。原来的邀请和 TCP 连接仍可用。房号不能代替 TCP 席位码。续玩请读取同一局自己的存档。

进入房间后，房间消息和 P2P 探测并行。房间消息先核对连接。显示「房间握手成功，等待 P2P」说明已收到房主确认，游戏通信仍在测试。新版 Steam 会话报告失败或等待约 3 秒仍无有效回复时，多人房间会同时测试旧版 P2P。先收到有效回复的通道承载本次连接，使用旧版时会在好友端等待开局处显示「旧版 P2P」。两种 P2P 都未连通时，约第 10 秒开始尝试 Lobby 房间消息。看到「Lobby 备用」表示已选中该通道。该通道会加密、分片、确认并重传数据，速度可能较慢。房间内可混用三种通道。双方都需升级才能使用备用通道。持续失败时请在双方离房前分别导出连接诊断，并注明谁是房主。

## 断线后继续游戏

- 所有人更新到 0.3.47。各自读入同一局、原席位的存档。选「存档 → 一键重连」优先找原房间。房主重建了 Steam 房间时，使用新邀请。
- 三、四人档中，已交换直连信息的好友可以在「房间与改派」切换到好友直连。主动切换时，请其他好友也切换。收到邀请后可直接选择「接受邀请并切换」。需要返回旧房间时点「返回原房间」。切换前等当前写档结束。
- 等待响应时本地游戏继续。临时网络故障自动重试，原房间重试间隔从 2 秒逐步延长到 20 秒，不限制次数。进入 Steam 房间后的连接探测每 30 秒重试一轮。点击「离开房间」停止重试并独自经营。退出游戏后不在后台重连。
- 传输中断期间，必须在线确认的交割、改派和共同存档等待相关玩家恢复。旧 Steam 房间已经关闭时，需要房主邀请加入新房间。账号、版本、存档或实际归属不符时按提示核对。
- 交割凭据缺失时按所选存档补建。只有分支编号变化且本地星球归属相符时，沿用本地进度，刷新订阅副本。真实归属冲突仍需处理，不能让同一星球由两端同时经营。
- 公共结算冲突时，房主在「房间与改派」核对玩家并确认使用房主公共资源。旧分支的公共结算不重放，不覆盖殖民地或本地库存。各自回档可能产生两份实体，或导致某些物资缺失，不自动追缴或补发。
- 新发出的载人交割为复制人和火箭分配新身份，火箭名附带八位短码。重发同一笔沿用原包。极少数编号冲突由接收方在房间页决定是否覆盖编号，旧实体会保留。

## 核对版本及存档

联机面板底部显示运行版本与存档模式。旧版双人档可直接续玩，无须点击“升级多人”。房间与改派页可查看归属，更多页集中显示打印周期、剧情和本地诊断。请勿同时启用本地版和同名工坊版。

## 开局与扩展内容

- 选星和选人侧栏可拖动或收起。按当前有效名单确认，允许每个玩家人数不同。确认后若继续修改，请重新确认。通信包和存档仍有容量限制。
- 角色、特质、物品按游戏中已注册的定义识别。请双方准备好存档需要的模组和 DLC。V0.3.28 增加模组存档组件与多仓物品支持，按组件结构与仓位名称核对。各自可以使用不同的本地模组。只读订阅遇到缺失的物品会跳过显示并记录日志。无法解析的纯货物由接收方决定如何处理。传送器按通道独立保留。
- CGM 不再阻止启动联机。可以先用 CGM 创建单人档，再用已有存档转换功能。保留原档及所需依赖。

## 本地诊断

在联机大厅或更多页打开「本地诊断」，可复制日志目录和导出报告。每约 5 秒采样一次，检查已加载的模组 DLL 和本模组描述文件。游戏文档目录 GalaxyDiagnostics 下轮换保留 session.log 和 previous.log。文件哈希只比较本次启动后的磁盘变化。房主通道字节数不含全部玩家间直连和 Steam 底层流量。日志保存在本机，不自动上传。
## V0.3.26 联机面板与共同存档

- 所有人更新至同一版本。进入殖民地后按 Enter 展开聊天，再按 Enter 发送，Esc 收起。鼠标悬停在常用操作上查看说明。
- 订阅页调整刷新频率。存档页管理本地档、离线重连与共同存档。房间与改派页管理连接，房主建房后可从左下角「改派归属」进入。更多页设置打印周期、查看剧情和导出诊断。
- 共同存档需要全部成员在线。房主发起后每人暂停自己的游戏，等待交割结束。60 秒内就绪后自动保存，核对双方显示的安全档编号。超时请重新发起。
- 原版手动保存和自动保存均可使用。「备份我的进度」只为自己创建一份本地安全档。队友复制人保留只读动画，不显示自制属性卡。

## V0.3.25 Steam 邀请与连接诊断

- 双方退出游戏后更新同一版本。使用本地版时在游戏 Mod 菜单禁用同名工坊版，启用本地 Galaxy Together，重启游戏并确认面板版本。
- 双方先到主菜单，一人建 Steam 房间，另一人收到游戏内邀请后点击「接受邀请」。邀请保留三分钟，仅保留最近一条。若已在其他房间请先离房。Steam 必须将邀请送达游戏，Mod 无法修改 Steam 聊天按钮。
- 好友进入大厅后可查看 Steam 成员数量、探测次数和倒计时。首次握手每轮 15 秒，共三轮。超时后可点「重新测试连接」，无需反复离房。房主面板已加入人数仍以游戏登记人数为准。
- 排查时双方在主菜单联机大厅点击「导出连接诊断」。文件名为 GalaxyDiag-*.txt，默认在桌面。无桌面目录时写到游戏日志目录。包含近期连接事件、UTC、相对时间、房间及成员摘要、网络状态和错误码。没有昵称、完整账号、IP、房间码或存档数据，不自动上传。请在退出游戏前导出，核对同轮房间摘要。
- 反向邀请缺失时先保持双方游戏运行，双方各导出一份。若收件端没有 invite 记录，仍需区分 Steam 未送达、游戏回调未触发等情况。

## V0.3.24 跨星球目标核对

- 同局玩家全部更新后，用各自原有的配对档续玩。仅对联机档启用目标保护。
- 火箭降落时核对轨道和平台所在星球。平台引用指向别的星球时保留在轨，请重新选择平台。紧急弃船使用原火箭的发射记录，逃生目的地仍由原版决定。
- 星际发射器保留发射目标。到达时发现目标缓存丢失，按可信航线恢复。记录冲突时暂停该次运输，请核对双方安全档，勿重复发射同一批货物。
- 同一玩家接管传送器两端时支持双向本地传送。改派给不同玩家后，重新绑定本地接收仓并使用联机交割。
- 仅本方可用打印舱参与打印计时。失去全部本地打印舱时保留剩余时间，恢复后继续。原有标准和按人数延长两种周期设置均保留。

## V0.3.23 特殊事件和故事特质

- 联机双方请更新到同一版本。继续使用各自的配对档，无需重新生成星图。
- 在联机档中，普通陨石雨的背景位置和陨石生成间隔采用事件目标星球的边界和宽度，难度和投放计算仍由游戏处理。
- 地热设施发现时只揭示本星球的控制器和喷口。Minnow 仅统计当前任务所属星球的进度，并在当地寻找下一个任务点。
- 故事完成镜头和纪念品按故事所属星球核对。仅观看好友星球时，不会代替好友完成故事。原有故事分布和奖励内容保持不变。

## V0.3.22 初始星球、席位和灾星航线

- 所有玩家更新后重启。全员在右侧核对自己和队友的起始星。更换已确认的初始星时，先取消确认，重新选择后再确认。副机选人页会显示自己确认的初始星类型。进游戏后星球可能有不同的随机名称。
- 联机分档沿用双方确认时的星球类型和席位顺序。如果选人页、生成结果或分配消息不匹配，停止对应流程，不自动改派星球。
- 修复史前星球作为附加初始星时，灾星航线指向主星导致首次同步中断的问题。对旧初始档，仅在事件确实属于该初始星、尚无联机事件编号且航线与落点均为默认主星时尝试修正。双方请先读取各自同一局的存档再重连。不会通过调换 P1、P2 来修复旧档。

- 订阅史前星球时会按母株和分枝的顺序还原藤蔓，避免首次订阅后因分枝缺少母株而报错。

## V0.3.21 建房后开局或续玩

- 联机双方请一起更新并重启游戏。共同开局仍由房主邀请好友，等人到齐点「开始游戏」。
- 续玩 Galaxy4 存档时，房主可以先建房再收起面板，直接从主菜单读取自己的 P1 档。已进房的好友留在主菜单，收到提示后，收起面板并读取自己对应的最新档。也可先读档再建房邀请。
- 例如，房主读取 Galaxy4-xxxxxxxxxxxx-P1，双人档的好友应读取同编号的 P2。多人档会优先提示本机有重连记录的席位，无法唯一确定时显示范围。请核对原来的席位，不要复制房主档，也不要按这次进房顺序选档。TCP 请使用对应席位码。核对完成后自动连接。
- 提示只标明应读的档。系统不会替你选择其他人的档，也不会在续玩时重新分配人员。旧版双人配对档仍先读本机档再连接。
- 退回主菜单后可换成好友身份加入。右上角的名字、「房主」和「我」按当前档的席位显示。昵称只影响显示，不改变星球归属。
- 同一个游戏进程里若加载了 ONI Together 或 ONI Multiplayer，请停用冲突项目再重启。检测只看已加载的程序集，不会修改你的模组列表。

## V0.3.20 TCP 席位码输入修复

- 主菜单及读档后的房间页均可在「我的席位码」旁点「粘贴席位码」，或在框内输入。请单独复制房主分给你的席位码，地址填入左侧的房主 IP。
- 修复部分客户端绘制席位码时出现 Method not found、加入按钮消失的问题。旧双人档的房间码输入也已改用兼容控件，默认隐藏内容。

## V0.3.19 读档与重连

- 读取自己的多人档后，联机面板会显示当前核对步骤。超过 20 秒会提示超时，游戏暂停时也计时。临时等待条件就绪后自动继续，可以收起面板。
- 点「重新核对」会再次检查当前读入的本地存档，不用等待好友上线。核对通过后，在「存档」页点「一键重连」。重新核对不会重新分档、回档或变更星球归属。
- 如果提示席位、殖民地编号或星球归属不符，先确认读取的是本人的存档。持续失败时请保留当前存档和 Player.log，核对本人最新安全档。不要用好友档覆盖自己的进度。

## V0.3.18 打印周期和暂不分配星球

- 载入联机档，打开「联机 → 房间」。房主可以在「标准」和「按人数延长」之间切换，好友能查看当前规则。旧配对档在「房间与订阅」中设置。所有玩家使用同一版本。
- 默认按存档席位数延长，2、3、4 人档分别为原版的 2、3、4 倍。离线或暂无所属星球的席位仍计入。标准模式使用原版间隔。切换保留本地进度百分比，已就绪的批次保持就绪。各自随游戏保存，离线先用自己的上次记录，连接房主后跟随房主。不会改动未分档的单人游戏。
- 从单人存档进入「联机 → 多人分档 2–4 人」，点「+ 暂不分配」增加一位没有星球的好友。可以同时选有复制人的星球分给其他人。生成独立档时房主留一颗有人的星球。房主读本人的新档，通过「打开好友档目录」给每名好友各发一份对应的席位档，原档保留。原有「转双人」直接邀请流程仍要求选择有人的星球。
- 在统一多人档「改派」页，房主可让玩家交出最后一颗星球，也可把有人经营的星球交给暂无星球的玩家。所有参与者在线、暂停并完成在途事务后改派。接收人和原经营者按面板提示保存、重新组房。没有星球仍可加入、聊天和只读查看。全新共同开局各有一颗星球，可以选择同一种类型。

## V0.3.17 观看好友星球时的实时变化

进入统一大厅的多人档，打开「联机 → 订阅」。在默认设置或单颗星球中切换「实时事件」，保存后用原版切星界面观看好友星球。所有玩家需要相同版本。V0.3.16 已保存的设置继续生效，新的实时事件开关默认打开。

- 「随间隔」即之前的「跟随」，采用下方填写的刷新间隔。选择 30 现实秒时，随间隔的建筑每 30 秒校正一次。物品单独选 5 秒时每 5 秒校正一次。「手动」及跟随「仅手动」的项目不收自动变化。人物动画另按 Hz 更新。
- 实时事件只作用于正在查看的已发现好友星球。按对应的已启用图层接收挖通地形、施工蓝图、建成及拆除、散落物、取走和入库变化。查看库存需同时订阅建筑和物品。看地形变化建议同时开启固体、气体与液体。
- 事件按变化格合并。持续变化可能只显示最新结果，掉落物在被搬走与送达之间没有独立手持物动画。未观看时仍使用设定的后台频率。遇到突发大量变化或单格过大时请求常规订阅校正，手动项保持手动。
- 保留原有星球模拟权、只读限制和交割账本。旧双人配对协议不使用实时事件。

## V0.3.16 自定义分级订阅

请全员更新为同一版本，照常读取各自的分档。在统一大厅的多人游戏里打开「联机 → 订阅」。

1. 左右箭头可切换「默认设置」和具体星球。默认项适用于没有单独设置的远端星球。选中单颗星球保存后可随时点「跟随默认」。设置按本机、联机档和席位保存，原版存档不含这些偏好。
2. 四个预设只调整内容与动画频率。极简停止地表刷新，仍同步必要的联机信息。低负载保留地形、气液、建筑与工单。标准增加管线、物品、动植物和复制人画面。完整再增加地格温度与病菌。仅切换预设不会清空已有副本。
3. 开关旁的频率按钮依次切换跟随、5/10/30/60/120/300 秒和手动。跟随使用下方填写的 5–3600 现实秒、1–100 本地游戏周期或仅手动。后台支持原频率、间隔四倍或只在观看时刷新。复制人动画只在观看时传送，可关闭或选择 2、5、8、15 Hz，实际速率受网络和帧率影响。
4. 温度和病菌需读取所选地形。物品含地面散料，若同时开启建筑，读取库存时会带上承载它们的建筑。管中物资随管线读取。关闭后保留最后一次画面，旧数据可能与现场不同。正在传输的一次更新可以完成。人物离开视角即撤下。
5. 「保存设置」应用本机偏好。「保存并立即订阅」还会请求目标的最新已选内容。「立即刷新全部」按每颗星球各自的设置请求一次，包括手动项。面板显示近期场景和人物有效接收量以及本机上次发布的主线程采集耗时。
6. 交割仍用原有完整数据、落盘和确认流程，联机身份、公共事务、载具与舱室信息独立于地表选项。极简不会取消所有权检查或使远端可操作。旧双人配对档继续用原来的订阅周期和手动按钮，可按下文升级至统一大厅。

## V0.3.15 远端复制人只读动画

- 所有玩家使用同一版本。在统一大厅的 2 至 4 人分档中，联机后用原版星球列表切换到已发现的好友星球即可查看。切回本地后停止请求。无需修改订阅周期，也无需重新生成已配好的多人档。
- 远端人物使用游戏自带的角色动作和换装图层。人物的方向、位置和动作进度由经营者发送。即使自己按了暂停也可以看好友活动。经营者暂停后，画面停在对方最后的姿势。
- 画面里的复制人不能选中、接任务或交互，不进人口统计，不写入存档。人名标签、状态气泡、语音口型、手持物独立特效及舱内面板不在这版的显示范围。地图建筑和物品仍按原来的订阅计划刷新，动作有时会先于地形更新。
- 初次切星会分批加载衣着和动作，拥堵时可能跳帧。离开视角、失去连接或转移归属时撤下临时人物。旧双人配对协议继续使用原有订阅方式。

## V0.3.14 单人档分给多人后首次读档

- 已生成独立档时，各自可以单独读档。房主在原版「载入游戏」中选本次生成的 `Galaxy4-…-P1`。如果「继续游戏」显示的是这份档，也可以直接继续。
- 已有分档可直接使用。新版会在读档时清理分给其他玩家后失效的火箭乘员引用。先另存一次，确认正常后再继续使用。不要把房主档发给所有好友。
- 好友各自使用原来对应的席位档，所有人更新到同一版本后再联机。

## V0.3.13 统一联机大厅

1. 每位玩家都安装相同版本。主菜单点「联机 → 联机大厅」，可先填写并保存昵称。
2. 房主创建 Steam 房间并邀请好友，或创建 TCP 房间，把能连通的房主 IP 和不同的席位码分别发给好友。好友接受 Steam 邀请或在大厅输入 IP 和席位码。邀请可以不按顺序使用。
3. 房间共四个位置，包含房主。等所有要参加的好友都显示已连接，核对「开始游戏」按钮上的人数再点击。只要有一位好友加入就可以开始，无需等待满员。未加入的邀请不占用开局星球。刚掉线的 TCP 好友可能需要约 3 秒才会被判定离线。
4. 确认后进入原版新游戏流程。按实际人数计算共有 DLC、初始星球、选人组数和打印周期。所有人均需启用眼冒金星。已开始选星后如需更换本次开局名单，回主菜单重建房间。
5. 续玩时先各自读取对应的本机存档，再到联机面板重连。旧双人档沿用原配对方式，升级多人仍需双方同意。已有多人档按存档登记人数运行，好友暂时离线不改变存档人数。新增玩家使用存档内的「改派」功能。

## V0.3.12-ui.1 联机界面与玩家昵称

- 进入主菜单的「联机 → 联机大厅」，在「我的昵称」中输入姓名，点「保存昵称」后建房或加入。每人使用相同版本。继续已有多人档时，先读入本机最新进度，再打开「房间」页。需要改名时，请在建房或重连前保存昵称。
- 未设置昵称时优先显示 Steam 昵称，使用 TCP 时也一样。无法取得昵称时显示房主或好友代称。每个昵称最多 16 个字符，短标签会省略长名称，同名加数字后缀。名字只用于显示，内部席位和存档文件名保持原样。
- 多人开局、聊天、星球归属、改派和重连页显示玩家名字。存档保存上次已知的昵称。原双人游戏在读取配对档后自动显示对应的联机操作。订阅页的刷新设置仅影响本机。
- 个人设置保存到本机游戏资料目录下的 GalaxyNickname.txt。更新后全员先通过房主联机一次，以刷新直连记录。

## V0.3.12 房主在线时优先直连

1. 所有人安装同一版本，通过原来的 Steam 邀请或 TCP 席位加入。进入多人存档后，打开「联机 → 房间」查看每位在线好友的线路。只有房主和一名好友时，两人已直接相连。
2. 好友之间自动尝试直连。显示「房主中转」时可以照常操作，连接恢复后会自动切回，无需离房、重新发射或再次下单。TCP 直连使用下方列出的局域网端口。好友间无法互通时，只要各自能连接房主，就可以中转。
3. 星球订阅、聊天、自动化和交割走各自的线路。房主仍协调席位、公共星图、归属裁决和共同安全档。切换线路不会替代交割保存。看到版本、存档或交割核对异常时，先按面板提示解决。
4. 房主离线后，已配对的好友仍按下方规则直连。更新版本后需先在房主在线时重新配对一次，才可使用本版的无房主重连记录。

## V0.3.11 房主不在时重新加入

1. 每个人安装同版。更新后先通过房主进一次原多人档，与要直连的好友同时在线，等订阅和交割配对完成。从 V0.3.11 起保存直连记录。
2. 房主不在时，读入自己的最新进度，在「联机 → 房间」点「无房主 · 好友直连」。上次已经处于直连时也可点「一键重连」。其他好友也可按此方式先后加入。原房主没有上线也能恢复此前配对的好友连接。
3. 等「可交割」列出目标玩家再发送。断线后程序会尝试重新握手，旧连接可能保留约 30 秒。已离站的交易按原编号继续，勿重新发射、复制载荷或手动替换交割档。缺席席位的公共数据仍留待房主核算。
4. 直连记录留在本机 GalaxyFreight/Reconnect 目录，含私人连接凭据。不要单独发送给好友。换机、变更内网地址、版本更新、记录损坏、Steam 账号改变或存档分支不同，需要先恢复正确档和账号，必要时找原房主重新配对。此功能不允许未配对玩家自行加入。
5. 原房主用原地址和原码重开 TCP 房间后，直连成员会自动切回。Steam 则由原房主邀请。好友网络必须相互可达，端口和公共数据规则见下文。

## V0.3.10 房主离线后继续联机

1. 全员更新，先用原来的 Steam 邀请或 TCP 席位进入同一多人房间。至少两名好友在房主退出前要同时在线，完成订阅与配对。若正在改派、恢复或处理占领冲突，先完成该操作。
2. 房主离开后，其他人留在游戏里。打开「联机 → 房间」，等「好友直连」列出可交割的席位。继续用原版工具运输。只向在线且已核对的目标发送，勿重复发射。每人仍保存自己的最新进度。
3. TCP 要求好友之间的内网或虚拟局域网地址互通。P2 接听来自 P3、P4 的 TCP 39781、39782，P3 接听来自 P4 的 39784。只在直连期间开启必要的监听。无法互通时继续本地经营，等房主回来。请勿把这些端口开放至公网。
4. TCP 房主读本人最新档并点「一键重连」，同地址、同席位码的好友将自动切回。若地址或席位码改变，先退出直连，使用新信息加入。Steam 由原房主重开房间并重新邀请。Steam 直连需要各自账号保持在线，跨账号实测待完成。
5. 直连不选举新房主。可再生矿点、待核算漂浮物和文物仍走原离线规则。公共事件由原房主恢复后处理。暂不开放新占领的未登记星球交割、整星改派及全员回档。重启后优先使用 V0.3.11 保存的本机直连记录。

## V0.3.9 错峰联机和离线结算

- 全员更新后，分别读自己的最新进度，用原席位重连。房主在线时，参与交割的双方等到完成配对和订阅即可交易。缺席的玩家无需提前进房。尚未解决的占领冲突、异常恢复和整星改派仍会限制交割。
- 离线时可以继续经营并开采可再生矿点。按实际游玩时间再生，重叠时段只算一次，全部退出期间不再生。各自开采量都要扣除，超采量抵扣后续再生。请保持电脑时钟准确。
- 新占领的星球会等待其他席位报告。已登记的星球若遇到迟到的重复占领，房主只能保留原所有者，原所有者无需在线。冲突方选择回档，或确认清退本地该星人员、载具和库存后改为订阅。尚未登记的冲突仍由房主决定。
- 若提示离线采矿记录超限，保留本席原存档，停止跨星球操作。没有取消消息大小限制。全员安全档轮换和共同恢复仍需全员到齐。

## V0.3.8 载人交割和改派中断

- 每位玩家都要更新到相同版本。载人火箭、复制人传送中断后，按下方步骤读本席存档并重连。未收到的按原编号继续发送，已经落盘的只补确认。不要再指派或发射一次。
- 星球或在轨火箭改派中断后，先保留本机 GalaxyFreight 目录。每人从原版读档读取对应的 Galaxy-Four-Assigned 档。如果读入的是这次改派前自动建立的 Galaxy-Four-BeforeAssignment 档，系统会尝试定位同一笔改派后的本席档。仅有相同时间或相似文件名不足以自动选择。
- 重新进入房间后保持暂停。所有原席位都上线、各自已载入同一笔改派后的有效存档，并且归属、分支和交割记录全部匹配时，会自动补确认并继续当前游戏。此时无需点击「确认共同回档」。等到提示补齐确认后，再正常保存。
- 如果接收方还没有保存、某席缺档、交割记录冲突或已经有人批准共同回档，按安全存档页提示核对共同历史。不要删除锁定记录或用其他玩家的存档替换自己这一份。

## 交割中断后怎样继续

1. 所有人使用相同版本。异常退出的人先从原版读档界面读取本席最近一次正常存档。若选中的旧档与后续交割属于同一进度，系统会提示已恢复本席最新交割进度。照常重连，等待收货确认，不要重新发射同一批货。
2. 若提示进度不符，先离房，打开「联机 → 安全存档 → 重新核对」。本页列出最多五份与当前各路交割相符的存档。按时间、类型、对方席位和交割编号前八位核对，再点「读取此档」并确认。只有最新交割进度相同的档案才能直接读。更早的普通经营进度仍可能丢失。
3. 如果没有可用的本席档，或上次星球、火箭改派中断，请让房主发起「匹配全员历史档」。每人核对恢复批次后确认。没有一致的进度时会停止跨星操作，不要删除交割记录强行继续。
4. 「复制存档位置」复制本席安全档目录。其上两级是 GalaxyFreight/Four，History 保存本席副本及发射、投放、传送前的准备档，Journal 和 Transit 保存交割原档和备用档，Groups 保存共同档。容量按这些目录内本席 .sav 文件计算。交割列表中的数量按批次统计，含公共事件或资源结算。「已清理」是本次进档后已轮换的批次数。
5. 离线时保留多人自动档。全员重新上线、订阅就绪、交割结清后，当前归属和分支下通常保留本席最近 8 份、每名交易对象最近 3 个交割点。共同历史单独轮换，通常保留 12 份。正在使用、仍有引用、校验异常或旧版无凭据的文件可能额外保留。请预留磁盘空间。不要手动删除或单独搬走 .head、.point、.match 或 .ok 文件。

## 旧双人档升级、续玩与恢复

- 两人都更新到同一版本，各自载入同一对进度后按原配对联机。等待交割、离线采矿和订阅结算完毕。房主点「存档与恢复 → 升级多人」，好友点「同意升级多人」。双方等到都出现「读取新档」再读取。原双人档及其共同回档点保留。新房间从两席开始，在「改派 → + 新玩家」逐次增至三人或四人。不能把旧档的一方单独升级后与另一方旧档混用。
- 多人档的「房间」页可以一键重连。TCP 房主点「一键重连」沿用原码，好友沿用已保存的地址和席位。更换地址、重新创建 TCP 房间或迁移电脑后，请重新填写。Steam 原房间仍在时可重试，重建房间后须重新邀请。断网时最多自动重试 12 次，点倒计时可停止。主动离房不会触发自动重连。不要向其他人发送 GalaxyFreight/Reconnect 目录。
- 「安全存档 → 匹配全员历史档」自动推荐一组相容的进度。新版独立档可以来自不同保存时间，各席档号可能不同，请核对相同的恢复批次号。若某席档案缺失、交割记录不符或文件损坏，系统跳过该组合。归属改派前后的不同分支优先用共同档。全员确认前不会执行回档。
- 订阅有基准时只发送变化，缺基准、超缓存或差量不合算时发送当前发布者的完整订阅内容。其他玩家的太空舱仅在已探索的星图范围内显示，仍然只读。

## 多人共同开局

1. 全员安装相同版本，启用眼冒金星，关闭重复的旧版联机包。新开局选择「联机大厅」。续玩旧双人档时直接各自读档。
2. Steam 由房主开房邀请。TCP 由房主把对应席位码分别私发给好友，好友输入房主 IPv4 和完整席位码。使用 39771 至 39773 端口，建议使用局域网或可信虚拟局域网。
3. 好友到齐后，房主核对人数并在大厅点「开始游戏」。每人选择初始星，可选同种星球，间距至少三格。故事特质默认关闭，启用后按种子随机分配到各初始星，同一项不重复。
4. 两人或三人需要传送器时，在选星面板开启，选择两位玩家，默认为房主和第一位好友。四人默认开启两组，选定第一组后，另两人自动成组。修改后重新确认。每人在原版界面选人，等待自动载入本席独立档。
5. 两端按原版激活相应设施，连接气管、液管、运输轨道，复制人使用原版传送门。跨玩家发送使用双方存档确认，接收箱满或对端掉线时等待，重连后自动恢复。已在途的一笔沿用原编号。传输受存档速度和至少四秒的发送间隔影响。旧图不会补建缺失的设施。

## 从已有地图增加玩家

- 单人档暂停后，在联机面板选择「多人分档 2–4 人」，按顺序选择分给好友的星球，点击「生成独立档」。每席至少一颗有复制人的星球，房主保留其余已发现星球。原单人档保留。房主读取新生成的 P1 档。
- 通过多人入口创建的两人或三人档可逐次增加玩家。原有成员全员在线，暂停并等交割完成。房主打开「改派」，选「+ 新玩家」，选房主名下有地面复制人的已登记附属星球。不能直接分出原有初始星。先创建增员前共同档，再为各席生成新档。完成后原有成员点击「读取我的增员档」。
- 两种方式都需要房主点「打开好友档目录」，把对应席位文件单独发给该玩家。目录位于游戏用户目录下的 GalaxyFreight/Four/Invites。朋友将自己的文件放入本地 save_files 下的独立文件夹，用原版读档后加入房主新建的房间。已有地图需要相同的 DLC 配置。不要混用增员前后存档，不要把房主档发给好友。
- 续玩时可以有成员缺席。缺席者的星球保持上一次订阅，跨席交割须双方在线，组房和转发仍需房主。改派、增员和共同回档需要档内所有人到齐。独自游玩无需开房。

## 多人续玩

- 用原版暂停和倍速控制本地殖民地。打印舱按存档登记人数的倍数计时，掉线不变。原版切星查看其他玩家的星球时，建筑、物品、动植物和地形来自所属玩家，远端复制人不加载，不能操作。
- 在「星球与订阅」选择每隔几秒、几个本地周期或仅手动，点「应用」。点击「手动订阅」可立即请求。正在应用订阅时请稍候再保存。
- 每人独立用原版保存并退出。续玩时各自先读最新的本席 Galaxy4 档。房主打开「房间与重连」重建房间。TCP 可用一键重连，另建新房时使用新的对应席位码和房主 IP，Steam 由房主再次邀请。房主关闭房间后，其他玩家可以继续本地经营，远端停在上次收到的状态。退出后立即重入同一个房间可能需要等待 30 秒。
- 切勿拿好友的档覆盖自己的档。共同编号、星球顺序、内容包或席位不符会拒绝连接。已订阅过的存档分支发生冲突时，请读取相符的最新本地档。多人档不使用双人安全档匹配器。

## 多人运输与恢复

1. 全员先更新到同一版。升级前各自备份存档及 GalaxyFreight。可继续使用 V0.3.1 至 V0.3.4 的四人独立档。让房主和交割双方保持联机，等目标星球完成首次订阅。使用原版发射器、火箭平台或着陆舱。找不到刚建的平台时先手动订阅一次。
2. 火箭交割前需要确认目标平台。平台不可用时先留在轨道，已经离站保存的载具等待原平台恢复。不要重复发射。货物和人员随载具交割，交割过程中不要强制退出游戏。
3. 有乘员的交割完成后，只有双方分别从自己缺少、对方已有的内容中随机取得最多一项已完成科技和一个已探索格。两类独立抽取，没有候选时跳过。科研进度不共享，单纯运输物资没有奖励。
4. 出现断线时先保留各自最新 .sav。交割保存会产生 Galaxy-Four-P 开头的本地检查点。重连按各自本机最新存档继续，保留文档目录 Klei/OxygenNotIncluded/GalaxyFreight/Four 内的 .head 文件。请勿单方面回档、删除交割记录或使用好友的档替换自己的档。若提示分叉，优先读回提示的本机交割检查点或其后保存的本机档。
5. 载具包沿用双人版 16 MiB 限制，特殊物品与太空员舱沿用双人版限制，派遣太空员前请卸下穿戴装备。

## 多人共同安全档

1. 全员都进档后暂停，等订阅和交割完成。房主打开「安全存档」点「保存全员共同档」。各席分别写自己的原版存档。每次改派星球或在轨火箭，也会在改派前后分别留档。建议升级后先创建一轮，原来单独保存的各席档案没有共同编号。
2. 要共同回档时，先各自读入本席存档，在房间页重新联机。房主暂停后点「匹配全员历史档」。检测到未完成的改派会自动进入匹配，暂停保存和跨星操作。找不到档案时保留原始文件和整个 GalaxyFreight 文件夹，检查房间、席位和备份。不要手工删除交割记录。
3. 房主看到的首选项是按房主保存次序最新、全员都通过校验的共同档。房主可以在任何人确认前选更早的一轮。请大家先核对恢复批次，尤其留意损坏后跳过的进度。每人点「确认共同回档」，全员都确认后各点「读取共同安全档」，再重建房间。回档后会用新分支继续，所选时间点以后的人员、货物和进度都随本次回档撤销。
4. 若读档途中又断线，请全员重新进房匹配同一轮，切勿单独重复发射。确认前可在「房间」断开连接。改派或恢复未完成的席位仍然受保护。
5. 共同副本位于文档目录 Klei/OxygenNotIncluded/GalaxyFreight/Four/Groups 的本席子目录。完成共同保存或改派后通常保留最近 12 份，另保留被引用的档。原版自动存档和「保存本席安全档」仍然独立。换机工具同时携带本席有效的共同历史、独立安全档及交割记录。每人只迁移自己的席位。恢复或改派尚未完成时请先完成处理。

## 多人操作提示

- 打开「聊天」发送消息。多人 TCP 延迟为本机到房主的往返时间，房主显示来自好友的采样。离房后不会补发离线消息。
- 新占领前先与好友核对。若多方同时申报，由房主裁决。输掉归属的一方可以重读占领前存档或确认放弃，放弃会清退本方在该星的人员、停靠载具和物资。已经登记的归属不能被后到的旧档夺走。
- 房主改派前，等所有人入房并完成订阅、交割和剧情播放，四个人分别暂停。打开「改派」选择接收玩家，点击对应星球或在轨火箭的移交按钮，再次确认。每人至少保留一颗星球。转移星球时先等从这里起飞的火箭返回。单独改派的在轨载具需停止移动、采矿，接收方要有空闲可用平台。
- 改派先给全员分别保存 Galaxy-Four-BeforeAssignment 存档。发送者移交后落盘，接收者恢复并落盘，再由其他成员登记归属。全员保存后自动离房，各自保存新档，再由房主重建房间。改派过程中不要退出。中途出错时按上方「多人共同安全档」恢复。请勿混用改派前后档案。若还有未交割货物，先恢复这笔交割。
- 同一玩家所属星球之间沿用原版运输。跨玩家时先确认所属玩家在线、目标星球已完成订阅、平台可用。轨道货舱会按原版分成多舱，一笔保存和确认覆盖整个批次。未收到确认时不要再次投放。
- 星图探索独立，科技和探索奖励只在载人交割双方之间发生。公共资源结算由房主协调。可再生矿点断线时可以开采，联机后合并消耗，重叠的在线时间只计算一次。离线争用的漂浮物及文物，在结算前不能保证归入本席。
- 在「安全存档」可以保存本席副本、复制目录、重新核对和读取。请先离房再读档。列表只显示校验通过且与本席三路交割记录匹配的最近五份。全员在线且交割结清后通常保留八份本席副本。文件位于 GalaxyFreight/Four/History 下，原版存档位置不变。仍需各席读入相容的分支。换机前在联机面板保存本席安全档，复制目录并退出游戏。把刚保存的安全 .sav 拖到安装包 Migrate-Four.cmd 上，将输出的整个文件夹复制到新电脑。新电脑安装同版 Mod 后，将该文件夹拖到 Migrate-Four.cmd 上，进入原版读档页面读取对应席位。本工具拒绝覆盖同席记录。只用于本人换机，迁移后不要在两台电脑继续经营同一席位，勿将自己的存档或席位凭据发给其他玩家。离线占领争议应先处理完再换机。
- 以下双人章节的改派、共同回档和换机按钮只适用于旧双人档。

## 双人特殊设施交接

两人请同时升级，网络协议已变更。游戏内暂停后由房主发起星球改派。接收方恢复该星球的喷泉计时和分析状态、神经振荡器、已适配遗迹、故事任务、原版设施内库存与奖励标记。个人成就不转移。日常只读订阅不会替好友完成剧情或领奖。请等剧情动画、动物捕捉结束后再发起交接。

交接完成前不要退出。遇到未知任务或模板不匹配，保留双方安全档和 GalaxyFreight，先恢复到双方兼容的交接前存档。旧版本此前已丢失的设施状态无法从新协议推算。手动加装的世界模板、所有剧情的中间动画、每一种剧情组合仍需进一步验证。

2–4 人试玩版，测试构建 766861，联机协议 74。请全员一起更新。每位玩家都需要《眼冒金星》，其他扩展包在新开局时取交集。沿用 Steam 和 TCP。旧版本无法与新版混联。

## 打印舱周期

- 单人存档保持原版。双人联机存档中，每位玩家的普通打印舱和迷你打印舱使用原版对应轮次间隔的两倍。打印舱数量、星球数量、好友掉线和重连均不改变倍率。
- 游戏构建 766861 的原版首轮为 1,500 游戏秒（2.5 周期），后续为 1,800 游戏秒（3 周期）。双人档首轮为 3,000 游戏秒（5 周期），后续为 3,600 游戏秒（6 周期）。
- 升级旧版双人档或将单人档转成双人档时，保留当前轮次已完成的比例。如果已经可以打印，候选人继续保留。保存后重新读档不会再次延长剩余时间。
- 计时仍跟随各自的本地游戏时间。领取复制人、领取补给包和全部拒绝后均按原版流程开始下一轮。开局选人、候选数量与补给包内容不变。

## 故事特质

- 新建双星时默认关闭。玩家可在原版游戏设置里勾选想要的故事，双方确认同一版设置后开始。
- 系统根据星图种子打乱已选故事，尽量平分给两颗玩家初始星。多出的一项随机分配。每项故事在整个星图只生成一次，「远古标本」等原版多地点故事保留各自的配套设施。
- 优先使用原版选址。小星球位置不足时逐步放宽故事的距离偏好，可更接近开局区或地表，仍排除起点、紧邻起点的区域和地表本身，保留原版温度与设施避让检查。大型故事设施优先选址，必要时在同一个地形区块内小幅移动。先生成的玩家星球放不下的故事可交给另一颗玩家星球。仍然没有合适位置时，原版会提示生成失败，请更换种子或减少勾选项。
- 读档、重连、单人旧档转双人和后来占领星球时，既有故事位置不变。

## 把已有单人殖民地分给两人

1. 房主载入单人存档，点「联机 → 房间与订阅」。需要至少两颗已发现且地面有存活复制人的星球。舱内人员不计入地面人数。无法从已配对的联机档添加第三人。
2. 点击交给好友的星球，游戏暂停。核对编号及人数后，创建 Steam 房间并邀请好友，或用「TCP 开房」复制邀请。请保持暂停，等待正在起降的火箭停稳再操作。
3. 好友从主菜单接受邀请。两边都要能加载该档使用的 DLC。系统从房主当前场景生成两份联机档，好友无需手动复制文件。首次转换完成前请勿关闭游戏。
4. 好友接管所选星球、当地人员和停靠的火箭。其余已发现星球和在途火箭归房主。双方可只读查看对方的星球。原单人存档保留。转换中断、只有一端完成时，先退出已分出的档，再从原单人档重新邀请。
5. 续玩请双方分别载入同一组 Galaxy-编号-Host 与 Galaxy-编号-Guest 的最新档，再用「一键重连」。重新从单人档发起邀请会生成全新的一对联机档。

## 离线占领无主星球

- 先和好友核对星球名称、编号及是否已被占领。使用原版太空员着陆舱或探测车着陆器时，点击「已核对，确认占领」。系统先保存占领前安全档，成功登陆后即可在本地经营。已经归好友的星球仍需双方在线交割。
- 双方占领不同的星球，重新联机后自动合并归属，沿用原来的只读订阅。
- 若同时占领同一颗星球，重连时先暂停同步，由房主选择保留房主或好友的星球。另一方可选「回到占领前」或「放弃星球」。选择回档会读入本方占领前的整份存档，其他星球也会回到当时。放弃需要再次确认，将舍弃此处本方的复制人、停靠载具和物资，直接订阅获选一方的数据。其他星球保留当前进度，放弃时不额外创建冲突备份。
- 离线期间暂停原版自动存档和联机历史安全档的数量轮换。占领前安全档及离线自动档至少保留到下一次成功配对并完成归属处理。之后在符合清理条件的保存时恢复常规轮换。长时间离线时请留意磁盘空间。「存档与恢复」中可按时间和星球编号查找占领前的记录。

## 离线航行、漂浮物和文物

两人先用相同版本联机保存。断开后，可以各自在原版星图上派自己的火箭航行，不需要钻头。能返回自己名下的星球。前往好友星球时可以先到轨道，等双方重新在线再降落交割。无主星球可离线占领。穿越时空裂口仍需联机。

1. 照常用原版货舱和文物运输舱收集。房主可直接使用。副机离线时，公共物资显示在联机面板「待核算」，此时不能卸货、消耗或转交。自己离线钻出的矿物仍可直接用。
2. 可以飞离原格并正常保存退出。请保留原火箭、原货舱及足够空间。暂存清单不会占用实际舱位。原货舱已拆或装满时，无法接收的部分不扣公共库存，需重新前往收集。
3. 双方读入各自最新联机档并点「一键重连」。房主按实际剩余库存结算，同一件文物只发一次。副机面板会短暂显示「核算入舱」和实际数量。例如双方在同一格看到 40 kg 铁，房主收走 12 kg，副机暂存 40 kg，重连后副机最多收到 28 kg。
4. 可再生文物点按各自的原版游戏日积累进度。重连时同一批次取较高进度。新文物的随机生成和一次性资源生成由房主执行，副机离线时只能暂存已出现的物资。

## 离线太空采矿

双方先在同一版本联机并保存，再分别游玩。不需要分配额度。房主退出后，等待断线提示，副机可用自己的钻头和货舱继续采集矿物。若提示正在重试，可以点「停止重连」留在本地。下次双方各自载入最新联机档，点击「一键重连」。请保留交割记录。已有采矿请求或回执未确认时需要先重连完成这笔结算。

- 只改动可钻采资源点。按原版矿点的容量上限与恢复时长换算成现实秒。暂停时仍会再生，倍速只改变原版钻头和装货的工作速度。双方同时在游戏中的时间只算一遍。两份存档都退出后的时间不补算。两台电脑的系统时间应保持准确。
- 重新联机时，未同时采过的矿点按较新的存档和独立采矿记录恢复，单方开采不会被未开采方的旧副本抹掉。双方都开采时扣除双方消耗。双方同时开采同一可再生矿点时，已经发生的开采量都记账。例如原有 100 kg，双方分别采了 80 kg 和 70 kg，忽略期间再生时会预支 50 kg。超采的矿点显示 0，恢复量先填平欠额，再出现可采余量。已装舱矿物留在原火箭，未装入货舱的产物归回对应星图格。
- 发生分叉或采集记录超过单批限制时，保留两边的保存文件和 GalaxyFreight 目录，先核对安全档。不要在不匹配的档上反复装卸或删除记录。

## TCP 联机

在主菜单打开「双人联机」。房主点「TCP 开房」，选择好友可达的本机 IPv4，开房后复制邀请私发给好友。好友点「TCP 加入」后粘贴邀请，也可分别输入 IP 和房间码。双方使用同一可信局域网或虚拟局域网。无需配置文件，详细步骤见 [配对说明](PAIR.md)。

## 复制人交割带来的科技和星图

每笔跨玩家载人交割完成后，双方各自从对方已完成、自己未完成的科技中随机获得一项，并从对方已完全探索、自己尚未完全探索的星图格中随机获得一格。两类独立抽取，候选为空时跳过该类。一次运送多名复制人仍按一笔交割计算。纯货运、空载和普通订阅不触发。

原有研究点数和其他格子的探索进度保留。单独的特殊地点奖励不参与科技抽取。交割保存成功后，游戏左侧通知分别列出获得的科技和星图坐标。双方需要更新到同一版本。

## 安装与开始

1. 关闭游戏，完整解压 ZIP，运行 `Install.cmd`，再用 `Check.cmd` 检查。也可以将包内完整的 `GalaxyNativePreview` 目录放在文档下的 `Klei/OxygenNotIncluded/mods/Local`。不要把新文件叠加到含旧 DLL 的目录。安装器会将旧版本移到 `GalaxyNativeBackups`，保留配对配置。
2. 在游戏模组页启用 Galaxy Together 和存档需要的内容模组，按提示重启。
3. 新建游戏时，房主在主菜单的「双人联机」建房并邀请好友。双方确认共有 DLC 后，由房主开始新游戏。各自选择初始星球，确认距离、设置及各自三名复制人。等待星图生成完成。
4. 续玩时双方各自加载自己的最新正常联机档，点「一键重连」。无需手动交换存档。短时掉线会自动重试，点一次可以跳过倒计时。若从未配对或重装丢失了连接记录，展开「其他连接方式」，重新邀请原好友或重新通过 TCP 开房和加入。

## 安全档与回档

打开「双人联机 → 存档与恢复」。每一行显示原始 .sav 文件名、本机保存时间、周期和来源。相同文件名可以有多代。「复制路径」复制本页第一条的完整路径。

| 想做什么 | 操作 |
| --- | --- |
| 现在留个副本 | 点击「保存本机」。原版自动或手动保存成功后，模组也会为符合交割记录的联机档保留副本。 |
| 恢复损坏的安全档 | 点「一键重连」，有问题时自动筛选。选推荐行「读取并重连」，10 秒内再次确认。本机放弃未保存的进度，读取副本并沿用原连接，好友正常重连即可。 |
| 游戏进不去 | 从主菜单联机面板直接选本机可读的安全档。没有连接记录时，重新邀请原好友或通过 TCP 重新配对。 |
| 退到更早一次交割之前 | 游戏内选「匹配好友」并确认，好友点「一键重连」。双方核对周期，分别点「确认回档并重连」。各自读取自己的存档，进入同一新分支，保留旧分支。 |
| 约好一起留档 | 房主点「双方共同保存」，好友点「同意共同保存」。以后可在主菜单选择「读取共同存档」，双方选择同一批次。 |
| 换电脑 | 在「备份与清理」中导出本机的换机包，带走整个目录，再从主菜单「导入换机包」。 |

历史副本位于文档下的 `Klei/OxygenNotIncluded/GalaxyFreight/SafeHistory`，按本机殖民地和分支分别保留最近 10 份，额外保护必要的交割记录。旧版不会补出此前未备份的历史。升级后建议双方先各保存一次。

系统按配对、分支、归属和双向交割记录匹配，双方周期可以不同。没有兼容记录或交割日志损坏时，跨星操作会暂停。保留双方原档和 GalaxyFreight，使用同一批共同存档或配套备份。不要删除 .head、重复发射或互相覆盖存档。回档点以后的游戏进度不会自动合并。
- 若移交时只有交出端完成保存，接收端保留同一次 Galaxy-BeforeOwner 和交接记录，交出端保留最新确认档。用配套档重连续传，切勿重复发起改派。

## 改派与订阅

双方先共同保存并暂停，等本次运输和订阅结束。房主在「归属管理」选择目标并再次确认。等待双方完成再继续。星球连同人员、物资、支持的设施和停靠火箭一起移交。单独改派在轨火箭需要停航、停止采矿，接收方需有可用的空闲平台。

单次归属移交保留解压后 512 MiB、压缩后 256 MiB 的内存保护。场景记录与其他记录共用解压上限，地面最多 2048 人、一次最多 64 艘火箭。单舱记录保护为 16 MiB，普通单星订阅上限 64 MiB。实际容量还受对象数量、对象类型和内存影响。超大交接可能短时卡顿，移交期间的响应等待上限为 90 秒，正常连接为 15 秒。请先在副本上试玩。

常驻栏可拖动，Enter 输入聊天，Enter 发送，Esc 结束输入。长提示可悬停查看。房间页可查看延迟、修改订阅周期或手动订阅。

## 订阅星球显示

两端一起升级。更新后等待一次订阅，也可以手动订阅。旧快照缺少管线方向和平台信息。新版从所属玩家读取真实连接方向，保留主动剪断的位置。星图已探索格显示火箭名称，多艘重叠时点击切换查看。停靠火箭使用原版模块动画和名称。显示对象不占用发射平台，不携带人员、货物或指令。发射、降落和交割仍由所属玩家处理。平台只展示最近一次订阅的停靠状态，间隔内的起降过渡可能看不到。

切换到好友的星球可以查看原版建筑、动植物和物品，不能下达本地工单。已在本地登记的订阅实体继续用于查看、存档与交接。显示时使用原版动画，在已有外观与远端不同且可以安全替换时使用独立的显示组件。静态物品、管线、特殊外观等保留本地原版渲染。查看舱内使用只读格子面板，有适配动画时显示原版动画，其余保留图标或名称。普通订阅不生成远端复制人。房主改派和合法交割完成后，由新所有者运行原版模拟。

自动及手动订阅仍由各自玩家控制。画面取最近收到的状态，循环动画在本机播放，动画时间并不决定机器产量、人物行动或运输进度。两端倍速或暂停不同、手动订阅间隔较长时，画面不保证逐帧一致。

## 交接后继续工作

交接前双方暂停。等双方看到交接完成后，由新所有者恢复游戏速度。复制人会按原版优先级、技能、路径和排班重新认领任务，不保证由同一名复制人继续。

- 地表施工保留选材、方向、已送达材料、剩余工时和优先级。材料未齐时，由原版搬运任务补足。
- 传递挖掘进度、拆除、清扫和设备待切换状态。订阅星球只读。设备、物资和工单在交接后由接管方运行。
- 交接时保留发电设备输出缓冲、变压器输入电量、汽轮机暂存量等已接入参数。管线和电网由原版重新计算，网络编号、流动顺序和单帧电力分配可能变化。

## 建筑的查看与接管

- 自动订阅、手动订阅和改派星球都会附带同步范围内已建成建筑的原版保存记录。只读端保留最近一次快照，接管端随交接档保留该星球的原始建筑记录。旧版没有记录的历史状态无法自动找回。
- 查看时可以看到已支持的建筑损坏状态、反应堆熔毁与冷却状态、设备设置和库存。接管时还会移交人员，并按本地人员重新匹配门禁等设置。查看不会接受好友的工单或触发远端警报操作。
- 原版记录中的对象编号只在来源存档有效。游戏现场按建筑类型恢复已适配的字段。尚未覆盖所有机器内部状态、特殊工单和全局网络调度。大型殖民地可能增加同步耗时及存档体积。
- 从旧版升级时，请双方保留各自的配对存档，读入最近一轮的对应进度并完成一次订阅。若旧档已把损坏设备写成完好，请保留原持有者交接前的存档供排查，不要单方回档。

## 0.3.39 · 在线协作预览 / Online cooperation preview

- 房主发起共同保存，当前在线玩家暂停。恢复部分席位共同档时请使用相同的在线阵容。缺席席位的交割记录需要保持一致。旧档不自动转换。
- 星球改派需要房主、原所有者和接收者参加。完成后重新建房。增员和火箭改派仍按原有规则。
- Steam 在请求之间探测更好的路径。房主离线时，好友可尝试旧版 P2P，若仍共享原 Steam 大厅，还可尝试大厅消息。没有公共大厅时无法走该通道。
- The host starts a group save. Online players pause. Restore a partial snapshot with the same online roster and unchanged records for absent players. Legacy saves retain their original rules.
- World reassignment requires the host and both parties. Recreate the room afterwards. Enrollment and rocket reassignment retain the original rules.
- Steam checks for better routes between requests. Without the host, peers can try legacy P2P and can use Lobby messages only while sharing the original Steam lobby.

## 0.3.38 · 观看、标记和语言 / Views, pins and language

- 联机 → 更多。默认启用自适应同步，可关闭。语言按钮按跟随游戏、中文、English 切换。两项偏好仅保存在本机 GalaxyDisplay.txt。
- 当前观看的星球优先。往返耗时达到 350 / 950 毫秒时，复制人动画上限为 5 / 2 Hz，Lobby 至少使用第一档。连续五个较好样本恢复一档。高负载下温度与病菌细节跟随定时快照，后台自动订阅进一步放慢。已关闭、手动项保持原设置。「立即刷新」直接请求所选图层，仍按带宽排队。
- 在游戏中按 Enter 输入，点击「标记画面中心」发送坐标。队友在聊天记录里点「定位」切换到已探索的位置。十字标记显示 15 秒。标记只用于查看，不下达指令。
- Co-op → More toggles adaptive sync and cycles Auto / Chinese / English. Manual settings remain intact. Refresh requests the enabled layers immediately, subject to transfer bandwidth.
- Press Enter to chat. Choose Map pin and click a cell or hold for 0.3 seconds and drag to share an area. Right-click or Esc cancels. Click Locate in chat to view a discovered location for 15 seconds. This does not issue orders.
