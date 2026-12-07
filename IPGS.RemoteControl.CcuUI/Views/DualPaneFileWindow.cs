using Avalonia;
using Avalonia.Controls;
using Avalonia.Controls.Templates;
using Avalonia.Layout;
using Avalonia.Media;
using Avalonia.Styling;
using Avalonia.Threading;
using IPGS.RemoteControl.CcuClient;
using Renci.SshNet;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>
/// Duyệt &amp; truyền file hai khung (kiểu AnyDesk): trái = máy này, phải = máy đích (qua SFTP nên dùng được cho cả
/// Linux lẫn Windows, không phụ thuộc phiên bản agent). Chọn file/thư mục rồi bấm "Gửi lên" hoặc "Tải về";
/// file được chép vào thư mục đang mở ở khung bên kia.
/// </summary>
public class DualPaneFileWindow : Window
{
    private sealed record Entry(string Name, string FullName, bool IsDirectory, long Size, DateTime Modified);

    private sealed class Pane
    {
        public readonly TextBox Path = new() { Height = 32, VerticalContentAlignment = VerticalAlignment.Center };
        public readonly ListBox List = new() { SelectionMode = SelectionMode.Multiple };
        public readonly Button Up = new() { Content = "↑ Lên", Padding = new Thickness(10, 6), Margin = new Thickness(0, 0, 6, 0) };
        public readonly Button Home = new() { Content = "⌂ Nhà", Padding = new Thickness(10, 6), Margin = new Thickness(0, 0, 6, 0) };
        public readonly Button Refresh = new() { Content = "⟳", Padding = new Thickness(10, 6), Margin = new Thickness(0, 0, 6, 0) };
        public readonly Button Transfer = new() { Padding = new Thickness(14, 6), Foreground = Brushes.White };
        public List<Entry> Items = new();
    }

    private const string LocalRootLabel = "Máy tính này";

    private readonly string _host, _user, _password;
    private readonly int _port;
    private readonly Pane _local = new();
    private readonly Pane _remote = new();
    private readonly Button _remoteEdit = new() { Content = "✎ Mở/Sửa", Padding = new Thickness(10, 6), Margin = new Thickness(0, 0, 6, 0) };
    private readonly ProgressBar _progress = new() { Minimum = 0, Maximum = 100, Height = 8 };
    private readonly TextBlock _status = new() { FontSize = 12, Foreground = Brushes.SlateGray, TextWrapping = TextWrapping.Wrap };
    private SftpClient? _sftp;
    private string _localDir = "";     // "" = danh sách ổ đĩa (Windows)
    private string _remoteDir = "/";
    private string _remoteHome = "/";
    private bool _busy, _closing;
    private long _lastProgressTick;
    private long _transferGeneration;

    // XAML loader/designer cần constructor không tham số.
    public DualPaneFileWindow() : this(new ComputerProfile()) { }

    public DualPaneFileWindow(ComputerProfile profile)
    {
        _host = profile.Host;
        _port = profile.SshPort > 0 ? profile.SshPort : 22;
        _user = profile.SshUsername ?? "";
        _password = profile.SshPassword ?? "";

        Title = $"Duyệt & truyền file — {profile.DisplayName} ({_host})";
        Width = 1080; Height = 660; MinWidth = 760; MinHeight = 420;
        WindowStartupLocation = WindowStartupLocation.CenterOwner;
        Background = Brushes.White;

        _local.Transfer.Content = "Gửi lên máy đích →";
        _local.Transfer.Background = Brush.Parse("#F05922");
        _remote.Transfer.Content = "← Tải về máy này";
        _remote.Transfer.Background = Brush.Parse("#251C53");

        var panes = new Grid { ColumnDefinitions = new ColumnDefinitions("*,12,*") };
        var left = BuildPane(_local, "Máy này");
        ToolTip.SetTip(_remoteEdit, "Mở file văn bản đang chọn để xem / sửa trực tiếp trên máy đích (hoặc bấm đúp vào file)");
        var right = BuildPane(_remote, $"Máy đích ({_user}@{_host})", _remoteEdit);
        Grid.SetColumn(right, 2);
        panes.Children.Add(left);
        panes.Children.Add(right);

        var bottom = new StackPanel { Spacing = 6, Margin = new Thickness(0, 10, 0, 0) };
        bottom.Children.Add(_progress);
        bottom.Children.Add(_status);

        var root = new DockPanel { Margin = new Thickness(14) };
        DockPanel.SetDock(bottom, Dock.Bottom);
        root.Children.Add(bottom);
        root.Children.Add(panes);
        Content = root;

        // Máy này
        _local.Up.Click += async (_, _) => await LoadLocalAsync(ParentOfLocal(_localDir));
        _local.Home.Click += async (_, _) => await LoadLocalAsync(Environment.GetFolderPath(Environment.SpecialFolder.UserProfile));
        _local.Refresh.Click += async (_, _) => await LoadLocalAsync(_localDir);
        _local.Path.KeyDown += async (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Enter) return;
            e.Handled = true;
            string text = (_local.Path.Text ?? "").Trim().Trim('"');
            await LoadLocalAsync(text == LocalRootLabel ? "" : text);
        };
        _local.List.DoubleTapped += async (_, _) =>
        {
            if (_local.List.SelectedItem is Entry { IsDirectory: true } d) await LoadLocalAsync(d.FullName);
        };
        _local.Transfer.Click += async (_, _) => await UploadSelectedAsync();

        // Máy đích
        _remote.Up.Click += async (_, _) =>
        {
            string norm = ShellQuote.NormalizeSftpPath(_remoteDir);
            await LoadRemoteAsync(ShellQuote.GetParentSftpPath(norm));
        };
        _remote.Home.Click += async (_, _) => await LoadRemoteAsync(_remoteHome);
        _remote.Refresh.Click += async (_, _) => await LoadRemoteAsync(_remoteDir);
        _remote.Path.KeyDown += async (_, e) =>
        {
            if (e.Key != Avalonia.Input.Key.Enter) return;
            e.Handled = true;
            await LoadRemoteAsync(ShellQuote.NormalizeSftpPath(_remote.Path.Text));
        };
        _remote.List.DoubleTapped += async (_, _) =>
        {
            if (_remote.List.SelectedItem is Entry { IsDirectory: true } d) await LoadRemoteAsync(d.FullName);
            else if (_remote.List.SelectedItem is Entry f) OpenRemoteEditor(f);
        };
        _remote.Transfer.Click += async (_, _) => await DownloadSelectedAsync();
        _remoteEdit.Click += (_, _) =>
        {
            var files = SelectedEntries(_remote).Where(x => !x.IsDirectory).ToList();
            if (files.Count == 1) OpenRemoteEditor(files[0]);
            else SetStatus(files.Count == 0
                ? "Chọn 1 file văn bản ở khung \"Máy đích\" để mở/sửa."
                : "Chỉ mở được 1 file mỗi lần — chọn đúng 1 file.");
        };

        Opened += async (_, _) =>
        {
            string start = Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments);
            if (string.IsNullOrEmpty(start) || !Directory.Exists(start))
                start = Environment.GetFolderPath(Environment.SpecialFolder.UserProfile);
            await LoadLocalAsync(start);
            await ConnectAsync();
        };
        Closed += (_, _) =>
        {
            _closing = true;
            var c = _sftp; _sftp = null;
            try { c?.Dispose(); } catch { /* đang đóng */ }
        };
    }

    // ── Giao diện ────────────────────────────────────────────────────────────

    private static Control BuildPane(Pane pane, string title, Control? extraHeaderButton = null)
    {
        var header = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto,Auto"), Margin = new Thickness(0, 0, 0, 8) };
        header.Children.Add(new TextBlock
        {
            Text = title, FontSize = 14, FontWeight = FontWeight.SemiBold, VerticalAlignment = VerticalAlignment.Center,
            TextTrimming = TextTrimming.CharacterEllipsis,
        });
        if (extraHeaderButton is not null)
        {
            Grid.SetColumn(extraHeaderButton, 1);
            header.Children.Add(extraHeaderButton);
        }
        Grid.SetColumn(pane.Transfer, 2);
        header.Children.Add(pane.Transfer);

        var nav = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,Auto,Auto,*"), Margin = new Thickness(0, 0, 0, 6) };
        Grid.SetColumn(pane.Home, 1);
        Grid.SetColumn(pane.Refresh, 2);
        Grid.SetColumn(pane.Path, 3);
        nav.Children.Add(pane.Up);
        nav.Children.Add(pane.Home);
        nav.Children.Add(pane.Refresh);
        nav.Children.Add(pane.Path);

        var columns = new Grid { ColumnDefinitions = new ColumnDefinitions("*,90,130"), Margin = new Thickness(12, 0, 12, 4) };
        TextBlock Head(string text, int col, HorizontalAlignment align)
        {
            var t = new TextBlock { Text = text, FontSize = 12, Foreground = Brushes.SlateGray, HorizontalAlignment = align };
            Grid.SetColumn(t, col);
            return t;
        }
        columns.Children.Add(Head("Tên", 0, HorizontalAlignment.Left));
        columns.Children.Add(Head("Kích thước", 1, HorizontalAlignment.Right));
        columns.Children.Add(Head("Sửa lần cuối", 2, HorizontalAlignment.Right));

        pane.List.BorderBrush = Brush.Parse("#CBCBCB");
        pane.List.BorderThickness = new Thickness(1);
        pane.List.Styles.Add(new Style(x => x.OfType<ListBoxItem>())
        {
            Setters =
            {
                new Setter(ListBoxItem.HorizontalContentAlignmentProperty, HorizontalAlignment.Stretch),
                new Setter(ListBoxItem.PaddingProperty, new Thickness(12, 5)),
            },
        });
        pane.List.ItemTemplate = new FuncDataTemplate<Entry>((e, _) =>
        {
            var row = new Grid { ColumnDefinitions = new ColumnDefinitions("*,90,130") };
            if (e is null) return row;
            var name = new TextBlock { Text = (e.IsDirectory ? "📁 " : "📄 ") + e.Name, TextTrimming = TextTrimming.CharacterEllipsis };
            var size = new TextBlock
            {
                Text = e.IsDirectory ? "" : FormatSize(e.Size), FontSize = 12, Foreground = Brushes.SlateGray,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            };
            var modified = new TextBlock
            {
                Text = e.Modified == default ? "" : e.Modified.ToString("dd/MM/yyyy HH:mm"), FontSize = 12, Foreground = Brushes.SlateGray,
                HorizontalAlignment = HorizontalAlignment.Right, VerticalAlignment = VerticalAlignment.Center,
            };
            Grid.SetColumn(size, 1);
            Grid.SetColumn(modified, 2);
            row.Children.Add(name);
            row.Children.Add(size);
            row.Children.Add(modified);
            return row;
        });

        var top = new StackPanel();
        top.Children.Add(header);
        top.Children.Add(nav);
        top.Children.Add(columns);

        var dock = new DockPanel();
        DockPanel.SetDock(top, Dock.Top);
        dock.Children.Add(top);
        dock.Children.Add(pane.List);
        return dock;
    }

    private void SetStatus(string text) => _status.Text = text;

    private void SetBusy(bool busy)
    {
        _busy = busy;
        foreach (var p in new[] { _local, _remote })
        {
            p.Up.IsEnabled = p.Home.IsEnabled = p.Refresh.IsEnabled = p.Transfer.IsEnabled = !busy;
            p.Path.IsEnabled = p.List.IsEnabled = !busy;
        }
        _remoteEdit.IsEnabled = !busy;
        if (!busy) _progress.Value = 0;
    }

    /// <summary>Gọi từ thread nền khi đang truyền; giới hạn ~10 lần/giây để không làm nghẽn UI.</summary>
    private void ReportProgress(string verb, string name, long done, long total, long gen)
    {
        long now = Environment.TickCount64;
        if (done < total && now - _lastProgressTick < 100) return;
        _lastProgressTick = now;
        Dispatcher.UIThread.Post(() =>
        {
            if (_closing || gen != Volatile.Read(ref _transferGeneration)) return;
            _progress.Value = total <= 0 ? 0 : done * 100.0 / total;
            _status.Text = $"{verb} {name} — {FormatSize(done)} / {FormatSize(total)}";
        });
    }

    internal static void ConfigureSftpClient(SftpClient client)
    {
        client.ConnectionInfo.Timeout = TimeSpan.FromSeconds(8);
        client.OperationTimeout = TimeSpan.FromSeconds(30);
        client.KeepAliveInterval = TimeSpan.FromSeconds(15);
    }

    /// <summary>
    /// Mở file cục bộ để ghi đè an toàn. Trên Windows, <see cref="File.Create(string)"/>
    /// ném <see cref="UnauthorizedAccessException"/> nếu file đích đang có thuộc tính
    /// <c>Hidden</c>, <c>System</c> hoặc <c>ReadOnly</c> (vd <c>desktop.ini</c>) — gỡ các
    /// cờ cản ghi trước khi tạo lại.
    /// </summary>
    internal static FileStream CreateWritableFile(string localPath)
    {
        if (File.Exists(localPath))
        {
            var attrs = File.GetAttributes(localPath);
            const FileAttributes blocking = FileAttributes.ReadOnly | FileAttributes.Hidden | FileAttributes.System;
            if ((attrs & blocking) != 0)
                File.SetAttributes(localPath, FileAttributes.Normal);
        }

        return File.Create(localPath);
    }

    private static string FormatSize(long bytes)
    {
        string[] suf = ["B", "KB", "MB", "GB", "TB"];
        double v = bytes; var i = 0;
        while (v >= 1024 && i < suf.Length - 1) { v /= 1024; i++; }
        return $"{v:0.#} {suf[i]}";
    }

    private static List<Entry> SelectedEntries(Pane pane) =>
        pane.List.SelectedItems?.OfType<Entry>().ToList() ?? new List<Entry>();

    // ── Máy này ──────────────────────────────────────────────────────────────

    private static string ParentOfLocal(string dir)
    {
        if (dir.Length == 0) return "";
        string? parent = Directory.GetParent(dir.TrimEnd(Path.DirectorySeparatorChar, Path.AltDirectorySeparatorChar))?.FullName;
        if (parent is not null) return parent;
        return OperatingSystem.IsWindows() ? "" : dir;   // gốc ổ đĩa Windows → danh sách ổ đĩa
    }

    private static List<Entry> ListLocal(string dir)
    {
        if (dir.Length == 0)
        {
            return DriveInfo.GetDrives().Where(d => d.IsReady)
                .Select(d => new Entry(d.Name, d.Name, true, 0, default)).ToList();
        }

        var opt = new EnumerationOptions { IgnoreInaccessible = true };
        var info = new DirectoryInfo(dir);
        var dirs = info.EnumerateDirectories("*", opt)
            .Select(d => new Entry(d.Name, d.FullName, true, 0, d.LastWriteTime));
        var files = info.EnumerateFiles("*", opt)
            .Select(f => new Entry(f.Name, f.FullName, false, f.Length, f.LastWriteTime));
        return dirs.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)
            .Concat(files.OrderBy(e => e.Name, StringComparer.OrdinalIgnoreCase)).ToList();
    }

    private async Task LoadLocalAsync(string dir)
    {
        if (_busy) return;
        try
        {
            if (dir.Length > 0) dir = Path.GetFullPath(dir);
            var items = await Task.Run(() => ListLocal(dir));
            if (_closing) return;
            _localDir = dir;
            _local.Items = items;
            _local.List.ItemsSource = items;
            _local.Path.Text = dir.Length == 0 ? LocalRootLabel : dir;
        }
        catch (Exception ex)
        {
            _local.Path.Text = _localDir.Length == 0 ? LocalRootLabel : _localDir;
            SetStatus("Không mở được thư mục trên máy này: " + ex.Message);
        }
    }

    // ── Máy đích (SFTP) ──────────────────────────────────────────────────────

    private async Task ConnectAsync()
    {
        if (string.IsNullOrWhiteSpace(_host) || string.IsNullOrWhiteSpace(_user))
        {
            SetStatus("Thiếu IP hoặc SSH user của máy đích — bổ sung trong \"Thông tin máy tính\".");
            return;
        }
        SetStatus($"Đang kết nối SFTP tới {_user}@{_host}:{_port}...");
        try
        {
            var client = await Task.Run(() =>
            {
                var c = SshClientFactory.CreateSftp(_host, _port, _user, _password);
                ConfigureSftpClient(c);
                c.Connect();
                return c;
            });
            if (_closing) { client.Dispose(); return; }
            _sftp = client;
            string workDir = ShellQuote.NormalizeSftpPath(client.WorkingDirectory);
            _remoteHome = !string.IsNullOrWhiteSpace(client.WorkingDirectory) && workDir != "/"
                ? workDir
                : (_user == "root" ? "/root" : $"/home/{_user}");
            await LoadRemoteAsync(_remoteHome);
        }
        catch (Exception ex)
        {
            SetStatus("Không kết nối được SFTP tới máy đích (kiểm tra SSH user/password): " + ex.Message);
        }
    }

    private async Task<SftpClient?> EnsureSftpConnectedAsync()
    {
        var current = _sftp;
        if (current is { IsConnected: true }) return current;

        if (string.IsNullOrWhiteSpace(_host) || string.IsNullOrWhiteSpace(_user))
        {
            SetStatus("Thiếu IP hoặc SSH user của máy đích — bổ sung trong \"Thông tin máy tính\".");
            return null;
        }

        SetStatus($"Đang kết nối lại SFTP tới {_user}@{_host}:{_port}...");
        try
        {
            var fresh = await Task.Run(() =>
            {
                var c = SshClientFactory.CreateSftp(_host, _port, _user, _password);
                ConfigureSftpClient(c);
                c.Connect();
                return c;
            });
            if (_closing) { fresh.Dispose(); return null; }
            try { current?.Dispose(); } catch { /* ignore */ }
            _sftp = fresh;
            return fresh;
        }
        catch (Exception ex)
        {
            SetStatus("Không kết nối được SFTP tới máy đích: " + ex.Message);
            return null;
        }
    }

    private async Task LoadRemoteAsync(string dir)
    {
        if (_busy) return;
        var sftp = await EnsureSftpConnectedAsync();
        if (sftp is null) return;
        try
        {
            var items = await Task.Run(() => sftp.ListDirectory(dir)
                .Where(f => f.Name != "." && f.Name != "..")
                .OrderByDescending(f => f.IsDirectory).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                .Select(f => new Entry(f.Name, f.FullName, f.IsDirectory, f.IsDirectory ? 0 : f.Length, f.LastWriteTime))
                .ToList());
            if (_closing) return;
            _remoteDir = dir;
            _remote.Items = items;
            _remote.List.ItemsSource = items;
            _remote.Path.Text = dir;
            SetStatus($"Máy đích: {items.Count} mục trong {dir}.");
        }
        catch (Exception ex)
        {
            _remote.Path.Text = _remoteDir;
            SetStatus("Không mở được thư mục trên máy đích: " + ex.Message);
        }
    }

    /// <summary>Mở cửa sổ sửa file (kết nối SSH riêng); lưu xong thì làm mới khung máy đích.</summary>
    private void OpenRemoteEditor(Entry file)
    {
        if (string.IsNullOrWhiteSpace(_host) || string.IsNullOrWhiteSpace(_user))
        {
            SetStatus("Thiếu IP hoặc SSH user của máy đích — bổ sung trong \"Thông tin máy tính\".");
            return;
        }
        RemoteTextEditorWindow.ShowFor(_host, _port, _user, _password, ShellQuote.NormalizeSftpPath(file.FullName),
            () => { if (!_closing) _ = LoadRemoteAsync(_remoteDir); });
    }

    // ── Truyền file ──────────────────────────────────────────────────────────

    private enum ConflictChoice { Overwrite, SkipExisting, Cancel }

    private async Task<ConflictChoice> AskConflictAsync(int count, string firstName, string where)
    {
        var result = ConflictChoice.Cancel;   // đóng hộp thoại = huỷ (an toàn)
        var dlg = new Window
        {
            Title = "Đã có file trùng tên",
            Width = 480, SizeToContent = SizeToContent.Height, CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner,
        };
        Button Make(string text, string bg, ConflictChoice choice)
        {
            var b = new Button { Content = text, Padding = new Thickness(14, 6), Background = Brush.Parse(bg), Foreground = Brushes.White };
            b.Click += (_, _) => { result = choice; dlg.Close(); };
            return b;
        }
        var buttons = new StackPanel { Orientation = Orientation.Horizontal, Spacing = 8, HorizontalAlignment = HorizontalAlignment.Right };
        buttons.Children.Add(Make("Ghi đè", "#F05922", ConflictChoice.Overwrite));
        buttons.Children.Add(Make("Bỏ qua mục trùng", "#251C53", ConflictChoice.SkipExisting));
        buttons.Children.Add(Make("Huỷ", "#4A3F8C", ConflictChoice.Cancel));
        var panel = new StackPanel { Margin = new Thickness(20), Spacing = 16 };
        panel.Children.Add(new TextBlock
        {
            Text = count == 1
                ? $"\"{firstName}\" đã có trên {where}. Bạn muốn làm gì?"
                : $"{count} mục (vd \"{firstName}\") đã có trên {where}. Bạn muốn làm gì?",
            TextWrapping = TextWrapping.Wrap, FontSize = 14,
        });
        panel.Children.Add(buttons);
        dlg.Content = panel;
        await dlg.ShowDialog(this);
        return result;
    }

    private async Task UploadSelectedAsync()
    {
        if (_busy) return;
        var selected = SelectedEntries(_local);
        if (selected.Count == 0) { SetStatus("Chọn file/thư mục ở khung \"Máy này\" trước (giữ Ctrl/Shift để chọn nhiều)."); return; }
        if (_localDir.Length == 0) { SetStatus("Không gửi nguyên ổ đĩa — mở một thư mục rồi chọn file bên trong."); return; }
        var sftp = await EnsureSftpConnectedAsync();
        if (sftp is null) return;

        string destDir = _remoteDir;
        var existing = new HashSet<string>(_remote.Items.Select(e => e.Name), StringComparer.OrdinalIgnoreCase);
        var conflicts = selected.Where(e => existing.Contains(e.Name)).ToList();
        bool overwrite = true;
        if (conflicts.Count > 0)
        {
            var choice = await AskConflictAsync(conflicts.Count, conflicts[0].Name, "máy đích");
            if (choice == ConflictChoice.Cancel) return;
            overwrite = choice == ConflictChoice.Overwrite;
        }

        SetBusy(true);
        long gen = Interlocked.Increment(ref _transferGeneration);
        int done = 0, skipped = 0;
        string? error = null;
        try
        {
            foreach (var e in selected)
            {
                if (!overwrite && existing.Contains(e.Name)) { skipped++; continue; }
                string target = ShellQuote.CombineSftpPath(destDir, e.Name);
                await Task.Run(() =>
                {
                    if (e.IsDirectory) UploadDirectory(sftp, e.FullName, target, gen);
                    else UploadFile(sftp, e.FullName, target, gen);
                });
                done++;
            }
        }
        catch (Exception ex) { error = ex.Message; }
        finally
        {
            Interlocked.Increment(ref _transferGeneration);
            SetBusy(false);
        }

        if (_closing) return;
        await LoadRemoteAsync(destDir);
        SetStatus(error is null
            ? $"Đã gửi {done} mục lên {destDir}{(skipped > 0 ? $", bỏ qua {skipped} mục trùng" : "")}."
            : $"Lỗi khi gửi (đã xong {done} mục): {error}");
    }

    private void UploadFile(SftpClient sftp, string localPath, string remotePath, long gen)
    {
        string name = Path.GetFileName(localPath);
        long total = new FileInfo(localPath).Length;
        ReportProgress("Đang gửi", name, 0, total, gen);
        using var fs = File.OpenRead(localPath);
        sftp.UploadFile(fs, remotePath, true, sent => ReportProgress("Đang gửi", name, (long)sent, total, gen));
    }

    private void UploadDirectory(SftpClient sftp, string localDir, string remoteDir, long gen)
    {
        if (!sftp.Exists(remoteDir)) sftp.CreateDirectory(remoteDir);
        var opt = new EnumerationOptions { IgnoreInaccessible = true };
        foreach (string file in Directory.EnumerateFiles(localDir, "*", opt))
            UploadFile(sftp, file, ShellQuote.CombineSftpPath(remoteDir, Path.GetFileName(file)), gen);
        foreach (string sub in Directory.EnumerateDirectories(localDir, "*", opt))
            UploadDirectory(sftp, sub, ShellQuote.CombineSftpPath(remoteDir, Path.GetFileName(sub)), gen);
    }

    private async Task DownloadSelectedAsync()
    {
        if (_busy) return;
        var selected = SelectedEntries(_remote);
        if (selected.Count == 0) { SetStatus("Chọn file/thư mục ở khung \"Máy đích\" trước (giữ Ctrl/Shift để chọn nhiều)."); return; }
        if (_localDir.Length == 0) { SetStatus("Mở một thư mục ở khung \"Máy này\" để làm nơi lưu trước."); return; }
        var sftp = await EnsureSftpConnectedAsync();
        if (sftp is null) return;

        string destDir = _localDir;
        bool Exists(Entry e)
        {
            string p = Path.Combine(destDir, e.Name);
            return File.Exists(p) || Directory.Exists(p);
        }
        var conflicts = selected.Where(Exists).ToList();
        bool overwrite = true;
        if (conflicts.Count > 0)
        {
            var choice = await AskConflictAsync(conflicts.Count, conflicts[0].Name, "máy này");
            if (choice == ConflictChoice.Cancel) return;
            overwrite = choice == ConflictChoice.Overwrite;
        }
        var skipNames = overwrite
            ? new HashSet<string>()
            : new HashSet<string>(conflicts.Select(e => e.Name), StringComparer.Ordinal);

        SetBusy(true);
        long gen = Interlocked.Increment(ref _transferGeneration);
        int done = 0, skipped = 0;
        string? error = null;
        try
        {
            foreach (var e in selected)
            {
                if (skipNames.Contains(e.Name)) { skipped++; continue; }
                string target = Path.Combine(destDir, e.Name);
                await Task.Run(() =>
                {
                    if (e.IsDirectory) DownloadDirectory(sftp, e.FullName, target, gen);
                    else DownloadFile(sftp, e.FullName, target, e.Size, gen);
                });
                done++;
            }
        }
        catch (Exception ex) { error = ex.Message; }
        finally
        {
            Interlocked.Increment(ref _transferGeneration);
            SetBusy(false);
        }

        if (_closing) return;
        await LoadLocalAsync(destDir);
        SetStatus(error is null
            ? $"Đã tải {done} mục về {destDir}{(skipped > 0 ? $", bỏ qua {skipped} mục trùng" : "")}."
            : $"Lỗi khi tải (đã xong {done} mục): {error}");
    }

    private void DownloadFile(SftpClient sftp, string remotePath, string localPath, long total, long gen)
    {
        string name = Path.GetFileName(localPath);
        ReportProgress("Đang tải", name, 0, total, gen);
        using var fs = CreateWritableFile(localPath);
        sftp.DownloadFile(remotePath, fs, got => ReportProgress("Đang tải", name, (long)got, total, gen));
    }

    private void DownloadDirectory(SftpClient sftp, string remoteDir, string localDir, long gen)
    {
        Directory.CreateDirectory(localDir);
        foreach (var f in sftp.ListDirectory(remoteDir))
        {
            if (f.Name is "." or ".." || f.IsSymbolicLink) continue;   // bỏ symlink để không lặp vô hạn
            string target = Path.Combine(localDir, f.Name);
            if (f.IsDirectory) DownloadDirectory(sftp, f.FullName, target, gen);
            else DownloadFile(sftp, f.FullName, target, f.Length, gen);
        }
    }
}
