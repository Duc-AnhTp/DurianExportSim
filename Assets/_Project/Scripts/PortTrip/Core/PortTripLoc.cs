using System.Collections.Generic;

namespace Game.PortTrip.Core
{
    /// <summary>
    /// Chuỗi song ngữ ZH (mặc định) / VI tách riêng cho màn Chuyến hàng qua cảng
    /// (không chạm Resources/loc.txt của bản 12 tháng).
    /// </summary>
    public static class PortTripLoc
    {
        public static LangCode Current { get; set; } = LangCode.ZH;

        static readonly Dictionary<string, (string zh, string vi)> Map = new Dictionary<string, (string, string)>
        {
            // Chung
            ["title"] = ("黄金季跨境 · 港口货运", "Mùa Vàng Xuyên Biên Giới · Chuyến hàng qua cảng"),
            ["subtitle"] = ("单趟越南→中国榴莲出口合同对比与实景驾驶", "Một chuyến xuất khẩu sầu riêng VN → TQ: Chọn hợp đồng & lái xe thật"),
            ["unit_note"] = ("单位：百万越南盾 | 货批成本：900 | 资金费：10 / 每等待30天 | 超时罚款：5（仅扣一次）", "Đơn vị: triệu VND | Vốn lô: 900 | Phí vốn: 10 / mỗi 30 ngày chờ | Phạt trễ xe: 5 (đúng 1 lần)"),
            ["btn_zh"] = ("中文", "中文"),
            ["btn_vi"] = ("VI", "VI"),
            ["btn_exit"] = ("退出游戏", "Thoát game"),
            ["btn_history"] = ("历史回放", "Lịch sử"),
            ["btn_mute"] = ("静音", "Tắt tiếng"),
            ["btn_unmute"] = ("声音", "Âm thanh"),
            ["btn_cancel"] = ("取消", "Hủy"),
            ["btn_confirm"] = ("确认", "Xác nhận"),
            ["btn_back"] = ("返回", "Quay lại"),
            ["btn_close"] = ("关闭", "Đóng"),

            // Màn chọn hợp đồng (Start)
            ["scenario_label"] = ("回款模式：", "Chế độ thu tiền:"),
            ["mode_auto"] = ("自玩 · 回款未知", "Tự chơi · chưa rõ ngày thu"),
            ["scenario_d30"] = ("演示 · 30天", "Demo 30 ngày"),
            ["scenario_d60"] = ("演示 · 60天", "Demo 60 ngày"),
            ["contract_a_title"] = ("合同 A · 赊销账期", "Hợp đồng A · Trả chậm"),
            ["contract_b_title"] = ("合同 B · 现金即付", "Hợp đồng B · Nhận ngay"),
            ["contract_a_badge"] = ("售价更高 · 等待回款", "Giá cao · Chờ thu"),
            ["contract_b_badge"] = ("现金安全 · 零资金费", "Tiền ngay · 0 phí vốn"),
            ["row_price"] = ("售价", "Giá bán"),
            ["row_term"] = ("回款期", "Kỳ hạn thu"),
            ["row_cost"] = ("货批成本", "Vốn lô"),
            ["row_cash_day0"] = ("交付当日净现金", "Tiền ròng tại giao (Ngày 0)"),
            ["row_cap_fee"] = ("资金占用费", "Phí vốn"),
            ["row_est_profit"] = ("按时驾车最终利润", "Lãi cuối (lái đúng giờ)"),
            ["row_history"] = ("历史回款记录", "Lịch sử thanh toán"),
            ["history_disclaimer"] = ("仅供参考，不决定本次结果", "Chỉ tham khảo, không bảo đảm kết quả lần này"),
            ["hist_auto_disclaimer"] = ("教学假设：约70%第30天 / 30%延至第60天；历史不保证本次", "Giả định minh họa: 70% N30 / 30% N60; lịch sử không bảo đảm lần này"),
            ["term_a_auto"] = ("承诺30天，有延迟至60天风险", "Cam kết 30 ngày, rủi ro trễ thêm 30 ngày"),
            ["term_a_d30"] = ("第30天（演示固定准时）", "Ngày 30 (demo cố định đúng hạn)"),
            ["term_a_d60"] = ("第60天（演示固定延期）", "Ngày 60 (demo cố định trễ hạn)"),
            ["profit_a_auto"] = ("105（30天） / 95（60天）", "105 (ngày 30) / 95 (ngày 60)"),
            ["term_b_d0"] = ("交付当日（第0天）", "Ngay khi giao (Ngày 0)"),
            ["cap_a_rule"] = ("10 / 30天（30天=10，60天=20）", "10 / 30 ngày (30n=10, 60n=20)"),
            ["cap_b_rule"] = ("0（无需等待回款）", "0 (không phải chờ tiền)"),
            ["hist_a_val"] = ("7/10 准时 · 3/10 延迟", "7/10 đúng hạn · 3/10 trễ"),
            ["hist_b_val"] = ("10/10 当场结清", "10/10 thanh toán ngay"),
            ["sum_mode_auto_tag"] = ("自玩开奖：{0}", "Kết quả tự chơi: {0}"),
            ["sum_mode_demo_tag"] = ("演示固定：{0}", "Demo cố định: {0}"),
            ["day30_short"] = ("第30天准时回款", "Thu đúng Ngày 30"),
            ["day60_short"] = ("第60天逾期回款", "Thu trễ Ngày 60"),
            ["btn_sign_a"] = ("签约合同 A 并出发", "Ký Hợp đồng A & Xuất phát"),
            ["btn_sign_b"] = ("签约合同 B 并出发", "Ký Hợp đồng B & Xuất phát"),
            ["controls_hint"] = ("WASD/方向键 · Space刹车 · R脱困 · G加急 · Tab切换 · Enter确认 · Esc暂停 · F11全屏", "WASD/Mũi tên · Space phanh · R thoát kẹt · G gấp · Tab chuyển · Enter chọn · Esc dừng · F11 toàn màn"),
            ["route_preview"] = ("路线：① 仓库装货  →  ② 检疫盖章  →  ③ 港口交付（常规90s / 加急45s）", "Lộ trình: ① Kho nhận hàng  →  ② Kiểm dịch  →  ③ Cảng giao (Thường 90s / Gấp 45s)"),
            ["route_preview_rush"] = ("※ 加急45秒：卡片所示利润不含可选检疫优先通道费 2 百万（第0天扣除）", "※ Chuyến gấp 45s: lãi trên thẻ chưa gồm phí ưu tiên kiểm dịch tùy chọn 2 triệu (trừ N0)"),

            // HUD lái xe
            ["hud_contract_a"] = ("合同 A", "Hợp đồng A"),
            ["hud_contract_b"] = ("合同 B", "Hợp đồng B"),
            ["hud_deadline"] = ("限时", "Hạn"),
            ["hud_elapsed"] = ("已用", "Đã chạy"),
            ["hud_remaining"] = ("剩余", "Còn lại"),
            ["hud_late"] = ("已超时 -5", "Quá hạn -5"),
            ["hud_next"] = ("下一步", "Bước tiếp"),
            ["step_warehouse"] = ("① 前往仓库装货", "① Vào Kho nhận hàng"),
            ["step_quarantine"] = ("② 前往检疫站", "② Qua Kiểm dịch"),
            ["step_port"] = ("③ 前往港口交付", "③ Ra Cảng giao hàng"),
            ["hud_collisions"] = ("碰撞", "Va chạm"),
            ["hud_speed"] = ("车速", "Tốc độ"),
            ["btn_pause"] = ("暂停", "Tạm dừng"),
            ["btn_restart"] = ("重开", "Chơi lại"),
            ["btn_unstuck"] = ("脱困", "Thoát kẹt"),
            ["btn_touch"] = ("触控", "Cảm ứng"),

            // Biển chỉ dẫn 3D (ngắn gọn, dễ đọc từ camera)
            ["sign_gate"] = ("口岸入口 GATE", "CỔNG CẢNG"),
            ["sign_warehouse"] = ("1 仓库 KHO", "1 KHO HÀNG"),
            ["sign_quarantine"] = ("2 检疫 KD", "2 KIỂM DỊCH"),
            ["sign_port"] = ("3 港口 CẢNG", "3 CẢNG GIAO"),

            // Nút cảm ứng
            ["touch_left"] = ("左", "TRÁI"),
            ["touch_right"] = ("右", "PHẢI"),
            ["touch_gas"] = ("油门", "GA"),
            ["touch_rev"] = ("倒车", "LÙI"),

            // Thông báo Toast khi lái
            ["toast_loaded"] = ("已装满黄金榴莲！请前往②检疫站。", "Đã chất đầy sầu riêng! Tiếp theo: ② Kiểm dịch."),
            ["toast_sealed"] = ("检疫通过已封签！请前往③港口交付。", "Đã kiểm dịch & niêm phong! Tiếp theo: ③ Cảng giao."),
            ["toast_delivered"] = ("货物交付成功！正在生成对比结算…", "Giao hàng thành công! Đang mở bảng so sánh…"),
            ["toast_need_warehouse"] = ("请先到①仓库装货，不可跳过站点！", "Cần vào ① Kho nhận hàng trước, không được bỏ qua trạm!"),
            ["toast_need_quarantine"] = ("请先到②检疫站盖章，再进港口交付！", "Cần qua ② Kiểm dịch trước khi ra Cảng giao!"),
            ["toast_collision"] = ("碰撞！损失 {0} 秒（不额外扣钱）", "Va chạm! Mất {0} giây (không phạt tiền thêm)"),
            ["toast_unstuck"] = ("已将货车移回最近车道中心。", "Đã đưa xe về giữa làn đường gần nhất."),

            // Pause & Confirm
            ["pause_title"] = ("已暂停（计时冻结，不累加超时）", "Đang tạm dừng (đồng hồ đứng yên, không cộng trễ)"),
            ["btn_resume"] = ("继续驾驶", "Tiếp tục lái"),
            ["btn_restart_now"] = ("立即重开本趟", "Chơi lại ngay"),
            ["btn_to_select"] = ("返回选合同", "Đổi hợp đồng"),
            ["confirm_leave_title"] = ("确定放弃本趟并返回选合同？", "Bỏ chuyến đang lái và quay về chọn hợp đồng?"),
            ["confirm_quit_title"] = ("确定退出游戏（MuaVang.exe）？", "Thoát hẳn trò chơi (MuaVang.exe)?"),
            ["confirm_clear_history"] = ("确定清空本机匿名历史记录？", "Xóa toàn bộ lịch sử ẩn danh trên máy này?"),

            // Tổng kết / So sánh
            ["sum_title"] = ("同趟对比结算 · 合同 A vs 合同 B", "Tổng kết cùng chuyến · Hợp đồng A và B"),
            ["sum_session"] = ("匿名编号：{0}  |  已安全保存至本机", "Mã phiên ẩn danh: {0}  |  Đã lưu an toàn trên máy"),
            ["sum_actual_badge"] = ("实际选择", "Lựa chọn thật"),
            ["sum_hyp_badge"] = ("假设对比", "Giả định so sánh"),
            ["sum_score_label"] = ("本趟得分（已签合同扣费后净利）", "Điểm chuyến (lãi sau phí của hợp đồng đã ký)"),
            ["sum_drive_ok"] = ("准时送达（{0:0.0}s / {1:0}s） · 超时罚款：0", "Đúng hạn ({0:0.0}s / {1:0}s) · Phạt trễ xe: 0"),
            ["sum_drive_late"] = ("超时送达（{0:0.0}s / {1:0}s） · 超时罚款：−5（仅扣一次）", "Quá hạn ({0:0.0}s / {1:0}s) · Phạt trễ xe: −5 (đúng 1 lần)"),
            ["sum_col_metric"] = ("项目（百万越南盾）", "Khoản mục (triệu VND)"),
            ["sum_col_a30"] = ("合同 A · 30天", "HĐ A · 30 ngày"),
            ["sum_col_a60"] = ("合同 A · 60天", "HĐ A · 60 ngày"),
            ["sum_col_b"] = ("合同 B · 即付", "HĐ B · Ngay"),
            ["sum_m_price"] = ("售价", "Giá bán"),
            ["sum_m_cost"] = ("货批成本", "Vốn lô"),
            ["sum_m_cash0"] = ("交付净现金（第0天）", "Tiền mặt tại giao (Ngày 0)"),
            ["sum_m_rec0"] = ("交付应收款（第0天）", "Khoản phải thu (Ngày 0)"),
            ["sum_m_cap"] = ("资金占用费（回款日扣）", "Phí vốn (trừ ngày thu)"),
            ["sum_m_late"] = ("驾车超时罚款（第0天扣）", "Phạt trễ xe (trừ Ngày 0)"),
            ["sum_m_profit"] = ("最终净利润", "Lãi cuối sau phí"),
            ["sum_chart_title"] = ("第0 / 30 / 60天累计净现金曲线（百万越南盾）", "Dòng tiền mặt ròng lũy kế Ngày 0 / 30 / 60 (triệu VND)"),
            ["sum_reason_title"] = ("为什么排序会反转？", "Vì sao thứ tự đảo chiều?"),
            ["sum_reason_d30"] = ("• 准时第30天回款：A仅付1期资金费(10) → A 105 > B 100（若驾车超时各−5 → 100 > 95）。\n• 若延迟到第60天回款：A多付1期资金费(共20) → B 100 > A 95（若驾车超时 → 95 > 90），排名反转！\n• 区别：驾车超时罚款(5)只因驾驶逾期在第0天扣一次；资金费(10/30天)因等待回款在回款日扣；碰撞不额外扣钱。",
                                  "• Nếu A thu đúng Ngày 30: chỉ chịu 1 kỳ phí vốn (10) → A 105 > B 100 (trễ xe cùng −5 → 100 > 95).\n• Nếu A thu trễ Ngày 60: chịu 2 kỳ phí vốn (20) → B 100 > A 95 (trễ xe → 95 > 90), thứ tự đảo ngược!\n• Phân biệt: Phạt trễ xe (5) chỉ do lái quá hạn, trừ 1 lần ở Ngày 0; Phí vốn (10/30 ngày) do chờ thu tiền, trừ ở ngày thu; Va chạm không phạt tiền thêm."),
            ["sum_accounting_note"] = ("会计口径：第0天付货批900（及驾车超时罚款5）。合同B当日收1000现金；合同A记应收1015并在第30/60天收款时扣资金费。",
                                       "Thời điểm hạch toán: Ngày 0 chi vốn lô 900 (+ phạt trễ xe 5 nếu quá hạn). HĐ B nhận ngay 1000 tiền mặt; HĐ A ghi phải thu 1015 và trừ phí vốn vào ngày thu (30 hoặc 60)."),
            ["sum_collision_stat"] = ("驾驶统计：碰撞 {0} 次（损失 {1:0.0}s，罚款 0） · 误入站点 {2} 次", "Thống kê lái: Va chạm {0} lần (mất {1:0.0}s, phạt tiền 0) · Sai trạm {2} lần"),
            ["btn_drive_again"] = ("再跑一趟", "Chạy lại chuyến"),
            ["btn_change_contract"] = ("重选合同", "Chọn lại hợp đồng"),

            // Lịch sử / Replay
            ["hist_title"] = ("本机匿名历史记录（关闭重开仍保留）", "Lịch sử kết quả ẩn danh (giữ lại sau khi mở lại game)"),
            ["hist_empty"] = ("暂无记录。完成一趟港口运输后将自动保存于本机。", "Chưa có chuyến nào. Hoàn thành một chuyến để lưu tự động trên máy."),
            ["hist_clear"] = ("清空记录", "Xóa lịch sử"),
            ["hist_row"] = ("{0}  |  合同{1} · {2}  |  {3}  |  {4:0.0}s  |  利润 {5}", "{0}  |  HĐ {1} · {2}  |  {3}  |  {4:0.0}s  |  Lãi {5}"),
            ["hist_late"] = ("超时−5", "Trễ −5"),
            ["hist_ontime"] = ("准时", "Đúng hạn"),
            ["hist_btn_view"] = ("查看对比", "Xem lại"),
            ["btn_fullscreen"] = ("全屏", "Toàn màn"),
            ["btn_windowed"] = ("窗口", "Cửa sổ"),
            ["trip_standard"] = ("常规 90s", "Thường 90s"),
            ["trip_rush"] = ("加急 45s [G]", "Gấp 45s [G]"),
            ["qchoice_title"] = ("加急检疫通道选择（计时已冻结）", "Chọn làn kiểm dịch Chuyến gấp (đồng hồ tạm dừng)"),
            ["qchoice_info"] = ("剩余时间：{0:0.0}s / {1:0}s · 到港口预计约需 {2:0}s · 超时罚款仅扣一次：5 百万", "Còn: {0:0.0}s / {1:0}s · Tới cảng ước tính: ~{2:0}s · Phạt quá hạn 1 lần: 5 triệu"),
            ["qchoice_reg_btn"] = ("[1] 普通通道 · 免费（排队 +12秒）", "[1] Làn thường · Miễn phí (+12s)"),
            ["qchoice_pri_btn"] = ("[2] 优先通道 · 立即放行（−2 百万）", "[2] Làn ưu tiên · Qua ngay (−2 triệu)"),
            ["qchoice_hint"] = ("按 1/2 或 ←/→+Enter 确认 · Esc 暂停 · 本选择仅扣一次", "Phím 1/2 hoặc ←/→+Enter chọn · Esc tạm dừng · Chỉ trừ 1 lần"),
            ["toast_lane_reg"] = ("普通通道：模拟排队 +12秒，无额外费用！前往③港口。", "Làn thường: chờ +12s, phí 0! Tiến ra ③ Cảng giao."),
            ["toast_lane_pri"] = ("优先通道：立即放行，扣 2 百万越南盾！前往③港口。", "Làn ưu tiên: qua ngay, phí 2 triệu! Tiến ra ③ Cảng giao."),
            ["sum_m_express"] = ("加急检疫费（第0天）", "Phí ưu tiên KD (N0)"),
            ["deliver_banner"] = ("交付成功！龙门吊正在卸货 · 按 Space/Enter 跳过", "Giao thành công! Cẩu đang bốc dỡ · Bấm Space/Enter bỏ qua"),
            ["rush_tag_reg"] = ("加急·普通(+12s)", "Gấp·Thường(+12s)"),
            ["rush_tag_pri"] = ("加急·优先(−2)", "Gấp·Ưu tiên(−2)"),
            ["focus_lost_pause"] = ("窗口失去焦点，已安全暂停（不计时、不卡键）", "Cửa sổ mất tiêu điểm, đã tạm dừng an toàn (không kẹt phím)"),

            // Thông tin sinh viên (hiển thị duy nhất 1 lần mỗi màn Start & Tổng kết, KHÔNG ghi vào log/mã phiên)
            ["student_name_line"] = ("学生：阮陈金银", "Nguyễn Trần Kim Ngân"),
            ["student_id_line"] = ("学号：24249004", "MSSV: 24249004"),
            ["student_summary_line"] = ("学生：阮陈金银   |   学号：24249004", "Nguyễn Trần Kim Ngân   |   MSSV: 24249004"),

            // r6 Regional Map & Trade Flow labels
            ["r6_title"] = ("黄金季跨境 · 从果园到口岸", "Mùa Vàng Xuyên Biên Giới · Từ vườn đến biên giới"),
            ["r6_lm_hq"] = ("公司总部 · 小镇", "Công ty HQ · Thị trấn"),
            ["r6_lm_orch1"] = ("西园 · 标准果(820)", "Vườn Tây · Tiêu chuẩn (820)"),
            ["r6_lm_orch2"] = ("东园 · 精选果(850)", "Vườn Đông · Hàng tuyển (850)"),
            ["r6_lm_pack"] = ("分拣包装与查验", "Đóng gói & Kiểm tra"),
            ["r6_lm_port"] = ("海港码头（客户A）", "Cảng biển (Khách A)"),
            ["r6_lm_border"] = ("陆路口岸（客户B）", "Cửa khẩu (Khách B)"),
            ["r6_sources_header"] = ("第二步：选择采购榴莲园（需求随机，两园均须先经分拣包装）", "Bước 2: Chọn vườn mua sầu riêng (nhu cầu độc lập — mọi lô đều qua Đóng gói)"),
            ["r6_btn_reopen_zone"] = ("打开交易 [E]", "Mở giao dịch [E]"),
            ["r6_toast_brake_to_open"] = ("请减速并按 Space 刹停于高亮区以打开交易", "Hãy giảm tốc & phanh [Space] dừng trong ô để mở giao dịch"),
            ["r6_btn_switch_other_orch"] = ("改去另一果园（免费更新路线）", "Đổi sang vườn kia (đổi GPS ngay, phí 0)"),
            ["r6_btn_replay_same_mkt"] = ("重玩本市场", "Chơi lại thị trường này"),
            ["r6_btn_new_market"] = ("新市场", "Ván mới"),
            ["r6_sign_hq"] = ("公司总部 HQ", "CÔNG TY HQ"),
            ["r6_sign_orch1"] = ("1号榴莲园 · 平地", "VƯỜN 1 · ĐỒNG BẰNG"),
            ["r6_sign_orch2"] = ("2号榴莲园 · 高地", "VƯỜN 2 · ĐỒI CAO"),
            ["r6_sign_pack"] = ("分拣包装 · 查验", "ĐÓNG GÓI & KT"),
            ["r6_sign_port"] = ("海港 · 客户A", "CẢNG BIỂN · KHÁCH A"),
            ["r6_sign_border"] = ("陆路口岸 · 客户B", "CỬA KHẨU · KHÁCH B"),
            ["r6_jct_hq"] = ("← 1园 | ↑ 包装 | → 2园", "← Vườn 1 | ↑ ĐG | → Vườn 2"),
            ["r6_jct_north"] = ("← 海港A | 陆路口岸B →", "← Cảng A | Cửa khẩu B →"),
            ["btn_map"] = ("地图 [M]", "Bản đồ [M]"),
            ["map_title"] = ("区域总览地图（按 M 或 Esc 关闭 · 计时已冻结）", "Bản đồ tổng thể vùng (Bấm M hoặc Esc để đóng · đồng hồ tạm dừng)"),
            ["gps_straight"] = ("↑ 直行 {0:0}m", "↑ Đi thẳng {0:0}m"),
            ["gps_left"] = ("← 前方 {0:0}m 左转", "← Rẽ trái sau {0:0}m"),
            ["gps_right"] = ("→ 前方 {0:0}m 右转", "→ Rẽ phải sau {0:0}m"),
            ["gps_uturn"] = ("<< 掉头返回正确路线", "<< Quay đầu về đúng tuyến"),
            ["gps_arrive"] = ("★ 即将到达：{0}", "★ Sắp tới: {0}"),
            ["r6_choose_source_title"] = ("查看两位客户随机需求与报价（尚未锁定）→ 选择榴莲园", "Nhu cầu ngẫu nhiên & báo giá 2 khách (chưa khóa) → chọn vườn"),
            ["r6_src_orch1"] = ("前往 ① 西园（标准果 · 820）", "Tới ① Vườn Tây (Tiêu chuẩn · 820)"),
            ["r6_src_orch2"] = ("前往 ② 东园（精选果 · 850）", "Tới ② Vườn Đông (Hàng tuyển · 850)"),
            ["r6_buy_lot_title"] = ("到达果园 · 确认采购鲜果批次（计时未开始）", "Đã tới vườn · Xác nhận mua lô sầu riêng (chưa tính giờ)"),
            ["r6_btn_buy_lot"] = ("确认采购并装车（前往分拣包装）", "Mua lô & chất lên xe (tới Đóng gói)"),
            ["r6_btn_switch_orch"] = ("不买此园，返回重选", "Chưa mua · đổi sang vườn khác"),
            ["r6_pack_title"] = ("分拣包装与查验（包装运输费 50，免费查验，必经）", "Đóng gói & kiểm tra (chi phí chung 50, miễn phí kiểm dịch)"),
            ["r6_neg_title"] = ("签单前可任选：保留原价 或 仅1次议价（签后开始计时）", "Trước khi ký: giữ giá gốc HOẶC thương lượng 1 lần (ký mới tính giờ)"),
            ["r6_btn_neg_a_cash"] = ("议价：折让15，第0天立即回款(0资金费)", "Thương lượng: −15 thu ngay Ngày 0 (0 phí vốn)"),
            ["r6_btn_neg_b_exp"] = ("议价：承诺22s早交（准时+4 / 超时−5）", "Thương lượng: giao sớm 22s (+4 / trễ −5)"),
            ["r6_btn_keep_base"] = ("恢复原报价条款", "Giữ lại điều khoản gốc"),
            ["r6_btn_sign_a_port"] = ("签约客户 A → 送往海港码头", "Ký khách A → Giao Cảng biển"),
            ["r6_btn_sign_b_border"] = ("签约客户 B → 送往陆路口岸", "Ký khách B → Giao Cửa khẩu"),
            ["r6_dem_std"] = ("仅收标准果", "Chỉ nhận Tiêu chuẩn"),
            ["r6_dem_prem"] = ("仅收精选果", "Chỉ nhận Hàng tuyển"),
            ["r6_dem_both"] = ("标准/精选皆收", "Nhận cả hai hạng"),
            ["r6_reject_need_prem"] = ("拒收标准果（仅收精选）", "Không nhận Tiêu chuẩn (chỉ cần Hàng tuyển)"),
            ["r6_reject_need_std"] = ("拒收精选果（仅收标准）", "Không nhận Hàng tuyển (chỉ cần Tiêu chuẩn)"),
            ["r6_no_buyer_warn"] = ("[!] 警告：当前两位客户均不收此等级！请返回重选果园或重新开市。", "[!] Lưu ý: Cả 2 khách đều không nhận hạng này! Hãy đổi vườn hoặc mở thị trường mới."),
            ["r6_btn_new_market"] = ("重新生成市场需求", "Đổi thị trường mới"),
            ["r6_btn_return_hq"] = ("退回公司换园", "Quay lại HQ đổi vườn"),
            ["r6_toast_need_orch"] = ("请先前往选定榴莲园采购鲜果！", "Hãy lái tới vườn đã chọn để mua lô hàng trước!"),
            ["r6_toast_need_pack"] = ("必须先经分拣包装与查验，不可跳过！", "Bắt buộc qua Đóng gói & Kiểm tra trước khi giao!"),
            ["r6_toast_need_sign"] = ("请先在包装厂完成议价与签约客户 A/B！", "Hãy thương lượng & ký khách A/B tại trạm Đóng gói trước!"),
            ["r6_toast_wrong_dest"] = ("这不是您已签约客户的收货地点，请按路线箭头行驶！", "Đây không phải nơi nhận của khách đã ký, hãy đi theo mũi tên GPS!"),
            ["r6_map_legend"] = ("图例：蓝=公司HQ · 黄=西园(820) · 橙=东园(850) · 青=包装厂 · 绿=海港A · 红=口岸B · 金线=GPS", "Chú giải: Xanh dương=HQ · Vàng=V1(820) · Cam=V2(850) · Ngọc=ĐG · Lục=Cảng A · Đỏ=CK B · Tuyến vàng=GPS"),
        };

        public static string T(string key)
        {
            if (Map.TryGetValue(key, out var pair))
                return Current == LangCode.VI ? pair.vi : pair.zh;
            return key;
        }

        public static string F(string key, params object[] args)
        {
            return string.Format(System.Globalization.CultureInfo.InvariantCulture, T(key), args);
        }
    }
}
