Galaxy Together V0.3.89 · 预留星球与中途加入 / Reserve worlds and late joining

中文

请所有玩家更新至 0.3.89。联机协议仍为 74，在线增员需要同版客户端。每人需要《眼冒金星》。建议先备份存档。已有星图需要尚未分配的预留星球才能使用新流程。

V0.3.87 · 预留初始星球
• 默认不预留。房主可在选星时逐颗选择类型并添加，按编号区分同款星球，提前设置传送器搭档。配对按实际世界编号保存，未分配的一端暂不启用。
• 预留星球无主、无人，保持休眠。故事特质仍分给开局玩家。分配后，新玩家首次载入时可以重选复制人，确认后才生成人员、开始经营。
• 新增手动增员和配套分档，修复未发现的预留星球被误判为无效存档的问题。保留原有传送器激活状态，新配对可独立研究激活，支持两组同时传送人员和物资。

V0.3.88 · 在线邀请和独立选人
• 房主可邀请 Steam 好友，或私发 TCP 地址和新玩家席位码。新人从主菜单加入，点击「没有本人存档 · 等待房主分配星球」。房主在「房间与改派」核对访客，选择「分配预留星球」，按世界编号确认。
• 分片发送新席位档，显示进度，校验文件摘要和存档头后自动载入。传输中断可由房主私发同批次的新席位档，请勿分享房主档。
• 新人使用原版选人界面，原版界面不可用时保留简版。修复初始化面板遮挡、选人时误改存档路径和增员后归属列表缺行。原玩家无需重新读档，聊天、订阅及传送器配对随席位扩展。

V0.3.89 · 其他玩家可离线
• 在线分配预留星球只需房主和新人。房主等待本机可保存时再次核对访客和星球，只为两人生成存档。其他玩家无需暂停、确认或另存。
• 原席位沿用房间配对信息。在线玩家只补齐新增席位和对应连接，离线玩家下次连接房主时从自己的原档补齐。保留现有归属、交割和订阅进度。修正选人完成后仍显示等待的提示。
• 未选在线访客的手动分档和已经营星球改派沿用原流程。

验证范围为本机四客户端 TCP，包含两名老玩家离线后从原档回房。跨电脑 Steam 增员及五人以上仍待验证。

English

Update everyone to 0.3.89. Protocol 74 is unchanged, but live enrollment requires matching clients. Each player needs Spaced Out! Back up your saves first. Existing maps need an unused reserve for this flow.

V0.3.87 · Reserve worlds
• The host can add starting asteroids one at a time during world selection. The default is zero. Numbers distinguish identical types. Assign teleporter partners in advance. Pairs use actual world IDs and unassigned endpoints stay inactive.
• Reserves remain dormant and unclaimed with no crew. Story traits stay with the starting players. Newcomers can reroll their crew on first load. The colony starts when they confirm.
• Added manual enrollment with matching seat saves. Fixed undiscovered reserves being rejected as invalid saves. Existing teleporter activation is retained. New pairs can be studied independently and two pairs can move crews and cargo concurrently.

V0.3.88 · Live invitations and crew selection
• Invite a Steam friend or privately share the TCP address and new player code. Newcomers join from the main menu and request a planet without a save. In the room panel, verify the visitor, choose Assign reserve and confirm the world ID.
• The new seat save transfers in chunks with progress, file hash and header checks before automatic loading. If interrupted, privately share only the matching new seat save. Never send the host save.
• Newcomers use the native crew picker with a simple fallback. Fixed initialization overlays, unintended save path changes and missing ownership rows. Existing players stay in their game as chat, subscriptions and teleporter pairs expand.

V0.3.89 · Existing players can be offline
• Only the host and newcomer participate in live reserve assignment. The host waits for a local save slot, rechecks the visitor and world and creates only two saves. Others can play without pausing, confirming or saving.
• Original seats keep room discovery information. Connected players receive only missing seats and associated links. Offline players catch up from their own saves when reconnecting to the host. Existing ownership, transfers and subscriptions are retained. Fixed a stale crew selection message.
• Manual file enrollment without a visitor and transfers of active colonies keep their existing requirements.

Tested with four local TCP clients, including two returning from older saves. Cross-PC Steam enrollment and groups larger than four remain unverified.
