using System.Net.Sockets;
using Avalonia.Controls;
using Avalonia.Input;
using Avalonia.Interactivity;
using Avalonia.Media;
using IPGS.RemoteControl.CcuClient;
using Renci.SshNet.Common;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>
/// Xem &amp; sửa 1 file văn bản trên máy đích (Linux / Windows) qua SFTP; Linux tự dùng sudo khi user SSH
/// không có quyền. Giữ nguyên BOM + kiểu xuống dòng; cảnh báo nếu file bị đổi trên máy đích kể từ lúc mở.
/// Cửa sổ có kết nối SSH riêng — độc lập với cửa sổ đã mở nó.
/// </summary>
public partial class RemoteTextEditorWindow : Window
{
    private readonly RemoteTextFileService _service;
    private readonly string _path;
    private readonly string _baseTitle;
    private RemoteTextDocument? _doc;
    private bool _busy, _loading, _closed, _allowClose;

    /// <summary>Phát ra sau mỗi lần lưu thành công (tham số: đường dẫn file).</summary>
    public event Action<string>? Saved;

    // XAML loader/designer cần constructor không tham số.
    public RemoteTextEditorWindow() : this("", 22, "", "", "/") { }

    public RemoteTextEditorWindow(string host, int sshPort, string user, string password, string remotePath)
    {
        InitializeComponent();
        _path = remotePath;
        _service = new RemoteTextFileService(host, sshPort, user, password);

        string name = remotePath.TrimEnd('/');
        name = name[(name.LastIndexOf('/') + 1)..];
        _baseTitle = $"Sửa file — {name} ({host})";
        Title = _baseTitle;
        PART_TitleText.Text = name;
        PART_PathText.Text = $"{user}@{host}:{remotePath}";

        // Enter chèn "\n" (không phải "\r\n" mặc định của Windows) — khi lưu tự đổi sang kiểu xuống dòng của file.
        PART_Editor.NewLine = "\n";
        PART_Editor.PropertyChanged += (_, e) =>
        {
            if (e.Property == TextBox.TextProperty) UpdateState();
        };
        PART_ChkWrap.IsCheckedChanged += (_, _) =>
            PART_Editor.TextWrapping = PART_ChkWrap.IsChecked == true ? TextWrapping.Wrap : TextWrapping.NoWrap;

        PART_BtnSave.Click += async (_, _) => await SaveAsync();
        PART_BtnReload.Click += async (_, _) => await ReloadAsync();
        AddHandler(KeyDownEvent, async (_, e) =>
        {
            if (e.Key == Key.S && e.KeyModifiers.HasFlag(KeyModifiers.Control))
            {
                e.Handled = true;
                await SaveAsync();
            }
        }, RoutingStrategies.Tunnel);

        Opened += async (_, _) => await LoadAsync();
        Closing += OnClosing;
        Closed += (_, _) =>
        {
            _closed = true;
            Task.Run(() => _service.Dispose());
        };
    }

    /// <summary>Mở cửa sổ sửa file; <paramref name="onSaved"/> chạy sau mỗi lần lưu (VD làm mới danh sách file).</summary>
    public static void ShowFor(string host, int sshPort, string user, string password, string remotePath, Action? onSaved = null)
    {
        var win = new RemoteTextEditorWindow(host, sshPort, user, password, remotePath);
        if (onSaved is not null) win.Saved += _ => onSaved();
        win.Show();
    }

    private bool IsDirty
    {
        get
        {
            if (_doc is null) return false;
            string text = PART_Editor.Text ?? "";
            if (string.Equals(text, _doc.Text, StringComparison.Ordinal)) return false;
            return !text.Contains('\r') || RemoteTextCodec.NormalizeNewlines(text) != _doc.Text;
        }
    }

    private async Task LoadAsync()
    {
        _busy = _loading = true;
        UpdateState();
        SetStatus("Đang đọc file từ máy đích…", null);
        try
        {
            var doc = await Task.Run(() => _service.Open(_path));
            if (_closed) return;
            _doc = doc;
            PART_Editor.Text = doc.Text;
            PART_Editor.CaretIndex = 0;
            SetStatus(doc.ReadWithSudo
                ? "Đã mở (đọc bằng sudo — user SSH không có quyền đọc trực tiếp)."
                : "Đã mở. Sửa xong bấm Lưu (Ctrl+S).", true);
        }
        catch (Exception ex)
        {
            if (!_closed) SetStatus("Không mở được file: " + Describe(ex), false);
        }
        finally
        {
            _busy = _loading = false;
            if (!_closed) UpdateState();
        }
    }

    private async Task ReloadAsync()
    {
        if (_busy) return;
        if (IsDirty && !await ConfirmDialog.ShowAsync(this, "Tải lại file",
                "Các thay đổi chưa lưu sẽ mất. Đọc lại file từ máy đích?", "Tải lại"))
            return;
        await LoadAsync();
    }

    private async Task<bool> SaveAsync()
    {
        var doc = _doc;
        if (doc is null || _busy) return false;
        if (!IsDirty) return true;

        string text = PART_Editor.Text ?? "";
        _busy = true;
        UpdateState();
        SetStatus("Đang lưu lên máy đích…", null);
        try
        {
            bool force = false;
            while (true)
            {
                try
                {
                    bool overwrite = force;
                    await Task.Run(() => _service.Save(doc, text, overwrite));
                    break;
                }
                catch (RemoteFileChangedException ex)
                {
                    if (_closed) return false;
                    bool ok = await ConfirmDialog.ShowAsync(this, "File đã bị thay đổi",
                        ex.Message + "\n\nGhi đè bằng nội dung đang sửa? Thay đổi phía máy đích sẽ mất. " +
                        "Chọn Hủy để không lưu (có thể chép nội dung ra rồi bấm \"Tải lại\").",
                        "Ghi đè");
                    if (!ok)
                    {
                        SetStatus("Chưa lưu — file trên máy đích đã bị thay đổi.", false);
                        return false;
                    }
                    force = true;
                }
            }

            if (_closed) return true;
            SetStatus($"Đã lưu lúc {DateTime.Now:HH:mm:ss}" + (doc.SavedWithSudo ? " (ghi bằng sudo)." : "."), true);
            Saved?.Invoke(_path);
            return true;
        }
        catch (Exception ex)
        {
            if (!_closed) SetStatus("Lưu thất bại: " + Describe(ex), false);
            return false;
        }
        finally
        {
            _busy = false;
            if (!_closed) UpdateState();
        }
    }

    private async void OnClosing(object? sender, WindowClosingEventArgs e)
    {
        if (_allowClose || !IsDirty) return;
        e.Cancel = true;
        if (await ConfirmDialog.ShowAsync(this, "Chưa lưu",
                "File có thay đổi chưa lưu lên máy đích. Đóng và bỏ các thay đổi?", "Đóng, không lưu"))
        {
            _allowClose = true;
            Close();
        }
    }

    private void UpdateState()
    {
        bool dirty = IsDirty;
        Title = (dirty ? "● " : "") + _baseTitle;
        PART_BtnSave.IsEnabled = dirty && !_busy;
        PART_BtnReload.IsEnabled = !_busy;
        PART_Editor.IsEnabled = _doc is not null;
        PART_Editor.IsReadOnly = _loading;

        if (_doc is { } doc)
        {
            string size = doc.Size < 0 ? "?" : doc.Size < 1024 ? $"{doc.Size} B" : $"{doc.Size / 1024.0:0.#} KB";
            bool sudo = doc.ReadWithSudo || doc.SavedWithSudo;
            PART_InfoText.Text = $"{RemoteTextCodec.Describe(doc.Encoding, doc.LineEnding)} · {size}" + (sudo ? " · sudo" : "") + (dirty ? " · chưa lưu" : "");
        }
    }

    private void SetStatus(string text, bool? ok)
    {
        PART_StatusText.Text = text;
        PART_StatusText.Foreground = ok switch
        {
            true => Brushes.Green,
            false => Brushes.Red,
            _ => Brushes.SlateGray,
        };
    }

    private static string Describe(Exception ex) => ex switch
    {
        SshAuthenticationException => "sai SSH user hoặc password của máy đích.",
        SocketException or SshOperationTimeoutException or SshConnectionException =>
            "không kết nối được SSH tới máy đích (máy tắt / mất mạng?). " + ex.Message,
        _ => ex.Message,
    };
}
