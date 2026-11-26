using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;
using Avalonia;
using Avalonia.Controls;
using Avalonia.Layout;
using Avalonia.Threading;
using Renci.SshNet;

namespace IPGS.RemoteControl.CcuUI.Views
{
    /// <summary>
    /// Hộp thoại chọn 1 file ngay trên máy đích (duyệt qua SFTP). Trả về đường dẫn tuyệt đối, hoặc null nếu huỷ.
    /// Dùng ShowDialog&lt;string?&gt;(owner).
    /// </summary>
    public class RemoteFilePickerWindow : Window
    {
        private sealed record Entry(string Name, string FullName, bool IsDirectory)
        {
            public override string ToString() => (IsDirectory ? "📁 " : "📄 ") + Name;
        }

        private readonly string _host, _user, _password;
        private readonly int _port;
        private readonly TextBox _txtPath = new() { IsReadOnly = true, Height = 32, VerticalContentAlignment = VerticalAlignment.Center };
        private readonly ListBox _list = new();
        private readonly TextBlock _status = new() { FontSize = 12, Foreground = Avalonia.Media.Brushes.SlateGray, VerticalAlignment = VerticalAlignment.Center };
        private readonly Button _btnUp = new() { Content = "Lên", Padding = new Thickness(12, 6) };
        private readonly Button _btnSelect = new() { Content = "Chọn file", Padding = new Thickness(16, 8), IsEnabled = false };
        private readonly TextBox _txtSearch = new()
        {
            Height = 32,
            VerticalContentAlignment = VerticalAlignment.Center,
            PlaceholderText = "Lọc tên trong thư mục này… (Enter = tìm cả thư mục con)",
        };
        private readonly CheckBox _chkAllTypes = new() { Content = "Hiện mọi loại file", Margin = new Thickness(8, 0, 0, 0), VerticalAlignment = VerticalAlignment.Center };
        private readonly HashSet<string>? _allowedExtensions;
        private SftpClient? _sftp;
        private string _currentDir = "/";
        private bool _closing;
        // Nội dung thư mục hiện tại; _searchResults != null = đang xem kết quả tìm trong thư mục con.
        private List<Entry> _dirItems = new();
        private List<Entry>? _searchResults;
        private const int MaxSearchResults = 300;

        /// <param name="allowedExtensions">
        /// Chỉ hiện file có đuôi nằm trong danh sách (vd ".deb", ".exe"); thư mục luôn hiện. null = hiện mọi file.
        /// </param>
        public RemoteFilePickerWindow(string host, int port, string user, string password, IEnumerable<string>? allowedExtensions = null)
        {
            _host = host; _port = port; _user = user; _password = password;
            _allowedExtensions = allowedExtensions is null
                ? null
                : new HashSet<string>(allowedExtensions, StringComparer.OrdinalIgnoreCase);

            Title = "Chọn file trên máy đích";
            Width = 560; Height = 520;
            WindowStartupLocation = WindowStartupLocation.CenterOwner;

            var top = new Grid { ColumnDefinitions = new ColumnDefinitions("Auto,*"), Margin = new Thickness(12, 12, 12, 6) };
            _btnUp.Margin = new Thickness(0, 0, 8, 0);
            Grid.SetColumn(_txtPath, 1);
            top.Children.Add(_btnUp);
            top.Children.Add(_txtPath);

            var searchRow = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(12, 0, 12, 6) };
            searchRow.Children.Add(_txtSearch);
            Grid.SetColumn(_chkAllTypes, 1);
            _chkAllTypes.IsVisible = _allowedExtensions is not null;
            searchRow.Children.Add(_chkAllTypes);

            _list.Margin = new Thickness(12, 0);

            var btnCancel = new Button { Content = "Huỷ", Padding = new Thickness(16, 8), Margin = new Thickness(0, 0, 8, 0) };
            var buttons = new StackPanel { Orientation = Orientation.Horizontal, HorizontalAlignment = HorizontalAlignment.Right };
            buttons.Children.Add(btnCancel);
            buttons.Children.Add(_btnSelect);
            var bottom = new Grid { ColumnDefinitions = new ColumnDefinitions("*,Auto"), Margin = new Thickness(12) };
            bottom.Children.Add(_status);
            Grid.SetColumn(buttons, 1);
            bottom.Children.Add(buttons);

            var root = new DockPanel();
            DockPanel.SetDock(top, Dock.Top);
            DockPanel.SetDock(searchRow, Dock.Top);
            DockPanel.SetDock(bottom, Dock.Bottom);
            root.Children.Add(top);
            root.Children.Add(searchRow);
            root.Children.Add(bottom);
            root.Children.Add(_list);
            Content = root;

            _btnUp.Click += async (_, _) =>
            {
                string norm = IPGS.RemoteControl.CcuClient.ShellQuote.NormalizeSftpPath(_currentDir);
                string parent = IPGS.RemoteControl.CcuClient.ShellQuote.GetParentSftpPath(norm);
                if (string.Equals(parent, norm, StringComparison.Ordinal)) return;
                await LoadAsync(parent);
            };
            _list.SelectionChanged += (_, _) => _btnSelect.IsEnabled = _list.SelectedItem is Entry { IsDirectory: false };
            _list.DoubleTapped += async (_, _) => await ActivateSelectedAsync();
            _btnSelect.Click += (_, _) => { if (_list.SelectedItem is Entry { IsDirectory: false } f) Close(f.FullName); };
            btnCancel.Click += (_, _) => Close(null);
            // Gõ = lọc ngay trong thư mục đang mở; Enter = tìm trong cả thư mục con (chạy trên máy đích).
            _txtSearch.TextChanged += (_, _) => { _searchResults = null; ApplyFilter(); };
            _txtSearch.KeyDown += async (_, ev) =>
            {
                if (ev.Key != Avalonia.Input.Key.Enter) return;
                ev.Handled = true;
                await SearchSubfoldersAsync();
            };
            _chkAllTypes.IsCheckedChanged += (_, _) => ApplyFilter();

            Opened += async (_, _) => await ConnectAsync();
            Closed += (_, _) =>
            {
                _closing = true;
                var c = _sftp; _sftp = null;
                try { c?.Dispose(); } catch { }
            };
        }

        private async Task ConnectAsync()
        {
            _status.Text = "Đang kết nối SFTP...";
            try
            {
                var client = await Task.Run(() =>
                {
                    var c = IPGS.RemoteControl.CcuClient.SshClientFactory.CreateSftp(_host, _port, _user, _password);
                    c.Connect();
                    return c;
                });
                if (_closing) { client.Dispose(); return; }
                _sftp = client;
                string workDir = IPGS.RemoteControl.CcuClient.ShellQuote.NormalizeSftpPath(client.WorkingDirectory);
                string home = !string.IsNullOrWhiteSpace(client.WorkingDirectory) && workDir != "/"
                    ? workDir
                    : (string.IsNullOrWhiteSpace(_user) ? "/" : (_user == "root" ? "/root" : $"/home/{_user}"));
                await LoadAsync(home);
            }
            catch (Exception ex)
            {
                _status.Text = "Lỗi kết nối SFTP: " + ex.Message;
            }
        }

        private async Task LoadAsync(string dir)
        {
            var sftp = _sftp;
            if (sftp == null || !sftp.IsConnected) { _status.Text = "Chưa kết nối SFTP."; return; }
            _status.Text = "Đang tải " + dir + "...";
            try
            {
                List<Entry> items = await Task.Run(() => sftp.ListDirectory(dir)
                    .Where(f => f.Name != "." && f.Name != "..")
                    .OrderByDescending(f => f.IsDirectory).ThenBy(f => f.Name, StringComparer.OrdinalIgnoreCase)
                    .Select(f => new Entry(f.Name, f.FullName, f.IsDirectory))
                    .ToList());
                if (_closing) return;
                Dispatcher.UIThread.Post(() =>
                {
                    _currentDir = dir;
                    _txtPath.Text = dir;
                    _dirItems = items;
                    _searchResults = null;
                    _txtSearch.Text = "";
                    ApplyFilter();
                });
            }
            catch (Exception ex)
            {
                _status.Text = "Không mở được thư mục: " + ex.Message;
            }
        }

        private bool IsAllowedFile(string name) =>
            _allowedExtensions is null
            || _chkAllTypes.IsChecked == true
            || _allowedExtensions.Contains(System.IO.Path.GetExtension(name));

        /// <summary>Đổ danh sách ra màn hình theo ô lọc + định dạng hợp lệ. Thư mục luôn hiện để còn đi tiếp được.</summary>
        private void ApplyFilter()
        {
            string kw = (_txtSearch.Text ?? "").Trim();
            bool searching = _searchResults is not null;
            IEnumerable<Entry> source = _searchResults ?? _dirItems;

            var shown = source.Where(e =>
                (e.IsDirectory || IsAllowedFile(e.Name))
                && (searching || kw.Length == 0 || e.Name.Contains(kw, StringComparison.OrdinalIgnoreCase))).ToList();

            _list.ItemsSource = shown;
            int total = searching ? _searchResults!.Count : _dirItems.Count;
            string typeNote = _allowedExtensions is not null && _chkAllTypes.IsChecked != true
                ? " Chỉ hiện " + string.Join(", ", _allowedExtensions.OrderBy(s => s, StringComparer.OrdinalIgnoreCase)) + "."
                : "";
            _status.Text = searching
                ? $"Tìm \"{kw}\" trong thư mục con: {shown.Count} kết quả{(total >= MaxSearchResults ? $" (giới hạn {MaxSearchResults})" : "")}.{typeNote}"
                : $"{shown.Count}/{total} mục. Nhấp đúp để mở thư mục / chọn file.{typeNote}";
        }

        /// <summary>
        /// Tìm theo tên trong toàn bộ thư mục con của thư mục đang mở. Chạy 1 lệnh trên máy đích (find / Get-ChildItem)
        /// thay vì duyệt từng thư mục qua SFTP nên nhanh hơn nhiều.
        /// </summary>
        private async Task SearchSubfoldersAsync()
        {
            string kw = (_txtSearch.Text ?? "").Trim();
            if (kw.Length == 0) { _searchResults = null; ApplyFilter(); return; }

            string dir = _currentDir;
            _status.Text = $"Đang tìm \"{kw}\" trong {dir} và các thư mục con...";
            _txtSearch.IsEnabled = false;
            try
            {
                List<Entry> found = await Task.Run(() => RunRemoteSearch(dir, kw));
                if (_closing) return;
                _searchResults = found;
                ApplyFilter();
            }
            catch (Exception ex)
            {
                _status.Text = "Không tìm được: " + ex.Message;
            }
            finally
            {
                _txtSearch.IsEnabled = true;
                _txtSearch.Focus();
            }
        }

        private List<Entry> RunRemoteSearch(string sftpDir, string keyword)
        {
            using var ssh = IPGS.RemoteControl.CcuClient.SshClientFactory.CreateSsh(_host, _port, _user, _password);
            ssh.ConnectionInfo.Timeout = TimeSpan.FromSeconds(6);
            ssh.Connect();
            try
            {
                bool isWindows = IPGS.RemoteControl.CcuClient.RemoteOsDetector.DetectRemoteOs(ssh)
                                 == IPGS.RemoteControl.CcuClient.RemoteOsType.Windows;
                string command;
                if (isWindows)
                {
                    string winDir = IPGS.RemoteControl.CcuClient.ShellQuote.ToWindowsLocalPath(sftpDir);
                    // -Filter do hệ thống file xử lý (nhanh); ký tự đại diện trong từ khoá bị bỏ để tìm đúng chữ đã gõ.
                    string pattern = "*" + keyword.Replace("*", "").Replace("?", "") + "*";
                    string script =
                        "$ProgressPreference = 'SilentlyContinue'; " +
                        "[Console]::OutputEncoding = [System.Text.Encoding]::UTF8; " +
                        $"Get-ChildItem -LiteralPath {IPGS.RemoteControl.CcuClient.ShellQuote.QuotePowerShell(winDir)} " +
                        $"-Recurse -File -Filter {IPGS.RemoteControl.CcuClient.ShellQuote.QuotePowerShell(pattern)} -ErrorAction SilentlyContinue | " +
                        $"Select-Object -First {MaxSearchResults} -ExpandProperty FullName";
                    command = "powershell.exe -NoProfile -NonInteractive -EncodedCommand " +
                              Convert.ToBase64String(System.Text.Encoding.Unicode.GetBytes(script));
                }
                else
                {
                    // Thoát ký tự glob của find để tìm đúng chữ đã gõ.
                    string pattern = "*" + keyword.Replace("\\", "\\\\").Replace("*", "\\*").Replace("?", "\\?").Replace("[", "\\[") + "*";
                    command =
                        $"LC_ALL=C find {IPGS.RemoteControl.CcuClient.ShellQuote.Quote(sftpDir)} -maxdepth 8 -type f " +
                        $"-iname {IPGS.RemoteControl.CcuClient.ShellQuote.Quote(pattern)} 2>/dev/null | head -n {MaxSearchResults}";
                }

                using var cmd = ssh.CreateCommand(command, System.Text.Encoding.UTF8);
                cmd.CommandTimeout = TimeSpan.FromSeconds(60);
                string output = cmd.Execute() ?? string.Empty;

                string baseDir = sftpDir.TrimEnd('/') + "/";
                var result = new List<Entry>();
                foreach (string raw in output.Split(new[] { '\r', '\n' }, StringSplitOptions.RemoveEmptyEntries))
                {
                    string line = raw.Trim().TrimStart('\uFEFF');
                    if (line.Length == 0) continue;
                    // Windows trả "C:\Users\..." → đổi về dạng SFTP "/C:/Users/..." để thống nhất với phần duyệt thư mục.
                    string full = isWindows
                        ? IPGS.RemoteControl.CcuClient.ShellQuote.NormalizeSftpPath(line)
                        : line;
                    string display = full.StartsWith(baseDir, StringComparison.OrdinalIgnoreCase) ? full[baseDir.Length..] : full;
                    result.Add(new Entry(display, full, false));
                }
                return result;
            }
            finally
            {
                try { ssh.Disconnect(); } catch { }
            }
        }

        private async Task ActivateSelectedAsync()
        {
            if (_list.SelectedItem is not Entry e) return;
            if (e.IsDirectory) await LoadAsync(e.FullName);
            else Close(e.FullName);
        }
    }
}
