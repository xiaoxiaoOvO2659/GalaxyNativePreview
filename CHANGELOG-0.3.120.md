Galaxy Together V0.3.120 · 星球改派、重连与在轨交割 / Reassignment, reconnects and orbital transfers

中文

建议全员更新，先备份各自存档。协议仍为 74。离线改派只能恢复已有副本中的内容，操作前请核对星球编号和副本来源。

V0.3.114 · 离线改派
房主可在「房间与改派」将星球分给已有玩家，原主人或接收方离线时也可操作。双方在线仍走完整移交。离线改派单独确认风险，归属或在线状态改变时重新确认。改派前备份，完成后另存。原主人重连时可先离线保留进度，或确认交出并切换为只读。保留早期持有者的交接提示，按最新决定处理。只读头像不会生成真人，未订阅的星球可能只有原始地貌。

V0.3.115 · 继续游戏与副本选择
修复手动备份只进入联机历史、导致「继续游戏」可能读到较早进度的问题。写入失败保留原档并提示，个人周期与主动回档不变。离线改派会比较房主及可响应玩家的副本，接收方再核对本地记录。按来源历史、模拟时间和覆盖范围选择，建筑、管线与库存保持同源，避免叠加库存。证据不足时由房主选择，保存的副本可供离线接收方稍后获取。

V0.3.116 · 房主回归
手动或自动转入好友直连后仍会寻找原房主。Steam 房间失效时重新查找同档房间。常规重试间隔缩短至 1～8 秒，优化 TCP 建连等待，保留读档、保存和分片传输期间的等待。短暂忙碌、邀请失败或回调丢失后继续尝试。主动离线可停止本次自动连接，一键重连可恢复。TCP 地址变更后需填写新 IP。

V0.3.117 · 异常隔离
订阅损坏、超时或历史变化时按星球补拉，首次超时立即重试，重复超时退让 30 秒。争议星球归属明确后再刷新，保留其他星球增量。先恢复连接再核对归属，允许聊天及安全的只读订阅。旧改派回执去重，跨分支接收先确认。离线改派前留两份备份，失败回滚记录或重载备份，避免保存半成品。按交割双方清理安全档，每组留最近三份，共同历史留最近八份，保护在途和恢复引用。占领裁决每行四人、每页八人。

V0.3.118 · 火箭在轨交割
双方支持时，火箭在好友星球的目标星格停航后交接，接收方负责降落，无需提前腾空平台。途经、相邻停靠或改道不会误交。离线时请保留目的地，重连后重新核对。等待平台时请留意舱内氧气和食物。修复离地模块登记越界及重连凭据缺少分片的问题。单独改派的在轨火箭按飞行状态恢复，停靠火箭、旧版清单和在途交割保留原流程。

V0.3.119 · 异常货物与火箭
接收前核对模块、材料、仓位、舱内物品、人员及随身物品。无法还原的整船随原编号和收据一起保存，签收后可在「更多」中重试。还原失败清理本次生成的对象，无法确认清理时保留本地保护。普通异常货物约 20 秒未处理则整笔搁置，其他交割可继续。继续和删除均需二次确认。删除火箭提醒仍可手动还原整船，删除普通货物会永久丢弃。保留写盘、目标、身份与协议检查。

V0.3.120 · 长期订阅与观战
首次建立基线时交换完整历史，后续增量只发送根编号、已确认的历史编号和新增记录。回档、分叉或基线缺失时重新同步，本地历史不删减。房主可先批准空席观战，再选择该玩家并确认分配预留星球。玩家此时使用原版选人界面，沿用原席位，等待打印舱与人员登记后保存。普通星球移交不会额外生成复制人。

English

Update all players and back up each save. Protocol 74 is unchanged. Offline recovery depends on available copies. Check the world ID and source before confirming.

V0.3.114 · Offline reassignment
The host can reassign a world to an existing player even if either party is offline. Online parties still use full handoff. Offline changes require risk confirmation, repeated if ownership or presence changes. The game backs up the original and saves the result separately. Former owners can stay offline or confirm release and switch to read-only. Earlier holders receive the latest decision. Portraits cannot restore real crew. Unsubscribed worlds may contain only original terrain.

V0.3.115 · Continue and replica selection
Manual backups now appear in Continue instead of remaining only in multiplayer history. Failed writes preserve the original and report the error. Personal cycles and intentional rollback are unchanged. The host compares available replicas by source history, simulation time and coverage. The recipient rechecks its own copy. Buildings, pipes and inventory stay together without combining stock. The host resolves ambiguous copies. Saved replicas remain available for later pickup.

V0.3.116 · Host return
Manual and automatic peer sessions keep looking for the original host. Expired Steam rooms trigger rediscovery for the same save. Normal retries now take 1–8 seconds. TCP connects retry sooner while loading, saving and active transfers retain extra time. Busy hosts, failed invites and missed callbacks no longer cancel retries. Play Offline stops automatic connection for this session. Reconnect resumes it. Enter the new IP if the TCP address changes.

V0.3.117 · Fault isolation
Refresh only affected worlds after corruption, timeouts or history changes. Retry immediately once, then back off for 30 seconds. Disputed worlds refresh after resolution without clearing other updates. Reconnect before checking ownership so chat and safe views remain available. Deduplicate reassignment receipts and confirm cross-branch imports. Two backups protect offline changes. Failures revert records or reload a backup before ordinary saves resume. Cleanup keeps three recent saves per trading pair and eight shared checkpoints, protecting active transfers and recovery references. Claim decisions show four players per row and eight per page.

V0.3.118 · Orbital transfers
With compatible peers, rockets transfer when stopped at the destination world hex. The recipient handles landing. No free pad is required for handoff. Passing through, stopping nearby or rerouting will not trigger delivery. Keep the destination set for reconnect checks. Watch oxygen and food while waiting. Fixed airborne module registration and incomplete receipt fragments on reconnect. Reassigned flying rockets stay in orbit. Docked rockets, legacy manifests and pending transfers keep their existing handling.

V0.3.119 · Held shipments
Check modules, materials, storage, cabin contents, crew and carried items before assembly. Unresolved rockets are saved with their original ID and receipt for retry under More. Failed attempts clean up partial spawns and retain local protection if cleanup is uncertain. Unresolved ordinary cargo is held after about 20 seconds so other transfers can proceed. Continue and Delete require confirmation. Dismissing a rocket alert preserves the craft for manual recovery. Deleting ordinary cargo is permanent. Save, destination, identity and protocol checks remain.

V0.3.120 · Long-running subscriptions and spectators
A new baseline exchanges full history. Deltas carry the root, acknowledged cursor and new entries. Rollbacks, forks or lost baselines trigger refresh without pruning local history. Approve a vacant spectator seat, then assign a reserved world to that player. The original crew picker opens at assignment. The same seat is retained and saving waits for pod and crew registration. Normal world transfers do not spawn extra crew.
