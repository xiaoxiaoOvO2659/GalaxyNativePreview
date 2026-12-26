Galaxy Together V0.3.57 · V0.3.54–V0.3.57

请全员更新并重启游戏，分别备份自己的存档。需要《眼冒金星》，联机协议 74。旧版好友无法回应新版公共结算确认。
Update and restart on every PC. Back up each player's save. Requires Spaced Out! and protocol 74. Older guests cannot answer the new settlement request.

V0.3.54 · 公共结算与重连 / Shared resources and reconnect
• 房主可选「稍后处理」，再到「房间与改派」重新核对。等待时仍可经营、聊天、查看订阅和本地保存。冲突双方的交割及公共结算等待处理。
• 采用房主资源只替换冲突的公共结算记录，保留各自殖民地和库存。确认需要好友当前连接回应和双方保存回执。离线时不误报完成，重连后续办已确认的选择，记录变化时重新询问。
• 改进回档和凭据缺失后的本地补建，写入失败只暂停相关通道并重试。测试档已验证新增星球归属与订阅，尚未复现旧版个别玩家确认后闪退的问题。
• Hosts can defer review and reopen it in Room. Local play, chat, subscribed views and local saves remain available. Only the affected pair's transfers and settlement wait.
• Using host resources replaces conflicting shared records and preserves local colonies and inventories. Completion requires a live peer response and both save receipts. Pending decisions resume on reconnect unless the records changed.
• Improved receipt repair after rollback or missing files. Write failures retry on the affected channel. New asteroid ownership and subscriptions passed in test saves. A reported crash after confirmation on an older version was not reproduced.

V0.3.55 · 联机容错 / Connection resilience
• 远端人物显示、订阅调度、诊断采样等辅助任务出错后分别重试。增量订阅基准不符时重新请求该星球数据。Steam 暂时查不到房主时保留房间，TCP 房主按席位隔离请求异常。身份、协议和交割凭据仍须核对。
• Remote portraits, subscription scheduling and diagnostics retry independently. A stale delta base triggers a fresh request for that asteroid. Brief Steam owner lookup failures no longer close the room. TCP hosts isolate errors by seat. Identity, protocol and receipt checks remain.

V0.3.56 · 共同开局与聊天 / Shared setup and chat
• 选星、选人界面增加可拖动的全员进度栏，显示初始星、确认进度和传送器配对。两阶段分别确认，队友确认不再使自己的确认失效。房主可提前确认名单或按原版流程出发。
• Enter 呼出聊天并聚焦，Esc 收起。中文选词或刚结束组词时回车不会误发，改进 Windows 输入法候选框定位。保留原聊天框和字号。验证日程表在刷新和读档后仍各自独立。
• A draggable panel shows everyone's starting asteroid, readiness and teleporter pairing. Map and crew confirmations are independent. Teammates can confirm without resetting your choice. Hosts can confirm early or launch as usual.
• Enter focuses chat and Esc closes it. IME confirmation no longer sends text prematurely. Improved Windows candidate placement. Original chat dimensions and font sizes retained. Schedule isolation checked across refresh and reload.

V0.3.57 · 游戏版本兼容 / Game build compatibility
• 运行时读取本机构建号。仅程序集标识不同不再阻止联机。构建号未知或不同于测试构建 766861 时可自行选择继续联机或保持离线，重新打开面板可再决定，同意仅本次运行有效。
• 安装时游戏文件差异改为警告。单个补丁加载失败后继续加载其余补丁。诊断新增构建号、程序集标识、协议校验值、玩家选择及跳过的补丁。保留安装包完整性、存档及 DLC 检查。
• The local build is read at runtime. A different assembly ID alone no longer blocks play. For unknown builds or builds other than 766861, choose to connect for this session or stay offline. Reopen Multiplayer to reconsider.
• Game file differences now trigger installer warnings. Other patches still load if one fails. Reports include the build, module ID, protocol profile, decision and skipped patches. Package integrity, save and DLC checks remain.

不同版本可能无法读档或交割。双客户端模拟了版本差异，未验证所有游戏版本组合。
Save loading or transfers may fail across builds. Two clients simulated build differences. Compatibility across actual releases is not guaranteed.
