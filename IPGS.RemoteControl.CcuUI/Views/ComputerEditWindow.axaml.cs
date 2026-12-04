using Avalonia.Controls;
using Avalonia.Interactivity;
using IPGS.RemoteControl.CcuClient;
using KztekComponentAvalonia.Controls;

namespace IPGS.RemoteControl.CcuUI.Views;

public partial class ComputerEditWindow : Window
{
    private bool _saving;
    private bool _closed;

    public ComputerProfile Profile { get; private set; }
    public bool IsSaved { get; private set; }

    public ComputerEditWindow() : this(new ComputerProfile())
    {
    }

    public ComputerEditWindow(ComputerProfile profile)
    {
        InitializeComponent();
        Profile = profile;
        Closed += (_, _) => _closed = true;

        if (this.FindControl<KzTextBox>("PART_Name") is { } nameTxt) nameTxt.Text = profile.Name;
        if (this.FindControl<KzTextBox>("PART_Host") is { } hostTxt) hostTxt.Text = profile.Host;
        if (this.FindControl<KzTextBox>("PART_Port") is { } portTxt) portTxt.Text = profile.Port.ToString();
        if (this.FindControl<KzTextBox>("PART_Token") is { } tokenTxt) tokenTxt.Text = profile.Token;
        if (this.FindControl<KzTextBox>("PART_Notes") is { } notesTxt) notesTxt.Text = profile.Notes;
        if (this.FindControl<TextBox>("PART_MacAddress") is { } macTxt) macTxt.Text = profile.MacAddress;

        if (this.FindControl<KzTextBox>("PART_SshUser") is { } sshUserTxt) sshUserTxt.Text = profile.SshUsername;
        if (this.FindControl<KzTextBox>("PART_SshPassword") is { } sshPassTxt) sshPassTxt.Text = profile.SshPassword;
        if (this.FindControl<KzTextBox>("PART_SshPort") is { } sshPortTxt) sshPortTxt.Text = profile.SshPort.ToString();

        if (this.FindControl<KzButton>("PART_BtnCancel") is { } btnCancel)
            btnCancel.Click += (_, _) => Close();

        if (this.FindControl<KzButton>("PART_BtnFetchToken") is { } btnFetch)
            btnFetch.Click += OnFetchTokenClick;

        if (this.FindControl<KzButton>("PART_BtnTestSsh") is { } btnTestSsh)
            btnTestSsh.Click += OnTestSshClick;

        if (this.FindControl<KzButton>("PART_BtnSave") is { } btnSave)
            btnSave.Click += OnSaveClick;
    }

    private void ShowStatus(string text, bool ok)
    {
        var msg = this.FindControl<TextBlock>("PART_FetchTokenMsg");
        if (msg == null) return;
        msg.Text = text;
        msg.Foreground = ok ? Avalonia.Media.Brushes.Green : Avalonia.Media.Brushes.Red;
        msg.IsVisible = true;
    }

    /// <summary>Thử đăng nhập SSH bằng thông tin đang nhập (chưa cần Lưu) và báo rõ lý do nếu thất bại.</summary>
    private async void OnTestSshClick(object? sender, RoutedEventArgs e)
    {
        string host = this.FindControl<KzTextBox>("PART_Host")?.Text?.Trim() ?? "";
        string user = this.FindControl<KzTextBox>("PART_SshUser")?.Text?.Trim() ?? "";
        string pass = this.FindControl<KzTextBox>("PART_SshPassword")?.Text ?? "";
        int sshPort = int.TryParse(this.FindControl<KzTextBox>("PART_SshPort")?.Text?.Trim(), out int sp) ? sp : 22;

        if (host.Length == 0 || user.Length == 0)
        {
            ShowStatus("Cần nhập IP và SSH user/password trước.", false);
            return;
        }

        if (sender is KzButton btn) btn.IsEnabled = false;
        ShowStatus($"Đang thử kết nối SSH tới {user}@{host}:{sshPort}...", true);
        try
        {
            string os = await Task.Run(() =>
            {
                using var ssh = SshClientFactory.CreateSsh(host, sshPort, user, pass);
                ssh.ConnectionInfo.Timeout = TimeSpan.FromSeconds(6);
                ssh.Connect();
                try
                {
                    return RemoteOsDetector.DetectRemoteOs(ssh) == RemoteOsType.Windows ? "Windows" : "Linux";
                }
                finally
                {
                    try { ssh.Disconnect(); } catch { /* đã kiểm tra xong */ }
                }
            });
            if (_closed) return;
            ShowStatus($"Kết nối SSH OK ({user}@{host}:{sshPort}, máy đích: {os}).", true);
        }
        catch (Renci.SshNet.Common.SshAuthenticationException)
        {
            if (!_closed) ShowStatus("Tới được máy đích nhưng đăng nhập thất bại: sai SSH user hoặc password.", false);
        }
        catch (System.Net.Sockets.SocketException ex)
        {
            if (!_closed) ShowStatus($"Không kết nối được tới {host}:{sshPort} (máy tắt, sai IP/cổng hoặc chưa bật SSH): {ex.Message}", false);
        }
        catch (Exception ex)
        {
            if (!_closed) ShowStatus("Lỗi SSH: " + ex.Message, false);
        }
        finally
        {
            if (sender is KzButton b) b.IsEnabled = true;
        }
    }

    private async void OnFetchTokenClick(object? sender, RoutedEventArgs e)
    {
        string host = this.FindControl<KzTextBox>("PART_Host")?.Text?.Trim() ?? "";
        string user = this.FindControl<KzTextBox>("PART_SshUser")?.Text?.Trim() ?? "";
        string pass = this.FindControl<KzTextBox>("PART_SshPassword")?.Text ?? "";
        int sshPort = int.TryParse(this.FindControl<KzTextBox>("PART_SshPort")?.Text?.Trim(), out int sp) ? sp : 22;

        if (host.Length == 0 || user.Length == 0)
        {
            ShowStatus("Cần nhập IP và SSH user/password trước.", false);
            return;
        }

        if (sender is KzButton btn) btn.IsEnabled = false;
        ShowStatus("Đang đọc cấu hình qua SSH...", true);
        try
        {
            var result = await new ZcuRemoteInstallerService().ReadAgentConfigAsync(new SshInstallerOptions
            {
                Host = host, SshPort = sshPort, Username = user, Password = pass
            });

            if (_closed) return;
            if (result is { } cfg)
            {
                if (this.FindControl<KzTextBox>("PART_Token") is { } tokenTxt) tokenTxt.Text = cfg.Token;
                if (this.FindControl<KzTextBox>("PART_Port") is { } portTxt) portTxt.Text = cfg.Port.ToString();
                ShowStatus("Đã lấy Token & Cổng. Bấm 'Lưu' để ghi lại.", true);
            }
            else
            {
                ShowStatus("Không tìm thấy cấu hình Agent trên máy (chưa cài remote?). Dùng 'Cài remote' để cài/đặt token mới.", false);
            }
        }
        catch (Exception ex)
        {
            if (!_closed) ShowStatus("Lỗi SSH: " + ex.Message, false);
        }
        finally
        {
            if (sender is KzButton b) b.IsEnabled = true;
        }
    }

    internal static string? ValidateHostDuplicate(string host, string currentId, IEnumerable<ComputerProfile> existing)
    {
        string trimmed = (host ?? "").Trim();
        if (trimmed.Length == 0) return null;

        var dup = existing.FirstOrDefault(p =>
            !string.IsNullOrWhiteSpace(p.Host) &&
            p.Host.Trim().Equals(trimmed, StringComparison.OrdinalIgnoreCase) &&
            !string.Equals(p.Id, currentId, StringComparison.OrdinalIgnoreCase));

        return dup is not null
            ? $"IP \"{trimmed}\" đã tồn tại trong danh sách máy ({dup.DisplayName}) — vui lòng nhập IP khác."
            : null;
    }

    private async void OnSaveClick(object? sender, RoutedEventArgs e)
    {
        if (_saving || _closed) return;
        _saving = true;
        var btnSave = this.FindControl<KzButton>("PART_BtnSave");
        if (btnSave != null) btnSave.IsEnabled = false;
        try
        {
            string name  = this.FindControl<KzTextBox>("PART_Name")?.Text?.Trim()  ?? "";
            string host  = this.FindControl<KzTextBox>("PART_Host")?.Text?.Trim()  ?? "";
            string portS = this.FindControl<KzTextBox>("PART_Port")?.Text?.Trim()  ?? "17600";
            string token = this.FindControl<KzTextBox>("PART_Token")?.Text?.Trim() ?? "";
            string notes = this.FindControl<KzTextBox>("PART_Notes")?.Text?.Trim() ?? "";

            string sshUser = this.FindControl<KzTextBox>("PART_SshUser")?.Text?.Trim() ?? "";
            string sshPass = this.FindControl<KzTextBox>("PART_SshPassword")?.Text ?? "";
            string sshPortS = this.FindControl<KzTextBox>("PART_SshPort")?.Text?.Trim() ?? "22";

            // Không return khi host rỗng — cho phép lưu thông tin bộ phận (ví dụ chỉ lưu MAC)
            if (ValidateHostDuplicate(host, Profile.Id, ComputerProfileStore.Instance.GetAll()) is { } dupError)
            {
                ShowStatus(dupError, false);
                await KzMessageBox.ShowAsync(this, "Trùng địa chỉ IP", dupError, KzMessageBoxButtons.Ok, KzMessageBoxKind.Warning);
                return;
            }
            if (_closed) return;

            int port = int.TryParse(portS, out int p) ? p : 17600;
            int sshPort = int.TryParse(sshPortS, out int sp) ? sp : 22;

            Profile.Name = name;
            Profile.Host = host;
            Profile.Port = port;
            Profile.Token = token;
            Profile.Notes = notes;
            Profile.MacAddress = this.FindControl<TextBox>("PART_MacAddress")?.Text?.Trim() ?? "";

            Profile.SshUsername = sshUser;
            Profile.SshPassword = sshPass;
            Profile.SshPort = sshPort;

            IsSaved = true;
            Close(Profile);
        }
        finally
        {
            _saving = false;
            if (!_closed && btnSave != null) btnSave.IsEnabled = true;
        }
    }
}
