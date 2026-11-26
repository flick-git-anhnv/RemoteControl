using System;
using System.IO;
using System.Security.Cryptography;
using System.Text;
using System.Threading.Tasks;
using Avalonia.Controls;
using Avalonia.Interactivity;
using Avalonia.Threading;
using IPGS.RemoteControl.CcuClient;
using KztekComponentAvalonia.Controls;

namespace IPGS.RemoteControl.CcuUI.Views
{
    public partial class ZcuSetupWizardWindow : Window
    {
        private readonly ZcuRemoteInstallerService _installerService;
        public ComputerProfile? CreatedProfile { get; private set; }

        // Thông tin SSH lấy từ hồ sơ máy tính đã lưu (nhập ở "Thêm/Sửa máy tính") —
        // không còn ô nhập SSH riêng trong wizard này để tránh trùng lặp dữ liệu.
        private readonly string _prefillId;
        private readonly string _sshHost;
        private readonly int _sshPort;
        private readonly string _sshUser;
        private readonly string _sshPassword;

        public ZcuSetupWizardWindow() : this(new ComputerProfile())
        {
        }

        private async Task RefreshPinnedTlsFingerprintAsync(string host, int port)
        {
            try
            {
                Log("Đang đọc vân tay chứng chỉ TLS của Remote Agent...");
                var fp = await ZcuAgentDiscoveryService.ProbeTlsFingerprintAsync(host, port);
                if (!ComputerProfileStore.Instance.ReplaceTlsFingerprint(host, port, fp)) return;
                Log(fp is null
                    ? "Chưa đọc được vân tay TLS — đã bỏ ghim cũ, lần kết nối đầu tiên sẽ tự ghim lại."
                    : $"Đã ghim vân tay TLS mới: {fp[..Math.Min(16, fp.Length)]}…");
            }
            catch (Exception ex)
            {
                Log("Không cập nhật được vân tay TLS: " + ex.Message);
            }
        }

        public ZcuSetupWizardWindow(ComputerProfile prefill)
        {
            InitializeComponent();
            _installerService = new ZcuRemoteInstallerService();

            _prefillId = prefill.Id;
            _sshHost = prefill.Host;
            _sshPort = prefill.SshPort > 0 ? prefill.SshPort : 22;
            _sshUser = prefill.SshUsername ?? "";
            _sshPassword = prefill.SshPassword ?? "";

            PART_TargetHostText.Text = string.IsNullOrWhiteSpace(_sshHost)
                ? "Đang cài đặt cho: —"
                : $"Đang cài đặt cho: {_sshUser}@{_sshHost}:{_sshPort}";

            PART_BtnGenToken.Click += OnGenTokenClick;
            PART_BtnStartInstall.Click += OnStartInstallClick;

            // Generate initial random token
            GenerateRandomToken();

            if (prefill.Port > 0) PART_AgentPort.Text = prefill.Port.ToString();
            if (!string.IsNullOrWhiteSpace(prefill.Token)) PART_AgentToken.Text = prefill.Token;

            // Nạp lại cấu hình cài lần trước (nếu đã lưu); chưa có thì giữ giá trị mặc định trên form.
            if (!string.IsNullOrWhiteSpace(prefill.SetupAllowedClientIPs)) PART_AllowedIPs.Text = prefill.SetupAllowedClientIPs;
            if (prefill.SetupTargetFps is > 0) PART_TargetFps.Text = prefill.SetupTargetFps.Value.ToString();
            if (prefill.SetupJpegQuality is > 0) PART_JpegQuality.Text = prefill.SetupJpegQuality.Value.ToString();
            if (prefill.SetupMaxConcurrentClients.HasValue) PART_MaxConcurrentClients.Text = prefill.SetupMaxConcurrentClients.Value.ToString();
        }

        private void GenerateRandomToken()
        {
            byte[] bytes = new byte[16];
            using var rng = RandomNumberGenerator.Create();
            rng.GetBytes(bytes);
            StringBuilder sb = new StringBuilder();
            foreach (byte b in bytes)
                sb.Append(b.ToString("x2"));
            PART_AgentToken.Text = sb.ToString();
        }

        private void OnGenTokenClick(object? sender, RoutedEventArgs e)
        {
            GenerateRandomToken();
        }

        private async void OnStartInstallClick(object? sender, RoutedEventArgs e)
        {
            if (!int.TryParse(PART_AgentPort.Text?.Trim(), out int agentPort)) agentPort = 17600;
            string token = PART_AgentToken.Text?.Trim() ?? "";
            // F06: fallback về dải LAN riêng, không còn mở toàn mạng 0.0.0.0/0
            string allowedIps = PART_AllowedIPs.Text?.Trim() is { Length: > 0 } ips
                ? ips
                : SshInstallerOptions.DefaultLanAllowedClientIPs;
            if (!int.TryParse(PART_TargetFps.Text?.Trim(), out int targetFps)) targetFps = 30;
            if (!int.TryParse(PART_JpegQuality.Text?.Trim(), out int jpegQuality)) jpegQuality = 70;
            if (!int.TryParse(PART_MaxConcurrentClients.Text?.Trim(), out int maxConcurrentClients)) maxConcurrentClients = 3;
            maxConcurrentClients = maxConcurrentClients <= 0 ? 0 : Math.Min(5, maxConcurrentClients);

            if (string.IsNullOrEmpty(_sshHost) || string.IsNullOrEmpty(_sshUser) || string.IsNullOrEmpty(token))
            {
                PART_StatusMsg.Foreground = Avalonia.Media.Brushes.Red;
                PART_StatusMsg.Text = "Thiếu IP/SSH user (vào 'Sửa' máy tính để bổ sung) hoặc Token Agent.";
                return;
            }

            // Lưu cấu hình ngay khi bấm cài (kể cả cài lỗi) để lần mở sau tự nạp lại.
            // Chỉ cập nhật máy đã có trong danh sách; máy mới được lưu sau khi cài xong (nếu tick).
            var known = ComputerProfileStore.Instance.GetById(_prefillId)
                ?? ComputerProfileStore.Instance.GetAll().FirstOrDefault(p =>
                    p.Host.Equals(_sshHost, StringComparison.OrdinalIgnoreCase));
            if (known != null)
            {
                known.SetupAllowedClientIPs = allowedIps;
                known.SetupTargetFps = targetFps;
                known.SetupJpegQuality = jpegQuality;
                known.SetupMaxConcurrentClients = maxConcurrentClients;
                ComputerProfileStore.Instance.Save(known);
            }

            PART_BtnStartInstall.IsEnabled = false;
            PART_LogConsole.Text = "";
            PART_ProgressBar.Value = 0;
            // F04: reset status cũ (VD lỗi validation đỏ của lần bấm trước) ngay khi bắt đầu
            // lượt cài mới — nếu không, thông báo lỗi cũ treo suốt quá trình cài gây nhầm lẫn.
            PART_StatusMsg.Foreground = Avalonia.Media.Brushes.SlateGray;
            PART_StatusMsg.Text = "Đang cài đặt Remote Agent (tự động nhận diện Linux / Windows)...";

            // F06: cảnh báo (không chặn) khi cấu hình yếu — token ngắn dễ đoán hoặc whitelist mở toàn mạng.
            if (token.Length < 16)
                Log("CẢNH BÁO BẢO MẬT: Token ngắn hơn 16 ký tự — dễ bị đoán. Dùng nút Sinh Token để tạo token ngẫu nhiên mạnh.");
            if (allowedIps.Contains("0.0.0.0/0") || allowedIps.Contains("::/0"))
                Log("ℹAllowedClientIPs: Cấu hình mở cho mọi IP (0.0.0.0/0).");

            // Để ZcuRemoteInstallerService tự nhận diện HĐH máy đích (Linux vs Windows) sau khi mở SSH
            // rồi chọn đúng bộ cài (ZcuAgent linux-x64 hoặc WinAgent win-x64) / tự động dotnet publish.
            string? publishDir = FindPrebuiltZcuAgentPublishDir();
            if (publishDir != null)
            {
                Log("Đã tìm thấy bộ cài Remote Agent (Linux) dựng sẵn tại: " + publishDir);
            }

            var options = new SshInstallerOptions
            {
                Host = _sshHost,
                SshPort = _sshPort,
                Username = _sshUser,
                Password = _sshPassword,
                AgentPort = agentPort,
                AgentToken = token,
                AllowedClientIPs = allowedIps,
                TargetFps = targetFps,
                JpegQuality = jpegQuality,
                MaxConcurrentClients = maxConcurrentClients,
                PublishSourceDir = publishDir
            };

            try
            {
                await _installerService.InstallZcuAgentAsync(options, (msg, percent) =>
                {
                    Dispatcher.UIThread.Post(() =>
                    {
                        PART_ProgressBar.Value = percent;
                        PART_ProgressText.Text = $"{percent:0}%";
                        Log(msg);
                    });
                });

                PART_StatusMsg.Foreground = Avalonia.Media.Brushes.Green;
                PART_StatusMsg.Text = "Cài đặt Remote Agent hoàn tất!";

                // Máy ĐÃ có trong danh sách: luôn cập nhật token/cổng mới — agent vừa nhận token này, giữ token cũ
                // trong CCU thì bấm "Kết nối" sẽ báo sai token. Tick chỉ quyết định có THÊM máy mới vào danh sách không.
                var existing = ComputerProfileStore.Instance.GetById(_prefillId)
                    ?? ComputerProfileStore.Instance.GetAll().FirstOrDefault(p =>
                        p.Host.Equals(_sshHost, StringComparison.OrdinalIgnoreCase));
                if (existing != null || PART_CheckSaveProfile.IsChecked == true)
                {
                    // Cập nhật CHÍNH máy đang cài (giữ Id/Tên/Ghi chú/MAC) — không tạo bản sao mới.
                    var profile = new ComputerProfile
                    {
                        Id = existing?.Id ?? Guid.NewGuid().ToString("N"),
                        Name = !string.IsNullOrWhiteSpace(existing?.Name) ? existing!.Name : $"Client ({_sshHost})",
                        Host = _sshHost,
                        Port = agentPort,
                        Token = token,
                        SshPort = _sshPort,
                        SshUsername = _sshUser,
                        SshPassword = _sshPassword,
                        Notes = existing?.Notes ?? "Tự động tạo bởi Setup Wizard",
                        MacAddress = existing?.MacAddress,
                        LastAppInstallerPath = existing?.LastAppInstallerPath,
                        LastUninstallPackage = existing?.LastUninstallPackage,
                        LastLaunchPackage = existing?.LastLaunchPackage,
                        SetupAllowedClientIPs = allowedIps,
                        SetupTargetFps = targetFps,
                        SetupJpegQuality = jpegQuality,
                        SetupMaxConcurrentClients = maxConcurrentClients,
                        CreatedAt = existing?.CreatedAt ?? DateTimeOffset.Now,
                        LastConnectedAt = DateTimeOffset.Now
                    };
                    ComputerProfileStore.Instance.Save(profile);
                    CreatedProfile = profile;
                }

                // G028: agent vừa cài lại có thể mang chứng chỉ TLS khác → ghim lại vân tay theo agent hiện tại,
                // nếu không CCU sẽ từ chối TLS (vân tay cũ trong profiles.json) và màn hình điều khiển bị đen.
                await RefreshPinnedTlsFingerprintAsync(_sshHost, agentPort);

                await Task.Delay(1500);
                Close(CreatedProfile);
            }
            catch (Exception ex)
            {
                PART_StatusMsg.Foreground = Avalonia.Media.Brushes.Red;
                PART_StatusMsg.Text = "Cài đặt thất bại: " + ex.Message;
                Log("LỖI: " + ex.Message);
            }
            finally
            {
                PART_BtnStartInstall.IsEnabled = true;
            }
        }

        /// <summary>Dùng chung với "Cài / Cập nhật Remote Agent" hàng loạt (BulkActionWindow).</summary>
        internal static string? FindPrebuiltZcuAgentPublishDir()
        {
            string baseDir = AppDomain.CurrentDomain.BaseDirectory;
            string embedded = Path.Combine(baseDir, "Resources", "zcu-agent", "linux-x64");
            if (Directory.Exists(embedded) && File.Exists(Path.Combine(embedded, "IPGS.RemoteControl.ZcuAgent")))
                return embedded;

            string candidate1 = Path.Combine(baseDir, "publish", "linux-x64");
            if (Directory.Exists(candidate1) && File.Exists(Path.Combine(candidate1, "IPGS.RemoteControl.ZcuAgent")))
                return candidate1;

            string? dir = Directory.GetCurrentDirectory();
            for (int i = 0; i < 6 && dir != null; i++)
            {
                string path = Path.Combine(dir, "IPGS.RemoteControl.ZcuAgent", "publish", "linux-x64");
                if (Directory.Exists(path) && File.Exists(Path.Combine(path, "IPGS.RemoteControl.ZcuAgent")))
                    return path;
                dir = Directory.GetParent(dir)?.FullName;
            }

            return null;
        }

        private void Log(string text)
        {
            PART_LogConsole.Text += $"[{DateTime.Now:HH:mm:ss}] {text}\n";
            PART_LogConsole.CaretIndex = PART_LogConsole.Text.Length;
        }
    }
}
