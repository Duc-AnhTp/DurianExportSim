using System.Collections.Generic;
using System.Globalization;

namespace Game.PortTrip.Core
{
    /// <summary>
    /// 100% pure Simplified Chinese (default) and English localization table for PortTrip r7.
    /// Zero Vietnamese characters anywhere.
    /// </summary>
    public static class PortTripR7Loc
    {
        public static LangCode Current { get; set; } = LangCode.ZH;
        public static bool IsEn => Current == LangCode.EN;

        static readonly Dictionary<string, (string zh, string en)> Map = new Dictionary<string, (string, string)>
        {
            // Global & Brand
            ["title"] = ("国际冷链外贸模拟 · 从产地到口岸", "International Cold-Chain Export Sim"),
            ["subtitle"] = ("7大国际业务节点 · 三轴议价 · 供应链融资 · 月度ERP损益表", "7 Trade Hubs · 3-Axis Negotiation · Working Capital · Monthly ERP P&L"),
            ["equity_note"] = ("币种：美元 USD  |  自有启动资本：$180,000  |  签单后启动 SLA 倒计时", "Currency: USD  |  Initial Equity: $180,000  |  SLA Starts After Signing"),
            ["btn_zh"] = ("中文", "中文"),
            ["btn_en"] = ("EN", "EN"),
            ["btn_fs"] = ("全屏", "Full"),
            ["btn_win"] = ("窗口", "Window"),
            ["btn_exit"] = ("退出", "Exit"),
            ["btn_reset_session"] = ("重置会话", "Reset"),
            ["btn_history"] = ("历史", "History"),
            ["btn_close"] = ("关闭", "Close"),
            ["btn_back"] = ("返回", "Back"),
            ["btn_cancel"] = ("取消", "Cancel"),
            ["btn_confirm"] = ("确认", "Confirm"),

            // Student identity (Start & Summary ONLY, never in driving HUD or saved JSON)
            ["student_name"] = ("学生：阮陈金银", "Nguyen Tran Kim Ngan"),
            ["student_id"] = ("学号：24249004", "Student ID: 24249004"),
            ["student_summary"] = ("阮陈金银  ·  24249004", "Nguyen Tran Kim Ngan  ·  24249004"),

            // Presets
            ["preset_label"] = ("演示预设：", "Demo Preset:"),
            ["preset_random"] = ("随机市场", "Random Market"),
            ["preset_fta"] = ("FTA零关税", "FTA C/O Zero-Tariff"),
            ["preset_mfn"] = ("MFN关税与红灯", "MFN Tariff & Storm"),
            ["preset_late"] = ("Net-30现金紧", "Net-30 Cash Crunch"),
            ["btn_start_month"] = ("进入总部开始议价", "Enter HQ & Negotiate"),
            ["btn_new_month"] = ("开启新月", "New Market Month"),
            ["btn_replay_same"] = ("同月重玩", "Replay Same Month"),
            ["controls_hint"] = ("WASD/方向键驾驶 · Space刹车 · E重开站窗 · M地图 · R脱困 · Tab/Enter选择 · Esc暂停 · F11全屏", "WASD/Arrows Drive · Space Brake · E Reopen · M Map · R Unstuck · Tab/Enter Select · Esc Pause · F11 Full"),

            // 7 Hubs full & short names
            ["hub_hq"] = ("国际外贸总部", "International Export HQ"),
            ["hub_bank"] = ("冷链与贸融银行", "Cold-Chain & Trade Bank Hub"),
            ["hub_agro_a"] = ("标准农业产区 A", "Standard Agro-Zone A"),
            ["hub_agro_b"] = ("精品农业产区 B", "Premium Agro-Zone B"),
            ["hub_pack"] = ("分拣质检中心", "Packing & QC Center"),
            ["hub_customs"] = ("海关与原产地中心", "Customs & C/O Clearance Hall"),
            ["hub_port_a"] = ("国际海运港 A", "International Seaport A"),
            ["hub_border_b"] = ("跨境陆路口岸 B", "Cross-Border Land Port B"),

            ["hub_s_hq"] = ("总部", "HQ"),
            ["hub_s_bank"] = ("银行冷链", "Bank"),
            ["hub_s_agro_a"] = ("产区A", "Zone A"),
            ["hub_s_agro_b"] = ("产区B", "Zone B"),
            ["hub_s_pack"] = ("质检包装", "Pack/QC"),
            ["hub_s_customs"] = ("海关C/O", "C/O Hall"),
            ["hub_s_port_a"] = ("海运港A", "Port A"),
            ["hub_s_border_b"] = ("陆路口岸B", "Port B"),

            ["jct_south"] = ("← 银行/产区A · ↑ 市场/质检 · → 产区B", "← Bank/A · ↑ Market/QC · → B"),
            ["jct_north"] = ("← 海运港A   |   陆路口岸B →", "← Seaport A   |   Land Port B →"),
            ["market_sign"] = ("鲜果市场", "Fruit Market"),
            ["sign_red_tip"] = ("红灯请停线等待", "Red Light · Wait at Line"),

            // Demands & Grades
            ["dem_std"] = ("仅收标准果", "Standard Only"),
            ["dem_prem"] = ("仅收精选果", "Premium Only"),
            ["dem_both"] = ("标准/精选皆收", "Standard & Premium"),
            ["grade_std"] = ("标准果 ($280k)", "Standard ($280k)"),
            ["grade_prem"] = ("精选果 ($310k)", "Premium ($310k)"),
            ["grade_std_short"] = ("标准果", "Standard"),
            ["grade_prem_short"] = ("精选果", "Premium"),

            // Macro / Customs / Route Events
            ["ev_macro_tag"] = ("本月宏观新闻", "Monthly Macro Brief"),
            ["ev_m_none"] = ("市场运行平稳", "Normal market conditions."),
            ["ev_m_co"] = ("C/O 核查趋严，DDP 未办原产地证将征收 12% MFN 关税。", "Strict C/O checks: DDP without C/O faces 12% MFN tariff."),
            ["ev_m_mrl"] = ("MRL 药残抽检升级：建议在质检中心加购 $6,000 实验室深检。", "Tight MRL testing: consider $6,000 deep lab test at Packing."),
            ["ev_m_fx"] = ("美元汇率与海运附加费波动：CIF/DDP 未锁汇保险需多付 $9,000。", "USD FX & freight surge: +$9,000 on unhedged CIF/DDP shipments."),
            ["ev_m_storm"] = ("产区暴雨减产：两大产区采购成本各上涨 $15,000。", "Orchard storm: procurement cost rises +$15,000 at both agro-zones."),
            ["ev_m_rush"] = ("节庆急单：客户接收上限 +$22,000，但交付 SLA 缩短 20%。", "Holiday rush: buyer ceiling +$22,000, but SLA time reduced 20%."),

            ["ev_c_red_title"] = ("海关布控：红灯查验", "Customs Alert: Red-Channel Inspection"),
            ["ev_c_red_body"] = ("货柜被抽中开箱查验。选择免费排队等待，或支付加班费快速放行。", "Container flagged for physical check. Wait free or pay overtime."),
            ["ev_c_red_free"] = ("免费排队查验 (+10s)", "Wait Free (+10s)"),
            ["ev_c_red_pay"] = ("加班快速查验 (-$5,500 / +2s)", "Pay Overtime (-$5,500 / +2s)"),

            ["ev_c_cold_title"] = ("海关补件：冷链检疫证", "Customs Alert: Extra Cold-Chain Cert"),
            ["ev_c_cold_body"] = ("要求补充冷链温控检疫证书。可选加急出证或等待普通审批。", "Extra cold-chain certificate required. Express fee or hold queue."),
            ["ev_c_cold_free"] = ("普通审批等待 (+8s)", "Standard Hold (+8s)"),
            ["ev_c_cold_pay"] = ("加急出证 (-$4,000 / +1s)", "Express Cert (-$4,000 / +1s)"),

            ["ev_r_temp_title"] = ("途中告警：冷藏箱升温", "En-Route Alert: Reefer Temp Spike"),
            ["ev_r_temp_body"] = ("集装箱温度升至临界值！未提前预冷需紧急注氮保鲜，否则品质跌至 80%。", "Container temp rising! Pay emergency nitrogen or quality drops to 80%."),
            ["ev_r_temp_pay"] = ("紧急液氮降温 (-$7,000)", "Emergency Nitrogen (-$7,000)"),
            ["ev_r_temp_skip"] = ("跳过处理 (品质 80% · 索赔风险)", "Ignore (80% Quality · Claim Risk)"),
            ["ev_r_temp_safe"] = ("已提前深冷预冷！本次温升告警自动免疫 ($0)。", "Deep-freeze active! Temperature spike mitigated automatically ($0)."),

            ["ev_r_cong_title"] = ("口岸拥堵告警", "Port Gate Congestion Alert"),
            ["ev_r_cong_body"] = ("进港通道大排长龙。可免费排队或付费走快速通行通道。", "Long truck queue at destination gate. Wait free or buy fast-track."),
            ["ev_r_cong_free"] = ("排队等待 (+12s)", "Queue Free (+12s)"),
            ["ev_r_cong_pay"] = ("快速通道 (-$6,000 / +2s)", "Fast-Track (-$6,000 / +2s)"),

            // Negotiation 3-Axis
            ["neg_title"] = ("国际外贸总部 · 三轴合同议价（每位客户最多 2 轮）", "Export HQ · 3-Axis Negotiation (Max 2 Rounds / Buyer)"),
            ["neg_buyer_a"] = ("客户 A · 海运港", "Buyer A · Seaport"),
            ["neg_buyer_b"] = ("客户 B · 陆路口岸", "Buyer B · Land Port"),
            ["neg_locked"] = ("该客户已退出本月交易", "Buyer walked away for this month"),
            ["neg_round"] = ("第 {0} / 2 轮", "Round {0} / 2"),
            ["neg_axis_grade"] = ("货物等级：", "Grade:"),
            ["neg_axis_price"] = ("报价 USD：", "Offer USD:"),
            ["neg_axis_inco"] = ("贸易术语：", "Incoterms:"),
            ["neg_axis_pay"] = ("结算方式：", "Payment:"),
            ["neg_pay_tt"] = ("T/T即期 (-3% · 10天息)", "T/T Sight (-3% · 10d)"),
            ["neg_pay_lc"] = ("L/C 30天 ($2.2k · 1.2%)", "L/C 30d ($2.2k · 1.2%)"),
            ["neg_pay_net"] = ("Net-30 (高价 · 延迟风险)", "Net-30 (Max · Late Risk)"),
            ["neg_goodwill"] = ("客户接受度：", "Acceptance:"),
            ["neg_gw_ok"] = ("可成交", "Likely Accept"),
            ["neg_gw_mid"] = ("偏高/可能还价", "High / Counter Risk"),
            ["neg_gw_bad"] = ("过高/恐退出", "Too High / Walk-Away"),
            ["neg_btn_submit"] = ("提交报价并签约", "Submit Offer"),
            ["neg_btn_accept_counter"] = ("接受还价并签约", "Accept Counter & Sign"),
            ["neg_counter_title"] = ("客户第1轮还价：", "Round 1 Counter-Offer:"),
            ["neg_accepted"] = ("成交！已签署合同，SLA 倒计时启动。", "Accepted! Contract signed, SLA clock started."),
            ["neg_walked"] = ("报价仍超上限，客户已锁定退出本月。", "Still above limit. Buyer walked away for this month."),
            ["neg_reject_need_prem"] = ("该客户本月仅收精选果，请切换至精选果。", "Buyer accepts Premium only this month."),
            ["neg_reject_need_std"] = ("该客户本月仅收标准果，请切换至标准果。", "Buyer accepts Standard only this month."),
            ["neg_broker_title"] = ("应急分销经纪（保底渠道）", "Emergency Liquidation Broker"),
            ["neg_broker_body"] = ("两位客户均无法成交！可通过应急经纪低价清货（FOB / T/T即期），避免卡死并完成本月 ERP 结算。", "No primary buyer available. Use Emergency Broker (FOB / T/T Sight) to avoid soft-lock and complete ERP settlement."),
            ["neg_broker_btn"] = ("签署应急经纪单并出发", "Sign Broker Deal & Depart"),

            // Bank Hub
            ["bank_title"] = ("冷链与贸融银行 · 融资与冷链保值", "Cold-Chain & Trade Bank Hub"),
            ["bank_body"] = ("自有资本 $180,000 不足以全额采购 10 柜鲜果。请提取营运贷款并按需配置冷链预冷与汇率保险。", "Own equity ($180,000) cannot cover full 10-container lot. Draw working capital loan and optional cold-chain / FX protection."),
            ["bank_loan_info"] = ("需补缺口：{0}  |  当前现金：{1}  |  已贷本金：{2}\n利率：{3}", "Deficit: {0}  |  Cash: {1}  |  Loan Drawn: {2}\nRate: {3}"),
            ["bank_btn_draw_min"] = ("提取采购缺口 ({0})", "Draw Deficit ({0})"),
            ["bank_btn_draw_buf"] = ("含包装/关税缓冲 (+$50k)", "Draw +$50k Buffer"),
            ["bank_btn_freeze"] = ("深冷预冷 Reefer (-$8,000)", "Deep-Freeze Reefer (-$8,000)"),
            ["bank_btn_freeze_on"] = ("深冷预冷已启用 [✓]", "Deep-Freeze Active [✓]"),
            ["bank_btn_fx"] = ("锁汇与海运险 (-$3,500)", "FX & Freight Hedge (-$3,500)"),
            ["bank_btn_fx_on"] = ("锁汇保险已启用 [✓]", "FX Hedge Active [✓]"),
            ["bank_btn_done"] = ("完成配置 · 前往产区", "Continue to Agro-Zone"),

            // Agro Hub
            ["agro_title"] = ("产区采购站 · 确认装柜", "Agro-Zone Procurement Station"),
            ["agro_short_warn"] = ("资金不足！当前现金 {0}，采购需 {1}。\n建议立即前往银行融资；若强制采购将触发 3.5%/月 + $2,000 应急透支。", "Cash Shortfall! Cash {0} < Cost {1}.\nRoute to Bank Hub recommended; buying now triggers 3.5%/30d + $2,000 emergency overdraft."),
            ["agro_btn_goto_bank"] = ("导航回冷链银行", "GPS to Bank Hub"),
            ["agro_btn_buy"] = ("确认采购并装车 ({0})", "Buy Lot & Load ({0})"),
            ["agro_ready"] = ("资金充足！现金 {0}，采购成本 {1}。装车后前往分拣质检中心。", "Funds ready! Cash {0}, cost {1}. Head to Packing & QC next."),

            // Packing & QC Hub
            ["pack_title"] = ("分拣质检中心 · 出口包装与药残检测", "Packing & QC Center"),
            ["pack_body"] = ("必须完成标准出口包装 ($20,000)。若遇 MRL 严检，推荐加购实验室深检 ($6,000) 以防品质扣款。", "Mandatory export packing ($20,000). Optional deep lab MRL test ($6,000) prevents residue fines/claims."),
            ["pack_btn_mrl"] = ("加购 MRL 深检 (-$6,000)", "Add MRL Lab Test (-$6,000)"),
            ["pack_btn_mrl_on"] = ("已加购 MRL 深检 [✓]", "MRL Lab Added [✓]"),
            ["pack_btn_done"] = ("完成包装 (-$20,000) · 前往海关", "Pack Lot (-$20,000) · Go to Customs"),

            // Customs & C/O Hub
            ["cust_title"] = ("海关与原产地中心 · C/O FTA 零关税", "Customs & C/O Clearance Hall"),
            ["cust_body"] = ("办理原产地证 C/O FTA ($4,000) 可享 DDP 0% 进口关税！跳过此步将面对 12% MFN 关税或合规风险。", "Filing C/O FTA ($4,000) grants 0% DDP import tariff! Skipping risks 12% MFN tariff on DDP shipments."),
            ["cust_btn_co"] = ("办理 C/O 享 0% 关税 (-$4,000)", "File C/O for 0% Tariff (-$4,000)"),
            ["cust_btn_skip"] = ("跳过 C/O 赶时间 (MFN 12% 风险)", "Skip C/O to Save Time (12% Risk)"),

            // HUD, Map, Pause, Touch
            ["hud_cash"] = ("现金 {0}", "Cash {0}"),
            ["hud_od_badge"] = ("透支预警 {0}", "OVERDRAFT {0}"),
            ["hud_quality"] = ("品质 {0}%", "Qual {0}%"),
            ["hud_sla_wait"] = ("未计SLA", "SLA Ready"),
            ["btn_map"] = ("地图[M]", "Map[M]"),
            ["btn_unstuck"] = ("脱困", "Unstuck"),
            ["btn_touch"] = ("触控", "Touch"),
            ["btn_pause"] = ("暂停", "Pause"),
            ["btn_reopen"] = ("打开站点 [E]", "Open Station [E]"),
            ["touch_left"] = ("左", "L"),
            ["touch_right"] = ("右", "R"),
            ["touch_gas"] = ("油门", "GAS"),
            ["touch_rev"] = ("倒车", "REV"),
            ["gps_straight"] = ("↑ 直行 {0:0}m", "↑ Straight {0:0}m"),
            ["gps_left"] = ("← {0:0}m 后左转", "← Left in {0:0}m"),
            ["gps_right"] = ("→ {0:0}m 后右转", "→ Right in {0:0}m"),
            ["gps_uturn"] = ("<< 请掉头返回路线", "<< U-Turn to route"),
            ["gps_arrive"] = ("★ 即将抵达：{0}", "★ Arriving: {0}"),
            ["map_title"] = ("7大节点区域总览地图（按 M / Esc 关闭 · 计时冻结）", "7-Hub Regional Map (M / Esc to Close · Clock Frozen)"),
            ["map_mode_heading"] = ("车头向上", "Heading-Up"),
            ["map_mode_north"] = ("方向：N", "North-Up"),
            ["map_legend"] = ("蓝=总部 · 紫=银行冷链 · 黄=产区A · 橙=产区B · 青=质检包装 · 灰红=海关C/O · 绿=海港A · 红=陆路口岸B · 金线=GPS", "Blue=HQ · Violet=Bank · Gold=Zone A · Orange=Zone B · Teal=Pack · Slate=Customs · Green=Port A · Red=Port B · Gold Line=GPS"),
            ["pause_title"] = ("已暂停（计时与 3D 动画均已冻结）", "Paused (Timer & 3D Animations Frozen)"),
            ["btn_resume"] = ("继续驾驶", "Resume Driving"),
            ["btn_to_menu"] = ("返回主菜单", "Main Menu"),
            ["confirm_quit_title"] = ("确认退出游戏？", "Exit the application?"),
            ["confirm_reset_web"] = ("确认重置当前会话并返回主界面？", "Reset current session and return to start menu?"),
            ["toast_brake"] = ("请减速并按 Space 刹停在亮光区打开站点", "Slow down & brake [Space] inside pad to open station"),
            ["toast_od"] = ("现金不足，已触发应急透支贷款！", "Cash shortfall! Emergency overdraft triggered."),
            ["toast_delivered"] = ("交付成功！正在生成月度 ERP 损益表…", "Delivered! Generating Monthly ERP P&L…"),
            ["toast_focus_pause"] = ("失焦已自动暂停（不计超时、不卡键）", "Auto-paused on focus loss (safe, no stuck keys)"),

            // ERP Monthly P&L Summary
            ["erp_title"] = ("月度 ERP 损益表（Monthly P&L Statement）", "Monthly ERP P&L Statement"),
            ["erp_session"] = ("编号：{0}", "Session: {0}"),
            ["erp_metric_col"] = ("损益科目（USD）", "Line Item (USD)"),
            ["erp_val_col"] = ("金额", "Amount"),
            ["erp_l_gross"] = ("主营销售收入 (Gross Sales Revenue)", "Gross Sales Revenue"),
            ["erp_l_tt"] = ("− T/T 即期早付折扣 (3%)", "− T/T Early-Payment Discount (3%)"),
            ["erp_l_cogs"] = ("− 采购与出口包装成本 (COGS)", "− Procurement & Packing COGS"),
            ["erp_l_cold"] = ("− 冷链 / 运费 / MRL / 锁汇成本", "− Cold-Chain, Freight, MRL & FX Hedge"),
            ["erp_l_tax"] = ("− 关税与原产地证 (0% FTA vs 12% MFN)", "− Customs Tariff & C/O Filing"),
            ["erp_l_inc"] = ("− 突发事件 / SLA 违约金 / 品质索赔", "− Incident Costs, SLA Penalty & Claim"),
            ["erp_l_fin"] = ("− 贷款利息 / L/C 费 / 应急透支利息", "− Bank Loan, L/C Fee & Overdraft Interest"),
            ["erp_l_net"] = ("本月净利润 (Monthly Net Profit)", "Monthly Net Profit"),
            ["erp_kpi"] = ("净利率：{0:0.0}%   |   ROE (自有$180k)：{1:0.0}%   |   评级：{2}", "Net Margin: {0:0.0}%   |   ROE ($180k eq.): {1:0.0}%   |   Rank: {2}"),
            ["erp_sla_ok"] = ("准时 {0:0.0}s / {1:0}s · 违约金 $0", "On Time {0:0.0}s / {1:0}s · Penalty $0"),
            ["erp_sla_late"] = ("超时 {0:0.0}s / {1:0}s · 违约金 -$9,000", "Late {0:0.0}s / {1:0}s · Penalty -$9,000"),

            // History
            ["hist_title"] = ("本机匿名 ERP 历史记录", "Anonymous ERP Session History"),
            ["hist_empty"] = ("暂无记录。完成一次月度出口后自动保存。", "No sessions yet. Complete a trip to record."),
            ["hist_clear"] = ("清空记录", "Clear History"),

            // Cloud ERP Sync & Safe Nickname (r7 Cloud — uses 100% NotoSansSC-R7-Subset glyphs!)
            ["nick_label"] = ("网名：", "Nick:"),
            ["nick_placeholder"] = ("1-24位中文/EN", "1-24 chars"),
            ["nick_save"] = ("保存", "Save"),
            ["nick_bad"] = ("网名有误（1-24位中文/EN）", "Invalid nickname (1-24 ZH/EN/digits/_/-)"),
            ["cloud_sync_btn"] = ("立即重发", "Sync Now"),
            ["cloud_idle"] = ("线上待接", "Cloud Ready"),
            ["cloud_checking"] = ("正在检查线上…", "Checking Cloud…"),
            ["cloud_local"] = ("仅本地 · 无 SQL", "Local only · No SQL"),
            ["cloud_online"] = ("线上已通 ({0})", "Cloud SQL Online ({0})"),
            ["cloud_syncing"] = ("正在上传记录…", "Syncing to Cloud…"),
            ["cloud_synced"] = ("已上传线上 {0}", "Synced to Cloud {0}"),
            ["cloud_queued"] = ("排队待发 ({0})", "Offline Queued ({0}) · Auto-Retry"),
            ["cloud_rejected"] = ("线上已退回：{0}", "Server Rejected: {0}"),
            ["cloud_error"] = ("暂未接通 · 本机已保存", "Cloud Unreachable · Saved Locally"),

            // Auto Drive, 20ft Reefer Trailer, Seal & Time Scale (Q1–Q18, 100% R7 SDF glyphs)
            ["btn_autodrive_on"] = ("Auto[G]", "Auto Drive [G]"),
            ["btn_autodrive_off"] = ("自动开[G]", "Auto ON [G]"),
            ["btn_speed_x1"] = ("×1", "×1"),
            ["btn_speed_x2"] = ("×2", "×2"),
            ["btn_speed_x4"] = ("×4", "×4"),
            ["lbl_assist"] = ("自动", "Assist"),
            ["lbl_assist_tag"] = ("[自动]", "[Assist]"),
            ["lbl_jackknife_warn"] = ("转角过大！请缓倒车", "High hitch angle! Slow reverse"),
            ["lbl_jackknife_crit"] = ("严重折角！请停并回正", "Jackknife alert! Stop & straighten"),
            ["lbl_ad_red"] = ("自动：红灯等待", "Auto: Waiting at red"),
            ["lbl_ad_drive"] = ("自动行驶中", "Auto driving"),
            ["lbl_ad_park"] = ("自动进位停车", "Auto parking"),
            ["lbl_ad_takeover"] = ("已接管 · ×1", "Manual takeover · ×1"),
            ["lbl_ad_reroute"] = ("原路受堵，已转走安全路线", "Road blocked, rerouted safely"),
            ["lbl_ad_blocked"] = ("路线不通，无可用车道！", "Route blocked, no safe path!"),
            ["lbl_ad_blocked_body"] = ("当前路线受堵，车已安全停稳。请选择手动驾驶、放开路线或继续等待。", "Current path is blocked and the rig stopped safely. Choose manual drive, clear road, or wait."),
            ["btn_ad_manual"] = ("手动驾驶", "Drive Manually"),
            ["btn_ad_clear"] = ("放开路线", "Clear Block"),
            ["lbl_next_title"] = ("本步已完成 · 前往站点", "Step Complete · Next Stop"),
            ["btn_continue"] = ("继续前往", "Continue"),
            ["reason_bank"] = ("前往冷链与贸融银行：办理贷款与冷链保值。", "Go to Trade Bank Hub to draw loan & cold-chain hedge."),
            ["reason_agro_a"] = ("前往标准农业产区A：采购并装柜标准果。", "Go to Agro-Zone A to buy and load standard durian."),
            ["reason_agro_b"] = ("前往精品农业产区B：采购并装柜精选果。", "Go to Agro-Zone B to buy and load premium durian."),
            ["reason_pack"] = ("前往分拣质检中心：包装、检疫并锁签。", "Go to Packing & QC Center to pack, inspect & seal."),
            ["reason_customs"] = ("前往海关与原产地中心：办理C/O并通关。", "Go to Customs Hall to file C/O and clear customs."),
            ["reason_port_a"] = ("前往国际海运港A：交付货柜并结算损益。", "Go to Seaport A to deliver and settle ERP P&L."),
            ["reason_border_b"] = ("前往跨境陆路口岸B：交付货柜并结算损益。", "Go to Land Port B to deliver and settle ERP P&L."),
            ["lbl_loading_crates"] = ("正在装柜… 点击跳过", "Loading crates… Click to skip"),
            ["lbl_sealing"] = ("正在关门锁签… 点击跳过", "Closing & sealing… Click to skip"),
            ["btn_skip_anim"] = ("跳过", "Skip"),
            ["lbl_trailer_not_in"] = ("请将冷链箱停入亮光区", "Pull 20ft reefer trailer into bay"),
            ["lbl_seal_active"] = ("已锁签", "Sealed"),
            ["lbl_empty_box"] = ("空箱", "Empty"),
            ["erp_assist_note"] = ("本局使用：自动 [自动]（无额外费用 · 同榜按净利润排）", "Assist used: Auto Drive [Assist] ($0 fee · ranked together by Net Profit)"),
            ["erp_manual_note"] = ("本局全程手动驾驶", "Manual driving throughout"),

            // Item 81 · 3-Tab Guide, Route Diagram & Contextual Driving Hints (100% verified R7 SDF glyphs!)
            ["btn_guide"] = ("导览", "Guide"),
            ["guide_title"] = ("游戏导览 · 从产地到口岸", "Export Guide · Farm to Port"),
            ["guide_tab_overview"] = ("总览", "Overview"),
            ["guide_tab_controls"] = ("操作", "Controls"),
            ["guide_tab_business"] = ("贸易", "Business"),
            ["guide_skip"] = ("跳过", "Skip"),
            ["guide_close"] = ("返回游戏", "Back to Game"),
            ["guide_hints_on"] = ("提示：开", "Hints: ON"),
            ["guide_hints_off"] = ("提示：关", "Hints: OFF"),
            ["guide_ov_role"] = ("本月经营国际冷链出口业务。每月选定一单，准时交付并在成本、关税与利息后保持净利润。", "You run a durian export business. Pick one order each month, deliver on time, and keep net profit after cost, tariff, and interest."),
            ["guide_ov_step1"] = ("在总部核对客户 A 与 B 需求；签单后可手动驾驶，或按 G 开启自动开。", "Start by comparing Buyers A and B at HQ. After signing, drive manually or press G for Auto Drive."),
            ["guide_ov_close_note"] = ("关闭导览后回到选单主界面，不会自动签单或启动倒计时。", "Closing this guide returns to contract selection without signing or starting the timer."),
            ["guide_ov_close_trip"] = ("关闭导览后回到原界面与原速度（已冻结车、交通与计时）。", "Closing this guide restores your previous screen and simulation speed (rig, traffic, and timer stay frozen while open)."),
            ["guide_agro_ab"] = ("产区 A/B", "Zone A/B"),
            ["guide_route_title"] = ("出口路线总览（按当前合同高亮）", "Export Route Map (Active Contract Highlighted)"),
            ["guide_lg_done"] = ("已完成", "Done"),
            ["guide_lg_next"] = ("当前目标", "Next Stop"),
            ["guide_lg_pend"] = ("待前往", "Pending"),
            ["guide_lg_dim"] = ("未选路线", "Other Route"),
            ["guide_erp_short"] = ("ERP结算", "ERP P&L"),
            ["guide_st_hq"] = ("选单议价", "Negotiate"),
            ["guide_st_bank"] = ("融资保值", "Loan & Hedge"),
            ["guide_st_agro"] = ("采购装柜", "Buy & Load"),
            ["guide_st_pack"] = ("包装锁签", "Pack & Seal"),
            ["guide_st_cust"] = ("通关C/O", "C/O Clear"),
            ["guide_st_porta"] = ("海运交货", "Ship A"),
            ["guide_st_portb"] = ("陆路交货", "Land B"),
            ["guide_st_erp"] = ("损益结算", "Settle P&L"),
            ["guide_ct_drive"] = ("手动驾驶：WASD / 方向键转向加减速，Space 刹车，R 脱困。", "Manual driving: WASD / Arrows to steer and drive, Space to brake, R to unstuck."),
            ["guide_ct_auto"] = ("自动开：签单后按 G 或点按钮启停；自动开时可切 ×1 / ×2。", "Auto Drive: press G or tap the button after signing; switch ×1 / ×2 only while Auto Drive is on."),
            ["guide_ct_take"] = ("随时接管：按油门、刹车或转向即退回手动 ×1，保持当前速度。", "Take over anytime: pressing gas, brake, or steer returns to manual ×1 while keeping speed."),
            ["guide_ct_flow"] = ("操作提示：每步后点继续前往；M 开地图，E 重开站窗，Esc 暂停，F11 全屏。", "Flow & shortcuts: click Continue after each trade; M Map, E Reopen station, Esc Pause, F11 Full."),
            ["guide_ct_freeze"] = ("浏览冻结：可从主界面、驾驶与暂停页重开；期间车、交通与计时皆冻结，关闭后回到原界面与速度。", "Safe pause: reopen from Start, Driving, or Pause. Rig, traffic, and timer freeze; closing restores exact screen and speed."),
            ["guide_bz_co"] = ("原产地证 C/O 与 FTA：办理 C/O ($4,000) 可享 DDP 0% 关税；DDP 未办 C/O 将面临 12% MFN 关税。", "C/O & FTA: filing C/O ($4,000) grants 0% DDP tariff; DDP without C/O faces 12% MFN import tariff."),
            ["guide_bz_loan"] = ("资金与贷款：自有资本不足时可在银行贷款；若现金不足仍强行采购将触发应急透支。", "Working capital & loan: borrow at Bank when equity is short; buying without cash triggers costly emergency overdraft."),
            ["guide_bz_erp"] = ("月度 ERP 损益：销售收入 − 折扣 − 采购包装 − 冷链运费 − 关税 C/O − 事件/违约/索赔 − 利息 = 净利润。", "Monthly ERP P&L: Revenue − Discount − COGS − Cold/Freight − Tariff/C/O − Events/SLA/Claim − Interest = Net Profit."),
            ["guide_bz_ex"] = ("演示金额（与本月报价无关）：贷款 $100,000，设月利率 1%（30天），当月利息为 $1,000。", "Illustrative example (fixed numbers, not live quote): $100,000 × assumed 1%/month (30 days) = $1,000 interest."),
            ["guide_hint_hq"] = ("核对客户需求与报价，签单后出发。", "Compare buyers and sign to start the trip."),
            ["guide_hint_bank"] = ("资金不足时办理贷款与冷链保值。", "Draw working capital loan and cold-chain hedge."),
            ["guide_hint_agro_a"] = ("前往产区 A 采购并装入标准果。", "Drive to Agro-Zone A to buy and load standard durian."),
            ["guide_hint_agro_b"] = ("前往产区 B 采购并装入精选果。", "Drive to Agro-Zone B to buy and load premium durian."),
            ["guide_hint_pack"] = ("到质检包装中心完成包装、检疫并锁签。", "Go to Packing & QC to pack, inspect, and seal."),
            ["guide_hint_cust"] = ("办理 C/O 享零关税并完成通关。", "File C/O for 0% tariff and clear customs."),
            ["guide_hint_porta"] = ("前往海运港 A 交货并结算损益。", "Deliver at Seaport A to settle ERP P&L."),
            ["guide_hint_portb"] = ("前往陆路口岸 B 交货并结算损益。", "Deliver at Land Port B to settle ERP P&L."),
        };

        public static string T(string key)
        {
            if (Map.TryGetValue(key, out var p))
                return Current == LangCode.EN ? p.en : p.zh;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(CultureInfo.InvariantCulture, T(key), args);
        }

        public static string HubName(R7HubId hub, bool shortName = false) => hub switch
        {
            R7HubId.HQ => T(shortName ? "hub_s_hq" : "hub_hq"),
            R7HubId.Bank => T(shortName ? "hub_s_bank" : "hub_bank"),
            R7HubId.AgroA => T(shortName ? "hub_s_agro_a" : "hub_agro_a"),
            R7HubId.AgroB => T(shortName ? "hub_s_agro_b" : "hub_agro_b"),
            R7HubId.Packing => T(shortName ? "hub_s_pack" : "hub_pack"),
            R7HubId.Customs => T(shortName ? "hub_s_customs" : "hub_customs"),
            R7HubId.SeaportA => T(shortName ? "hub_s_port_a" : "hub_port_a"),
            R7HubId.LandPortB => T(shortName ? "hub_s_border_b" : "hub_border_b"),
            _ => ""
        };

        public static string MacroEventText(R7MacroEvent ev) => ev switch
        {
            R7MacroEvent.CoScrutinyMfn12 => T("ev_m_co"),
            R7MacroEvent.MrlResidueTight => T("ev_m_mrl"),
            R7MacroEvent.FxFreightSurge => T("ev_m_fx"),
            R7MacroEvent.OrchardStorm => T("ev_m_storm"),
            R7MacroEvent.HolidayRush => T("ev_m_rush"),
            _ => T("ev_m_none")
        };

        public static string DemandText(BuyerDemand d) => d switch
        {
            BuyerDemand.StandardOnly => T("dem_std"),
            BuyerDemand.PremiumOnly => T("dem_prem"),
            _ => T("dem_both")
        };

        public static string PayTermText(R7PayTerm t) => t switch
        {
            R7PayTerm.TTSight => T("neg_pay_tt"),
            R7PayTerm.LC30 => T("neg_pay_lc"),
            _ => T("neg_pay_net")
        };

        public static string PresetText(R7DemoPreset p) => p switch
        {
            R7DemoPreset.FtaZeroTariff => T("preset_fta"),
            R7DemoPreset.MfnRedChannelStorm => T("preset_mfn"),
            R7DemoPreset.Net30LateCashCrunch => T("preset_late"),
            _ => T("preset_random")
        };

        public static string NextStopReason(R7HubId hub) => hub switch
        {
            R7HubId.Bank => T("reason_bank"),
            R7HubId.AgroA => T("reason_agro_a"),
            R7HubId.AgroB => T("reason_agro_b"),
            R7HubId.Packing => T("reason_pack"),
            R7HubId.Customs => T("reason_customs"),
            R7HubId.SeaportA => T("reason_port_a"),
            R7HubId.LandPortB => T("reason_border_b"),
            _ => ""
        };
    }
}
