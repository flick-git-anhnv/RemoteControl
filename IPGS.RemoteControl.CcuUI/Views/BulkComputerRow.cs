using System.ComponentModel;
using System.Runtime.CompilerServices;
using Avalonia.Media;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>Kiểu nhãn trạng thái (viên thuốc) ở cột Trạng thái.</summary>
public enum PillKind { Neutral, Info, Success, Warning, Danger }

/// <summary>Một dòng trong bảng của cửa sổ "Thêm nhiều máy" (chỉ dùng cho UI, chưa phải hồ sơ đã lưu).</summary>
public sealed class BulkComputerRow : INotifyPropertyChanged
{
    private static readonly IBrush CheckedRowBrush = Brush.Parse("#FFF6F1");
    private static readonly IBrush RowBrush = Brushes.White;

    private string _name = "";
    private string _autoName = "";
    private string _host = "";
    private string _sshUser = "";
    private string _sshPassword = "";
    private string _token = "";
    private string _portText = "17600";
    private bool _isBusy;
    private bool _isChecked;

    // Trạng thái hiển thị
    private bool _scanning;
    private bool? _sshLoginOk;
    private bool? _remoteInstalled;
    private string? _checkError;          // nhãn ngắn khi "Kiểm tra & lấy token" lỗi
    private string? _message;             // thông báo khác (lỗi khi lưu, bỏ qua…) — ưu tiên hiển thị
    private PillKind _messageKind;
    private string _detail = "";          // chú thích đầy đủ (tooltip)

    public string Name { get => _name; set => Set(ref _name, value); }
    public string Host { get => _host; set => Set(ref _host, value); }
    public string SshUser { get => _sshUser; set => Set(ref _sshUser, value); }
    public string SshPassword { get => _sshPassword; set => Set(ref _sshPassword, value); }
    public string Token { get => _token; set => Set(ref _token, value); }
    public string PortText { get => _portText; set => Set(ref _portText, value); }

    /// <summary>Tên vẫn là tên tự sinh (tiền tố + số), người dùng chưa sửa → được đánh số lại sau khi quét.</summary>
    public bool HasAutoName => _autoName.Length > 0 && _name == _autoName;

    /// <summary>Đặt tên tự sinh (ghi nhớ để biết người dùng có sửa tên hay không).</summary>
    public void SetAutoName(string name)
    {
        _autoName = name;
        Name = name;
    }

    /// <summary>Tick chọn để thêm bằng nút "Thêm N máy đã chọn".</summary>
    public bool IsChecked
    {
        get => _isChecked;
        set { if (Set(ref _isChecked, value)) OnPropertyChanged(nameof(RowBackground)); }
    }

    public IBrush RowBackground => _isChecked ? CheckedRowBrush : RowBrush;

    /// <summary>IP đã có trong danh sách máy → hiện ở khung riêng, bỏ qua khi lưu.</summary>
    public bool IsExisting { get; init; }
    public bool CanEdit => !IsExisting;

    public bool IsBusy
    {
        get => _isBusy;
        set
        {
            if (!Set(ref _isBusy, value)) return;
            OnPropertyChanged(nameof(CanAct));
            RaisePills();
        }
    }

    /// <summary>Bật nút ↻ (kiểm tra &amp; lấy token) / ✕ (bỏ dòng).</summary>
    public bool CanAct => !IsExisting && !IsBusy;

    // ── Kết quả quét (cổng SSH + cổng Remote, chưa đăng nhập) ───────────────

    public bool? SshAvailable { get; private set; }
    public bool? AgentAvailable { get; private set; }

    /// <summary>Vân tay TLS đọc được khi quét thấy Remote Agent — lưu vào hồ sơ để ghim chứng chỉ ngay từ đầu.</summary>
    public string? TlsCertFingerprint { get; private set; }

    public void SetScanning()
    {
        _scanning = true;
        _message = null;
        RaisePills();
    }

    public void ApplyScan(bool sshAvailable, bool agentAvailable, string? agentName, string? tlsFingerprint)
    {
        _scanning = false;
        SshAvailable = sshAvailable;
        AgentAvailable = agentAvailable;
        TlsCertFingerprint = agentAvailable ? tlsFingerprint : null;
        _detail = (sshAvailable ? "Quét: cổng SSH mở" : "Quét: cổng SSH đóng") + " · " +
                  (agentAvailable ? "Remote Agent đang chạy" + (string.IsNullOrWhiteSpace(agentName) ? "" : $" ({agentName})")
                                  : "chưa thấy Remote Agent");
        RaisePills();
    }

    /// <summary>Lượt quét bị dừng trước khi tới máy này → trạng thái chưa biết.</summary>
    public void ClearScan()
    {
        _scanning = false;
        SshAvailable = null;
        AgentAvailable = null;
        TlsCertFingerprint = null;
        RaisePills();
    }

    // ── Kết quả "Kiểm tra & lấy token" (đăng nhập SSH thật) ─────────────────

    /// <summary>Đăng nhập SSH thành công (null = chưa kiểm tra). Bộ lọc "SSH được" dùng giá trị này.</summary>
    public bool? SshLoginOk => _sshLoginOk;

    /// <summary>Đã đọc được token của Remote Agent (null = chưa biết). Bộ lọc "Đã cài remote" dùng giá trị này.</summary>
    public bool? RemoteInstalled => _remoteInstalled;

    public void ApplyCheckSuccess(string os, bool remoteInstalled)
    {
        _sshLoginOk = true;
        _remoteInstalled = remoteInstalled;
        _checkError = null;
        _message = null;
        StatusOk = true;
        _detail = $"Đăng nhập SSH OK (máy đích: {os}) · " +
                  (remoteInstalled ? "đã lấy token & cổng của Remote Agent" : "chưa cài Remote Agent — thêm vào rồi dùng \"Cài remote\"");
        RaiseCheckState();
    }

    public void ApplyCheckError(string shortLabel, string detail)
    {
        _sshLoginOk = false;
        _remoteInstalled = null;
        _checkError = shortLabel;
        _message = null;
        StatusOk = false;
        _detail = detail;
        RaiseCheckState();
    }

    /// <summary>Kết quả thao tác gần nhất: true = thành công, false = lỗi, null = thông tin.</summary>
    public bool? StatusOk { get; private set; }

    /// <summary>Thông báo khác (lỗi kiểm tra dữ liệu khi lưu, bỏ qua…) — hiện thành 1 nhãn, đè lên kết quả kiểm tra.</summary>
    public void SetStatus(string text, bool? ok)
    {
        _message = text;
        _messageKind = ok switch { true => PillKind.Success, false => PillKind.Danger, _ => PillKind.Neutral };
        StatusOk = ok;
        _detail = text;
        RaisePills();
    }

    internal void ClearMessage()
    {
        if (_message is null) return;
        _message = null;
        StatusOk = _sshLoginOk;
        RaisePills();
    }

    // ── Nhãn hiển thị (tối đa 2) ─────────────────────────────────────────────

    private (string Text, PillKind Kind)? Pill1
    {
        get
        {
            if (_isBusy) return ("⟳ Đang kiểm tra…", PillKind.Neutral);
            if (_scanning) return ("⟳ Đang quét…", PillKind.Neutral);
            if (_message is not null) return (_message, _messageKind);
            if (_checkError is not null) return ("✕ " + _checkError, PillKind.Danger);
            if (_sshLoginOk == true) return ("✓ SSH", PillKind.Success);
            if (SshAvailable is not null) return (SshAvailable == true ? "SSH mở" : "SSH đóng", SshAvailable == true ? PillKind.Info : PillKind.Neutral);
            return ("Chưa kiểm tra", PillKind.Neutral);
        }
    }

    private (string Text, PillKind Kind)? Pill2
    {
        get
        {
            if (_isBusy || _scanning || _message is not null || _checkError is not null) return null;
            if (_sshLoginOk == true)
                return _remoteInstalled == true ? ("✓ Remote", PillKind.Success) : ("– Chưa cài", PillKind.Warning);
            if (AgentAvailable is not null)
                return AgentAvailable == true ? ("Remote chạy", PillKind.Info) : ("Chưa có remote", PillKind.Neutral);
            return null;
        }
    }

    public string Pill1Text => Pill1?.Text ?? "";
    public IBrush Pill1Background => PillBackground(Pill1?.Kind);
    public IBrush Pill1Foreground => PillForeground(Pill1?.Kind);
    public bool HasPill2 => Pill2 is not null;
    public string Pill2Text => Pill2?.Text ?? "";
    public IBrush Pill2Background => PillBackground(Pill2?.Kind);
    public IBrush Pill2Foreground => PillForeground(Pill2?.Kind);

    /// <summary>Chú thích đầy đủ khi rê chuột vào cột Trạng thái.</summary>
    public string StatusTooltip => string.IsNullOrEmpty(_detail) ? "Chưa quét / chưa kiểm tra" : _detail;

    // Màu nhãn: nền nhạt + chữ đậm cùng tông (độ tương phản ≥ 4.5:1), luôn kèm ký hiệu ✓ ✕ – ⟳ chứ không chỉ dựa vào màu.
    private static readonly IBrush[] PillBackgrounds =
        { Brush.Parse("#F1F0F4"), Brush.Parse("#ECEAF6"), Brush.Parse("#E6F4EA"), Brush.Parse("#FFF3DC"), Brush.Parse("#FDE8E8") };
    private static readonly IBrush[] PillForegrounds =
        { Brush.Parse("#5E5A6E"), Brush.Parse("#4A3F8C"), Brush.Parse("#1E7B3A"), Brush.Parse("#9A5B00"), Brush.Parse("#C0262D") };

    internal static IBrush PillBackground(PillKind? kind) => PillBackgrounds[(int)(kind ?? PillKind.Neutral)];
    internal static IBrush PillForeground(PillKind? kind) => PillForegrounds[(int)(kind ?? PillKind.Neutral)];

    private void RaiseCheckState()
    {
        OnPropertyChanged(nameof(SshLoginOk));
        OnPropertyChanged(nameof(RemoteInstalled));
        RaisePills();
    }

    private void RaisePills()
    {
        OnPropertyChanged(nameof(Pill1Text));
        OnPropertyChanged(nameof(Pill1Background));
        OnPropertyChanged(nameof(Pill1Foreground));
        OnPropertyChanged(nameof(HasPill2));
        OnPropertyChanged(nameof(Pill2Text));
        OnPropertyChanged(nameof(Pill2Background));
        OnPropertyChanged(nameof(Pill2Foreground));
        OnPropertyChanged(nameof(StatusTooltip));
    }

    public event PropertyChangedEventHandler? PropertyChanged;

    private bool Set<T>(ref T field, T value, [CallerMemberName] string? propertyName = null)
    {
        if (EqualityComparer<T>.Default.Equals(field, value)) return false;
        field = value;
        OnPropertyChanged(propertyName);
        return true;
    }

    private void OnPropertyChanged([CallerMemberName] string? propertyName = null)
        => PropertyChanged?.Invoke(this, new PropertyChangedEventArgs(propertyName));
}
