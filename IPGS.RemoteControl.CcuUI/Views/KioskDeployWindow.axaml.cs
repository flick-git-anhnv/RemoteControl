using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Media;
using IPGS.RemoteControl.CcuClient;

namespace IPGS.RemoteControl.CcuUI.Views
{
    public partial class KioskDeployWindow : Window
    {
        private readonly KioskDeployService _deployService;

        private readonly string _sshHost;
        private readonly int _sshPort;
        private readonly string _sshUser;
        private readonly string _sshPassword;

        // ── Task A: nạp danh sách app exec từ ZCU ─────────────────────────
        // Ánh xạ display-text → exec-command + trạng thái verified.
        // null = chưa nạp (dùng default hardcoded hoặc user nhập tay).
        private sealed record LoadedApp(string DisplayText, string ExecCommand, bool ExistsOnSystem, bool IsRecommended);
        private List<LoadedApp>? _loadedApps;
        private CancellationTokenSource? _loadAppsCts;

        // Kết quả tự nhận diện máy đích (null = chưa dò / dò lỗi → dùng combo chọn tay).
        private KioskTargetInfo? _target;

        // KHÔNG có danh sách gợi ý hardcoded: các tên như "ipgskioskavalonia"/"kioskapp"
        // không đảm bảo tồn tại trên máy ZCU đích — chọn nhầm sẽ deploy autostart trỏ tới
        // binary không tồn tại (F12). Danh sách CHỈ đến từ '🔄 Nạp DS' (quét thật qua SSH).

        public KioskDeployWindow() : this(new ComputerProfile())
        {
        }

        public KioskDeployWindow(ComputerProfile prefill)
        {
            InitializeComponent();
            _deployService = new KioskDeployService();

            _sshHost     = prefill.Host;
            _sshPort     = prefill.SshPort > 0 ? prefill.SshPort : 22;
            _sshUser     = prefill.SshUsername ?? "";
            _sshPassword = prefill.SshPassword ?? "";

            PART_TargetHostText.Text = string.IsNullOrWhiteSpace(_sshHost)
                ? "Đang deploy cho: —"
                : $"Đang deploy cho: {_sshUser}@{_sshHost}:{_sshPort}";

            // App exec để TRỐNG — chỉ điền sau khi nạp danh sách thật từ ZCU
            PART_AppExec.ItemsSource = System.Array.Empty<string>();
            PART_AppExec.Text = "";

            // Wire up events
            // F21: 2 nút Deploy độc lập theo tab thay vì 1 nút chung — xem OnDeployMachineClick/
            // OnDeploySoftwareClick.
            PART_BtnDeployMachine.Click  += OnDeployMachineClick;
            PART_BtnDeploySoftware.Click += OnDeploySoftwareClick;
            PART_BtnResetColor.Click   += OnResetColorClick;
            PART_BtnLoadApps.Click     += OnLoadAppsClick;
            PART_BtnShowAllApps.Click  += OnShowAllAppsClick;
            PART_AppExec.Tapped        += OnAppExecTapped;
            PART_BtnSelectAll.Click    += (_, _) => SetAllConfigMachineCheckboxes(true);
            PART_BtnDeselectAll.Click  += (_, _) => SetAllConfigMachineCheckboxes(false);
            PART_CmbOsFamily.SelectionChanged += OnCmbOsFamilySelectionChanged;

            // Nhãn mặc định (Ubuntu/GNOME) kèm đúng tên user autologin — đổi lại khi nhận diện / chọn HĐH khác.
            ApplyOsUiAdaptation(KioskTargetOs.UbuntuGnome);

            // Tự động bấm '🔄 Nạp DS' ngay khi mở cửa sổ (nếu đã có đủ thông tin SSH)
            Opened += OnWindowOpened;
        }

        private void OnCmbOsFamilySelectionChanged(object? sender, SelectionChangedEventArgs e)
        {
            var os = PART_CmbOsFamily.SelectedIndex switch
            {
                1 => KioskTargetOs.Lubuntu,
                2 => KioskTargetOs.Windows,
                _ => KioskTargetOs.UbuntuGnome
            };
            ApplyOsUiAdaptation(os);
        }

        /// <summary>
        /// Đổi nhãn + ẩn các tuỳ chọn mà kịch bản deploy của HĐH đó KHÔNG xử lý (tick cũng không có tác dụng):
        /// <list type="bullet">
        /// <item>Lubuntu (scripts/lubuntu-kiosk): chỉ có panel, icon desktop, unclutter, sleep, autologin SDDM/LightDM,
        /// update-notifier, autostart, 1 desktop, khoá phím tắt, watchdog, ufw — không có Activities/Workspace/Dash/Dock/
        /// bàn phím ảo GNOME/hot corner/gnome-initial-setup.</item>
        /// <item>Windows (KioskDeployService.GenerateWindowsDeployScript): không có ẩn chuột, bàn phím ảo, Sticky Keys,
        /// Software Updater.</item>
        /// </list>
        /// </summary>
        private void ApplyOsUiAdaptation(KioskTargetOs os)
        {
            bool isWindows = os == KioskTargetOs.Windows;
            bool isLubuntu = os == KioskTargetOs.Lubuntu;
            bool isGnome   = !isWindows && !isLubuntu;
            string user    = string.IsNullOrWhiteSpace(_sshUser) ? "kztek" : _sshUser;

            PART_PanelSudoPassword.IsVisible = !isWindows;
            PART_ResetColorCard.IsVisible = !isWindows;
            PART_TxtToggleHintLinux.IsVisible = !isWindows;
            PART_TxtToggleHintWindows.IsVisible = isWindows;

            // Chỉ GNOME có các mục này; Windows dùng lại 4 ô đầu cho chính sách Registry tương ứng.
            PART_ChkHideActivities.IsVisible = !isLubuntu;
            PART_ChkHideWorkspace.IsVisible  = !isLubuntu;
            PART_ChkHideDash.IsVisible       = !isLubuntu;
            PART_ChkHideUbuntuDock.IsVisible = !isLubuntu;
            PART_ChkInitialSetup.IsVisible   = !isLubuntu;
            PART_ChkHotCorner.IsVisible      = isGnome;
            PART_ChkHideKeyboard.IsVisible   = isGnome;
            PART_ChkInstallUnclutter.IsVisible = !isWindows;
            PART_ChkSwUpdate.IsVisible       = !isWindows;

            if (isWindows)
            {
                PART_TxtHeaderSub.Text = "Cấu hình TỪ XA qua SSH: ẩn Taskbar, chặn phím tắt, autologin, autostart app kiosk (Registry Policies)";
                PART_TxtGroup1Header.Text = "① Ẩn giao diện Windows (Registry Policies):";
                PART_TxtHideTopBar.Text = "Tự động ẩn thanh Taskbar (Auto-hide Taskbar)";
                PART_TxtHideActivities.Text = "Chặn phím tắt Windows (NoWinKeys: Win+R, Win+E, Win+X...)";
                PART_TxtHideWorkspace.Text = "Chặn vuốt mép màn hình cảm ứng (AllowEdgeSwipe)";
                PART_TxtHideDash.Text = "Chặn Action Center & thông báo (DisableNotificationCenter)";
                PART_TxtHideUbuntuDock.Text = "Chặn hộp thoại Run (NoRun)";
                PART_TxtHideDesktopIcons.Text = "Ẩn toàn bộ icon trên Desktop (NoDesktop)";

                PART_TxtGroup2Header.Text = "② Hành vi máy / nguồn / bảo mật:";
                PART_TxtBlockSleep.Text = "Chặn Sleep & tắt màn hình khi cắm điện (Powercfg)";
                PART_TxtInitialSetup.Text = "Chặn Windows Update tự khởi động lại máy";
                PART_TxtAutologin.Text = $"Tự động đăng nhập Windows (AutoAdminLogon) cho user {user}";
                PART_TxtLockWorkspace.Text = "Chặn khóa máy (DisableLockWorkstation / Win+L)";
                PART_TxtLockWorkspaceSub.Text = "Người dùng không khóa được máy — màn hình khóa không che mất app kiosk.";
                PART_TxtLockdownShell.Text = "Chặn Task Manager (DisableTaskMgr / Ctrl+Shift+Esc)";
                PART_TxtLockdownShellSub.Text = "Chặn mở Task Manager để tắt app kiosk. Bỏ tick khi cần bảo trì máy.";
                PART_TxtFirewall.Text = "Bật tường lửa Windows (Firewall: mở port 22 + 17600)";
                PART_TxtFirewallSub.Text = "Bật tường lửa cho mọi profile, chỉ mở port SSH (22) và Remote Agent (17600).";
                PART_TxtWatchdogSub.Text = "Task Scheduler kiểm tra mỗi phút — app bị tắt/crash sẽ được bật lại, tránh lộ desktop trống.";
            }
            else if (isLubuntu)
            {
                PART_TxtHeaderSub.Text = "Cấu hình TỪ XA qua SSH: ẩn panel LXQt, autologin, autostart app kiosk — không cần cài PuTTY";
                PART_TxtGroup1Header.Text = "① Ẩn giao diện LXQt:";
                PART_TxtHideTopBar.Text = "Ẩn thanh panel LXQt";
                PART_TxtHideDesktopIcons.Text = "Tắt icon trên desktop (pcmanfm-qt)";

                PART_TxtGroup2Header.Text = "② Hành vi máy / màn hình:";
                PART_TxtInstallUnclutter.Text = "Cài + bật unclutter (tự ẩn con trỏ chuột khi không dùng)";
                PART_TxtBlockSleep.Text = "Chặn suspend/sleep & tắt màn hình chờ";
                PART_TxtAutologin.Text = $"Tự động đăng nhập (SDDM/LightDM) cho user {user}";
                PART_TxtLockWorkspace.Text = "Khóa còn 1 desktop tĩnh (Openbox)";
                PART_TxtLockWorkspaceSub.Text = "Tránh lỡ chuyển sang desktop khác làm app fullscreen \"biến mất\"";
                PART_TxtLockdownShell.Text = "Khoá lối thoát kiosk (phím tắt LXQt / Openbox)";
                PART_TxtLockdownShellSub.Text = "Chặn Ctrl+Alt+T, Alt+F4, Alt+Tab, phím Super/menu… để không thoát được app kiosk. Bỏ tick khi cần bảo trì máy.";
                PART_TxtFirewall.Text = "Bật tường lửa (ufw)";
                PART_TxtFirewallSub.Text = "Luôn giữ SSH, chặn phần còn lại — port Remote Agent do bước \"Cài remote\" tự mở.";
                PART_TxtWatchdogSub.Text = "Nếu app bị tắt/crash sẽ tự bật lại trong vài giây (systemd Restart=always) — tránh lộ desktop trống (F10).";
            }
            else
            {
                PART_TxtHeaderSub.Text = "Cấu hình TỪ XA qua SSH: ẩn Top Bar/Dock, autologin, autostart app kiosk — không cần cài PuTTY";
                PART_TxtGroup1Header.Text = "① Ẩn giao diện GNOME (cần cài extension Just Perfection):";
                PART_TxtHideTopBar.Text = "Ẩn Top Bar (thanh trên cùng GNOME)";
                PART_TxtHideActivities.Text = "Ẩn nút Activities";
                PART_TxtHideWorkspace.Text = "Ẩn Workspace Switcher";
                PART_TxtHideDash.Text = "Ẩn Dash (icon ứng dụng trong Overview)";
                PART_TxtHideUbuntuDock.Text = "Tắt Ubuntu Dock (thanh icon bên cạnh)";
                PART_TxtHideDesktopIcons.Text = "Tắt Desktop Icons (icon trên desktop)";

                PART_TxtGroup2Header.Text = "② Hành vi máy / màn hình:";
                PART_TxtInstallUnclutter.Text = "Cài + bật unclutter (tự ẩn con trỏ chuột khi không dùng)";
                PART_TxtHideKeyboard.Text = "Tắt bàn phím ảo GNOME (on-screen keyboard)";
                PART_TxtHotCorner.Text = "Tắt hot corner / notification banner / khóa màn hình";
                PART_TxtBlockSleep.Text = "Chặn suspend/sleep khi cắm điện";
                PART_TxtInitialSetup.Text = "Bỏ qua màn hình gnome-initial-setup";
                PART_TxtAutologin.Text = $"Autologin GDM cho user {user}";
                PART_TxtLockWorkspace.Text = "Khóa còn 1 workspace tĩnh";
                PART_TxtLockWorkspaceSub.Text = "Chặn gesture 2/3 ngón trên màn cảm ứng bị hiểu thành chuyển workspace, làm app fullscreen \"biến mất\"";
                PART_TxtLockdownShell.Text = "Khoá lối thoát kiosk (dconf lock)";
                PART_TxtLockdownShellSub.Text = "Chặn người dùng mở Activities/tìm kiếm/Terminal, thoát app kiosk hoặc đăng xuất (F09). Bỏ tick khi cần bảo trì máy.";
                PART_TxtFirewall.Text = "Bật tường lửa (ufw)";
                PART_TxtFirewallSub.Text = "Chỉ mở port cần thiết (SSH + port Remote Agent), chặn phần còn lại — giảm bề mặt tấn công máy kiosk.";
                PART_TxtWatchdogSub.Text = "Nếu app bị tắt/crash sẽ tự bật lại trong vài giây (systemd Restart=always) — tránh lộ desktop trống (F10).";
            }
        }

        private async void OnWindowOpened(object? sender, EventArgs e)
        {
            Opened -= OnWindowOpened;

            if (string.IsNullOrEmpty(_sshHost) || string.IsNullOrEmpty(_sshUser))
            {
                PART_LoadAppsStatus.Foreground = Brushes.DarkOrange;
                PART_LoadAppsStatus.Text =
                    "Chưa có thông tin SSH — vào 'Sửa' máy tính để bổ sung, rồi bấm 'Nạp DS'.";
                return;
            }

            // Nhận diện HĐH máy đích
            await DetectTargetOsAsync();

            OnLoadAppsClick(this, new RoutedEventArgs());
        }

        // ── Tự nhận diện HĐH máy đích ─────────────────────────────────────

        private async System.Threading.Tasks.Task DetectTargetOsAsync()
        {
            PART_BtnDeployMachine.IsEnabled = false;
            PART_BtnDeploySoftware.IsEnabled = false;
            PART_OsDetectStatus.Foreground = Brushes.SlateGray;
            PART_OsDetectStatus.Text = "Đang nhận diện hệ điều hành máy đích...";

            try
            {
                _target = await KioskTargetDetector.DetectAsync(_sshHost, _sshPort, _sshUser, _sshPassword);

                switch (_target.Os)
                {
                    case KioskTargetOs.UbuntuGnome:
                    case KioskTargetOs.Lubuntu:
                        PART_CmbOsFamily.SelectedIndex = _target.Os == KioskTargetOs.Lubuntu ? 1 : 0;
                        PART_CmbOsFamily.IsEnabled = false; // đã chắc chắn — không cho chọn lệch
                        PART_OsDetectStatus.Foreground = Brushes.SeaGreen;
                        PART_OsDetectStatus.Text = $"Tự nhận diện: {_target.Detail}";
                        ApplyOsUiAdaptation(_target.Os);
                        break;

                    case KioskTargetOs.Windows:
                        PART_CmbOsFamily.SelectedIndex = 2; // Windows 10/11
                        PART_CmbOsFamily.IsEnabled = false;
                        PART_OsDetectStatus.Foreground = Brushes.SeaGreen;
                        PART_OsDetectStatus.Text = $"Tự nhận diện: {_target.Detail} — Đã sẵn sàng deploy kịch bản Windows Kiosk.";
                        ApplyOsUiAdaptation(KioskTargetOs.Windows);
                        break;

                    default:
                        PART_OsDetectStatus.Foreground = Brushes.DarkOrange;
                        PART_OsDetectStatus.Text = $"Chưa xác định được: {_target.Detail} Hãy chọn tay ở ô trên.";
                        break;
                }
            }
            catch (Exception ex)
            {
                _target = null;
                PART_OsDetectStatus.Foreground = Brushes.DarkOrange;
                PART_OsDetectStatus.Text = $"Không nhận diện được ({ex.Message}). Hãy chọn tay ở ô trên.";
            }

            PART_BtnDeployMachine.IsEnabled = true;
            PART_BtnDeploySoftware.IsEnabled = true;
        }

        // ── Task A: Nạp danh sách ứng dụng từ ZCU ────────────────────────

        private async void OnLoadAppsClick(object? sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_sshHost) || string.IsNullOrEmpty(_sshUser))
            {
                PART_LoadAppsStatus.Foreground = Brushes.Red;
                PART_LoadAppsStatus.Text = "Thiếu thông tin SSH — vào 'Sửa' máy tính để bổ sung.";
                return;
            }

            // Huỷ lần nạp trước nếu đang chạy
            _loadAppsCts?.Cancel();
            _loadAppsCts = new CancellationTokenSource();
            var ct = _loadAppsCts.Token;

            PART_BtnLoadApps.IsEnabled = false;
            PART_LoadAppsStatus.Foreground = Brushes.SlateGray;
            bool isWin = _target?.Os == KioskTargetOs.Windows || PART_CmbOsFamily.SelectedIndex == 2;
            PART_LoadAppsStatus.Text = isWin
                ? "Đang kết nối SSH và quét danh sách ứng dụng trên máy Windows..."
                : "Đang kết nối SSH và quét danh sách ứng dụng trên máy đích...";

            try
            {
                var apps = await _deployService.LoadKioskAppsAsync(
                    _sshHost, _sshPort, _sshUser, _sshPassword, ct, isWindows: isWin);

                if (apps.Count == 0)
                {
                    PART_LoadAppsStatus.Foreground = Brushes.DarkOrange;
                    PART_LoadAppsStatus.Text =
                        "Không tìm thấy ứng dụng nào trên máy đích. " +
                        "Bạn có thể nhập tay lệnh vào ô bên trái.";
                    return;
                }

                // Xây dựng display text: recommended → "⭐ exec (tên — khuyến nghị)"
                _loadedApps = apps.Select(a =>
                {
                    string display;
                    if (a.IsRecommended)
                    {
                        display = $"★ {a.ExecCommand}";
                        if (!string.IsNullOrEmpty(a.Name))
                            display += $" ({a.Name})";
                        display += " — khuyến nghị";
                    }
                    else if (!string.IsNullOrEmpty(a.Name))
                        display = $"{a.Name} — {a.ExecCommand}";
                    else
                        display = a.ExecCommand;

                    // Đánh dấu binary không tồn tại để user biết (F12 prevention)
                    if (!a.ExistsOnSystem)
                        display += " — chưa cài";

                    return new LoadedApp(display, a.ExecCommand, a.ExistsOnSystem, a.IsRecommended);
                }).ToList();

                PART_AppExec.ItemsSource = _loadedApps.Select(x => x.DisplayText).ToList();

                // F23: chỉ tự chọn entry vừa ĐÃ CÀI THẬT trên máy VỪA được đánh dấu
                // "khuyến nghị" (tên/lệnh chứa ipgs/kiosk) — trước đây chọn đại bất kỳ app
                // nào tồn tại (kể cả tiện ích hệ thống như "Software & Updates") khi máy
                // chưa cài app kiosk thật, khiến autostart trỏ sai (verify thật: máy ZCU
                // sau khi gỡ ZcuAgent, không còn app nào "khuyến nghị" → tự chọn nhầm
                // 'software-properties-gtk --open-tab=4'). Không có match phù hợp → để
                // trống, bắt user chọn/nhập tay.
                var bestMatch = _loadedApps.FirstOrDefault(a => a.ExistsOnSystem && a.IsRecommended);
                PART_AppExec.Text = bestMatch?.DisplayText ?? "";

                int notFound = _loadedApps.Count(a => !a.ExistsOnSystem);
                PART_LoadAppsStatus.Foreground = Brushes.SeaGreen;
                PART_LoadAppsStatus.Text =
                    $"Tìm thấy {apps.Count} ứng dụng" +
                    (notFound > 0 ? $" ({notFound} chưa cài trên máy, đánh dấu \"chưa cài\")" : "") +
                    ". Chọn từ danh sách hoặc nhập tay lệnh vào ô trên.";
            }
            catch (OperationCanceledException)
            {
                PART_LoadAppsStatus.Text = "";
            }
            catch (Exception ex)
            {
                PART_LoadAppsStatus.Foreground = Brushes.Red;
                PART_LoadAppsStatus.Text = $"Lỗi khi nạp danh sách: {ex.Message}";
            }
            finally
            {
                PART_BtnLoadApps.IsEnabled = true;
            }
        }

        private void OnShowAllAppsClick(object? sender, RoutedEventArgs e)
        {
            if (_loadedApps != null && _loadedApps.Count > 0)
            {
                PART_AppExec.IsDropDownOpen = false;
                PART_AppExec.PopulateComplete();
                PART_AppExec.IsDropDownOpen = true;
            }
            else
            {
                OnLoadAppsClick(sender, e);
            }
        }

        private void OnAppExecTapped(object? sender, Avalonia.Input.TappedEventArgs e)
        {
            if (_loadedApps != null && _loadedApps.Count > 0 && !PART_AppExec.IsDropDownOpen)
            {
                PART_AppExec.IsDropDownOpen = false;
                PART_AppExec.PopulateComplete();
                PART_AppExec.IsDropDownOpen = true;
            }
        }

        /// <summary>
        /// Lấy lệnh exec thực sự từ ComboBox (ưu tiên lookup trong _loadedApps để có lệnh sạch).
        /// Nếu user nhập tay → dùng trực tiếp. KHÔNG có fallback hardcoded —
        /// rỗng nghĩa là chưa chọn, deploy sẽ bị chặn.
        /// </summary>
        private string GetAppExec()
        {
            string text = PART_AppExec.Text?.Trim() ?? "";

            // Nếu đã nạp từ ZCU — tra theo display text để lấy exec command thật
            if (_loadedApps != null)
            {
                var match = _loadedApps.FirstOrDefault(a => a.DisplayText == text);
                if (match != null) return match.ExecCommand;
            }

            // User nhập tay — giá trị là lệnh trực tiếp
            return text;
        }

        // ── Task B: Chọn tất cả / Bỏ chọn tất cả ─────────────────────────

        /// <summary>
        /// Toggle tất cả 14 checkbox trong Tab "Config máy tính".
        /// Mọi ô đều 2 chiều: tick = áp dụng, bỏ tick = hoàn tác về mặc định. "Cài unclutter"
        /// bỏ tick = tắt unclutter (xoá autostart + dừng tiến trình), không gỡ package.
        /// </summary>
        private void SetAllConfigMachineCheckboxes(bool value)
        {
            // Cột ① Ẩn giao diện GNOME
            PART_ChkHideTopBar.IsChecked     = value;
            PART_ChkHideActivities.IsChecked = value;
            PART_ChkHideWorkspace.IsChecked  = value;
            PART_ChkHideDash.IsChecked         = value;
            PART_ChkHideUbuntuDock.IsChecked   = value;
            PART_ChkHideDesktopIcons.IsChecked = value;
            // Cột ② Hành vi máy / màn hình
            PART_ChkInstallUnclutter.IsChecked = value;
            PART_ChkHideKeyboard.IsChecked     = value;
            PART_ChkHotCorner.IsChecked        = value;
            PART_ChkBlockSleep.IsChecked       = value;
            PART_ChkInitialSetup.IsChecked     = value;
            PART_ChkAutologin.IsChecked        = value;
            PART_ChkLockWorkspace.IsChecked    = value;
            PART_ChkLockdownShell.IsChecked    = value;
            PART_ChkFirewall.IsChecked         = value;
        }

        // ── F22: Reset màu màn hình ─────────────────────────────────────────

        private async void OnResetColorClick(object? sender, RoutedEventArgs e)
        {
            if (string.IsNullOrEmpty(_sshHost) || string.IsNullOrEmpty(_sshUser))
            {
                PART_ResetColorStatus.Foreground = Brushes.Red;
                PART_ResetColorStatus.Text = "Thiếu IP/SSH user — vào 'Sửa' máy tính để bổ sung thông tin SSH.";
                return;
            }

            PART_BtnResetColor.IsEnabled = false;
            PART_ResetColorStatus.Foreground = Brushes.SlateGray;
            PART_ResetColorStatus.Text = "Đang tắt Night Light + reset gamma/brightness qua SSH...";

            try
            {
                string result = await _deployService.ResetDisplayColorAsync(_sshHost, _sshPort, _sshUser, _sshPassword);
                PART_ResetColorStatus.Foreground = Brushes.SeaGreen;
                PART_ResetColorStatus.Text = string.IsNullOrWhiteSpace(result)
                    ? "Đã tắt Night Light + reset gamma/brightness về mặc định."
                    : $"Xong: {result}";
            }
            catch (Exception ex)
            {
                PART_ResetColorStatus.Foreground = Brushes.Red;
                PART_ResetColorStatus.Text = $"Lỗi: {ex.Message}";
            }
            finally
            {
                PART_BtnResetColor.IsEnabled = true;
            }
        }

        // ── Deploy ─────────────────────────────────────────────────────────
        //
        // F21: 2 nút Deploy độc lập theo tab (tool này còn dùng để deploy autostart
        // cho app KHÁC, không muốn mỗi lần đổi app phải chạy lại toàn bộ config máy tính):
        //   - "Deploy Config máy tính" (Tab 1): chạy 1-install-software.sh +
        //     2-configure-system.sh. KHÔNG bắt buộc chọn App exec — nếu App exec đang
        //     trống, tự tắt Autostart/Watchdog cho LẦN CHẠY NÀY (không throw chặn deploy),
        //     vì 2 mục đó cần App exec hợp lệ mới áp dụng đúng (F12).
        //   - "Deploy Config phần mềm" (Tab 2): CHỈ chạy 2-configure-system.sh (bỏ qua
        //     1-install-software.sh — không liên quan autostart/watchdog, tránh mất thời
        //     gian cài lại extension GNOME không cần thiết). Vẫn bắt buộc App exec nếu
        //     Autostart hoặc Watchdog đang được tick, vì đây là mục đích chính của nút này.

        private async void OnDeployMachineClick(object? sender, RoutedEventArgs e)
            => await RunDeployAsync(isMachineTab: true, PART_BtnDeployMachine, PART_StatusMsgMachine);

        private async void OnDeploySoftwareClick(object? sender, RoutedEventArgs e)
            => await RunDeployAsync(isMachineTab: false, PART_BtnDeploySoftware, PART_StatusMsgSoftware);

        private async System.Threading.Tasks.Task RunDeployAsync(bool isMachineTab, Button deployButton, TextBlock tabStatusMsg)
        {
            string sudoPass  = string.IsNullOrEmpty(PART_SudoPassword.Text) ? _sshPassword : PART_SudoPassword.Text;
            string kioskUser = string.IsNullOrWhiteSpace(_sshUser) ? "kztek" : _sshUser;
            string appExec   = GetAppExec();

            // F28: index 0 = Ubuntu/GNOME (mặc định), 1 = Lubuntu/LXQt, 2 = Windows 10/11.
            bool isLubuntu   = PART_CmbOsFamily.SelectedIndex == 1;
            bool isWindows   = _target?.Os == KioskTargetOs.Windows || PART_CmbOsFamily.SelectedIndex == 2;

            // Tab 2 — Config phần mềm (đọc trước để biết Autostart/Watchdog có cần App exec không)
            bool swUpdate  = PART_ChkSwUpdate.IsChecked == true;
            bool autostart = PART_ChkAutostart.IsChecked == true;
            bool watchdog  = PART_ChkWatchdog.IsChecked == true;

            bool needsAppExec = autostart || watchdog;

            if (isMachineTab)
            {
                autostart = false;
                watchdog = false;
                swUpdate = false;
                needsAppExec = false;
                appExec = "";
            }
            else
            {
                if (string.IsNullOrWhiteSpace(appExec) && needsAppExec)
                {
                    tabStatusMsg.Foreground = Brushes.Red;
                    tabStatusMsg.Text = _loadedApps == null
                        ? $"Chưa chọn App exec — bấm 'Nạp DS' để nạp danh sách ứng dụng từ máy đích, hoặc nhập tay lệnh."
                        : "Chưa chọn App exec — chọn một mục trong danh sách vừa nạp, hoặc nhập tay lệnh.";
                    PART_StatusMsg.Foreground = Brushes.Red;
                    PART_StatusMsg.Text = tabStatusMsg.Text;
                    return;
                }
            }

            // F12 prevention: cảnh báo nếu binary không được kiểm chứng
            string? execWarning = null;
            if (needsAppExec && !string.IsNullOrWhiteSpace(appExec) && _loadedApps != null)
            {
                var loaded = _loadedApps.FirstOrDefault(a => a.ExecCommand == appExec);
                if (loaded == null)
                    execWarning = $"Lệnh '{appExec}' chưa được kiểm chứng trên máy đích — bấm 'Nạp DS' để kiểm tra trước khi deploy.";
                else if (!loaded.ExistsOnSystem)
                    execWarning = $"Lệnh '{appExec}' không tìm thấy trên máy đích — autostart sẽ đăng ký nhưng app sẽ không chạy được (binary chưa được cài, F12).";
            }

            // Tab 1 — Config máy tính
            bool hideTopBar      = PART_ChkHideTopBar.IsChecked == true;
            bool hideActivities  = PART_ChkHideActivities.IsChecked == true;
            bool hideWorkspace   = PART_ChkHideWorkspace.IsChecked == true;
            bool hideDash        = PART_ChkHideDash.IsChecked == true;
            bool hideUbuntuDock    = PART_ChkHideUbuntuDock.IsChecked == true;
            bool hideDesktopIcons  = PART_ChkHideDesktopIcons.IsChecked == true;
            bool installUnclutter = PART_ChkInstallUnclutter.IsChecked == true;
            bool hideKeyboard    = PART_ChkHideKeyboard.IsChecked == true;
            bool hotCorner       = PART_ChkHotCorner.IsChecked == true;
            bool blockSleep      = PART_ChkBlockSleep.IsChecked == true;
            bool initialSetup    = PART_ChkInitialSetup.IsChecked == true;
            bool autologin       = PART_ChkAutologin.IsChecked == true;
            bool lockWorkspace   = PART_ChkLockWorkspace.IsChecked == true;
            bool lockdownShell   = PART_ChkLockdownShell.IsChecked == true;
            bool firewall        = PART_ChkFirewall.IsChecked == true;

            if (string.IsNullOrEmpty(_sshHost) || string.IsNullOrEmpty(_sshUser))
            {
                tabStatusMsg.Foreground = Brushes.Red;
                tabStatusMsg.Text = "Thiếu IP/SSH user — vào 'Sửa' máy tính để bổ sung thông tin SSH.";
                return;
            }

            PART_BtnDeployMachine.IsEnabled = false;
            PART_BtnDeploySoftware.IsEnabled = false;
            PART_LogConsole.Text = "";
            PART_StatusMsg.Text = "";

            // Hiển thị cảnh báo exec (nếu có) TRƯỚC khi bắt đầu deploy — không ghi đè
            // thông báo "bỏ qua Autostart/Watchdog" đã set ở trên nếu chưa có execWarning mới.
            if (execWarning != null)
            {
                tabStatusMsg.Foreground = Brushes.DarkOrange;
                tabStatusMsg.Text = execWarning;
            }
            else if (string.IsNullOrEmpty(tabStatusMsg.Text))
            {
                tabStatusMsg.Foreground = Brushes.SlateGray;
                tabStatusMsg.Text = "Đang deploy...";
            }

            var options = new KioskDeployOptions
            {
                Scope                 = isMachineTab ? DeployScope.MachineOnly : DeployScope.SoftwareOnly,
                Host                  = _sshHost,
                SshPort               = _sshPort,
                Username              = _sshUser,
                Password              = _sshPassword,
                SudoPassword          = sudoPass,
                KioskUser             = kioskUser,
                AppExec               = appExec,
                // F21: chỉ chạy 1-install-software.sh khi deploy từ Tab "Config máy tính".
                RunInstallSoftware    = isMachineTab,
                HideTopBar            = hideTopBar,
                HideActivities        = hideActivities,
                HideWorkspaceSwitcher = hideWorkspace,
                HideDash              = hideDash,
                InstallUnclutter      = installUnclutter,
                HideVirtualKeyboard   = hideKeyboard,
                DisableHotCorner      = hotCorner,
                DisableUbuntuDock     = hideUbuntuDock,
                DisableDesktopIcons   = hideDesktopIcons,
                BlockSleep            = blockSleep,
                SkipInitialSetup      = initialSetup,
                EnableAutologin       = autologin,
                LockSingleWorkspace   = lockWorkspace,
                LockdownShell         = lockdownShell,
                DisableSoftwareUpdate = swUpdate,
                EnableAutostart       = autostart,
                EnableWatchdog        = watchdog,
                EnableFirewall        = firewall,
                IsLubuntu             = isLubuntu,
                IsWindows             = isWindows,
                TargetOs              = isWindows ? KioskTargetOs.Windows : (isLubuntu ? KioskTargetOs.Lubuntu : KioskTargetOs.UbuntuGnome),
            };

            try
            {
                await _deployService.DeployAsync(options, Log);

                tabStatusMsg.Foreground = Brushes.Green;
                tabStatusMsg.Text = isMachineTab
                    ? (isWindows ? "Deploy Config máy tính Windows hoàn tất! Đã nạp lại giao diện." : "Deploy Config máy tính hoàn tất! Đã nạp lại giao diện, khởi động lại máy để áp dụng autologin.")
                    : "Deploy Config phần mềm hoàn tất! Đã áp dụng cấu hình autostart / watchdog phần mềm.";
                PART_StatusMsg.Foreground = Brushes.Green;
                PART_StatusMsg.Text = tabStatusMsg.Text;
            }
            catch (Exception ex)
            {
                tabStatusMsg.Foreground = Brushes.Red;
                tabStatusMsg.Text = "Deploy thất bại: " + ex.Message;
                PART_StatusMsg.Foreground = Brushes.Red;
                PART_StatusMsg.Text = tabStatusMsg.Text;
                Log("LỖI: " + ex.Message);
            }
            finally
            {
                PART_BtnDeployMachine.IsEnabled = true;
                PART_BtnDeploySoftware.IsEnabled = true;
            }
        }

        private void Log(string text)
        {
            Avalonia.Threading.Dispatcher.UIThread.Post(() =>
            {
                PART_LogConsole.Text += $"[{DateTime.Now:HH:mm:ss}] {text}\n";
                PART_LogConsole.CaretIndex = PART_LogConsole.Text.Length;
            });
        }
    }
}
