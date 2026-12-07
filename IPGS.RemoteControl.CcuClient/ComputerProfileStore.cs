using System.Text.Json;

namespace IPGS.RemoteControl.CcuClient;

/// <summary>
/// Quản lý lưu trữ hồ sơ máy tính ZCU và lịch sử kết nối vào file JSON trên ổ đĩa.
/// File lưu giữ mặc định tại %APPDATA%\iPGS\RemoteControl\profiles.json.
/// </summary>
public sealed class ComputerProfileStore : IComputerProfileStore
{
    private readonly string _filePath;
    private readonly object _lockObj = new();
    private readonly List<ComputerProfile> _profiles = new();

    private static readonly JsonSerializerOptions JsonOptions = new()
    {
        WriteIndented = true,
        PropertyNameCaseInsensitive = true
    };

    /// <summary>
    /// Singleton instance tiện dùng cho ứng dụng.
    /// </summary>
    public static ComputerProfileStore Instance { get; } = new ComputerProfileStore();

    public ComputerProfileStore(string? customFilePath = null)
    {
        if (!string.IsNullOrWhiteSpace(customFilePath))
        {
            _filePath = customFilePath;
        }
        else
        {
            string appData = Environment.GetFolderPath(Environment.SpecialFolder.ApplicationData);
            if (string.IsNullOrEmpty(appData))
            {
                appData = AppDomain.CurrentDomain.BaseDirectory;
            }
            string dir = Path.Combine(appData, "iPGS", "RemoteControl");
            _filePath = Path.Combine(dir, "profiles.json");
        }

        Load();
    }

    public IReadOnlyList<ComputerProfile> GetAll()
    {
        lock (_lockObj)
        {
            // Thứ tự ỔN ĐỊNH (theo tên rồi IP) — không đổi khi thao tác/kết nối máy,
            // tránh máy vừa thao tác nhảy lên đầu danh sách. Tab "Lịch sử" tự sắp theo LastConnectedAt ở UI.
            return _profiles.OrderBy(p => p.DisplayName, NaturalComparer.Instance)
                            .ThenBy(p => p.Host, NaturalComparer.Instance)
                            .ToList();
        }
    }

    public ComputerProfile? GetById(string id)
    {
        lock (_lockObj)
        {
            return _profiles.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
        }
    }

    public ComputerProfile Save(ComputerProfile profile)
    {
        lock (_lockObj)
        {
            var saved = SaveCore(profile);
            Persist();
            return saved;
        }
    }

    /// <summary>
    /// Lưu nhiều hồ sơ (cửa sổ "Thêm nhiều máy") — cùng quy tắc gộp như <see cref="Save"/>
    /// nhưng chỉ ghi <c>profiles.json</c> MỘT lần thay vì mỗi máy một lần.
    /// </summary>
    public void SaveMany(IEnumerable<ComputerProfile> profiles)
    {
        lock (_lockObj)
        {
            foreach (var profile in profiles)
                SaveCore(profile);
            Persist();
        }
    }

    /// <summary>Gộp/thêm 1 hồ sơ vào bộ nhớ (gọi trong lock, chưa ghi file).</summary>
    private ComputerProfile SaveCore(ComputerProfile profile)
    {
        {
            var existing = _profiles.FirstOrDefault(p => p.Id.Equals(profile.Id, StringComparison.OrdinalIgnoreCase));
            // Chống trùng: profile mới (Id chưa có) nhưng đã có máy cùng Host+Port → gộp vào máy cũ
            // thay vì thêm bản sao (VD: wizard "Cài remote" rồi "Thêm máy tính").
            if (existing == null && !string.IsNullOrWhiteSpace(profile.Host))
            {
                existing = _profiles.FirstOrDefault(p =>
                    p.Host.Equals(profile.Host, StringComparison.OrdinalIgnoreCase) && p.Port == profile.Port);
            }
            if (existing != null)
            {
                existing.Name = profile.Name;
                existing.Host = profile.Host;
                existing.Port = profile.Port;
                existing.Token = profile.Token;
                existing.Notes = profile.Notes;
                existing.SshPort = profile.SshPort;
                existing.SshUsername = profile.SshUsername;
                existing.SshPassword = profile.SshPassword;
                if (profile.LastConnectedAt.HasValue)
                {
                    existing.LastConnectedAt = profile.LastConnectedAt;
                }
                existing.LastAppInstallerPath = profile.LastAppInstallerPath;
                existing.LastUninstallPackage = profile.LastUninstallPackage;
                existing.LastLaunchPackage = profile.LastLaunchPackage;
                existing.MacAddress = profile.MacAddress;
                if (!string.IsNullOrEmpty(profile.TlsCertFingerprint)) existing.TlsCertFingerprint = profile.TlsCertFingerprint;
                // Cấu hình cài agent: chỉ ghi đè khi bên gọi có giá trị — các màn hình khác (Sửa máy...)
                // không biết các trường này, không được làm mất chúng.
                if (profile.SetupAllowedClientIPs != null) existing.SetupAllowedClientIPs = profile.SetupAllowedClientIPs;
                if (profile.SetupTargetFps.HasValue) existing.SetupTargetFps = profile.SetupTargetFps;
                if (profile.SetupJpegQuality.HasValue) existing.SetupJpegQuality = profile.SetupJpegQuality;
                if (profile.SetupMaxConcurrentClients.HasValue) existing.SetupMaxConcurrentClients = profile.SetupMaxConcurrentClients;
            }
            else
            {
                if (string.IsNullOrWhiteSpace(profile.Id))
                {
                    profile.Id = Guid.NewGuid().ToString("N");
                }
                _profiles.Add(profile);
                existing = profile;
            }

            return existing;
        }
    }

    public bool Delete(string id)
    {
        lock (_lockObj)
        {
            int count = _profiles.RemoveAll(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (count > 0)
            {
                Persist();
                return true;
            }
            return false;
        }
    }

    /// <summary>
    /// Sau khi gỡ Remote Agent trên máy đích: xoá token + vân tay TLS đã ghim (agent mới cài lại sẽ có token/chứng chỉ
    /// mới), GIỮ IP, SSH và cấu hình cài để bấm "Cài remote" lại được ngay. Trả false nếu không có máy này.
    /// </summary>
    public bool MarkAgentRemoved(string id)
    {
        lock (_lockObj)
        {
            var profile = _profiles.FirstOrDefault(p => p.Id.Equals(id, StringComparison.OrdinalIgnoreCase));
            if (profile == null) return false;
            profile.Token = string.Empty;
            profile.TlsCertFingerprint = null;
            Persist();
            return true;
        }
    }

    /// <summary>Xoá nhiều máy (xoá hàng loạt) — chỉ ghi <c>profiles.json</c> một lần. Trả về số máy đã xoá.</summary>
    public int DeleteMany(IEnumerable<string> ids)
    {
        var set = new HashSet<string>(ids, StringComparer.OrdinalIgnoreCase);
        lock (_lockObj)
        {
            int count = _profiles.RemoveAll(p => set.Contains(p.Id));
            if (count > 0) Persist();
            return count;
        }
    }

    public ComputerProfile RecordConnection(string host, int port, string token, string? name = null)
    {
        lock (_lockObj)
        {
            var existing = _profiles.FirstOrDefault(p =>
                p.Host.Equals(host, StringComparison.OrdinalIgnoreCase) && p.Port == port);

            if (existing != null)
            {
                existing.LastConnectedAt = DateTimeOffset.Now;
                if (!string.IsNullOrWhiteSpace(token))
                {
                    existing.Token = token;
                }
                if (!string.IsNullOrWhiteSpace(name) && string.IsNullOrWhiteSpace(existing.Name))
                {
                    existing.Name = name;
                }
                Persist();
                return existing;
            }
            else
            {
                var newProfile = new ComputerProfile
                {
                    Id = Guid.NewGuid().ToString("N"),
                    Name = !string.IsNullOrWhiteSpace(name) ? name : $"Máy ({host})",
                    Host = host,
                    Port = port,
                    Token = token,
                    LastConnectedAt = DateTimeOffset.Now,
                    CreatedAt = DateTimeOffset.Now
                };
                _profiles.Add(newProfile);
                Persist();
                return newProfile;
            }
        }
    }

    /// <summary>
    /// Cập nhật vân tay chứng chỉ TLS (TOFU - Trust On First Use) khi kết nối thành công.
    /// </summary>
    public void UpdateTlsFingerprint(string host, int port, string fingerprint)
    {
        if (string.IsNullOrWhiteSpace(fingerprint)) return;
        lock (_lockObj)
        {
            var existing = _profiles.FirstOrDefault(p =>
                p.Host.Equals(host, StringComparison.OrdinalIgnoreCase) && p.Port == port);
            if (existing != null && string.IsNullOrEmpty(existing.TlsCertFingerprint))
            {
                existing.TlsCertFingerprint = fingerprint;
                Persist();
            }
        }
    }

    /// <summary>
    /// Ghi ĐÈ vân tay chứng chỉ TLS đã ghim (khác <see cref="UpdateTlsFingerprint"/> chỉ ghi khi trống).
    /// Chỉ gọi ngay sau khi CCU vừa tự cài/cài lại ZcuAgent qua SSH (agent có thể đã đổi chứng chỉ).
    /// <paramref name="fingerprint"/> null/rỗng = bỏ ghim → lần kết nối sau tự ghim lại (TOFU).
    /// Trả về true nếu có hồ sơ khớp Host+Port.
    /// </summary>
    public bool ReplaceTlsFingerprint(string host, int port, string? fingerprint)
    {
        lock (_lockObj)
        {
            var existing = _profiles.FirstOrDefault(p =>
                p.Host.Equals(host, StringComparison.OrdinalIgnoreCase) && p.Port == port);
            if (existing == null) return false;

            var value = string.IsNullOrWhiteSpace(fingerprint) ? null : fingerprint.Trim().ToUpperInvariant();
            if (!string.Equals(existing.TlsCertFingerprint, value, StringComparison.OrdinalIgnoreCase))
            {
                existing.TlsCertFingerprint = value;
                Persist();
            }
            return true;
        }
    }

    /// <summary>So sánh chuỗi có số theo giá trị (P2 < P10, 192.168.0.9 < 192.168.0.10).</summary>
    private sealed class NaturalComparer : IComparer<string?>
    {
        public static readonly NaturalComparer Instance = new();

        public int Compare(string? x, string? y)
        {
            x ??= ""; y ??= "";
            int i = 0, j = 0;
            while (i < x.Length && j < y.Length)
            {
                if (char.IsDigit(x[i]) && char.IsDigit(y[j]))
                {
                    int si = i, sj = j;
                    while (i < x.Length && char.IsDigit(x[i])) i++;
                    while (j < y.Length && char.IsDigit(y[j])) j++;
                    string a = x[si..i].TrimStart('0'), b = y[sj..j].TrimStart('0');
                    if (a.Length != b.Length) return a.Length.CompareTo(b.Length);
                    int c = string.CompareOrdinal(a, b);
                    if (c != 0) return c;
                }
                else
                {
                    int c = char.ToUpperInvariant(x[i]).CompareTo(char.ToUpperInvariant(y[j]));
                    if (c != 0) return c;
                    i++; j++;
                }
            }
            return (x.Length - i).CompareTo(y.Length - j);
        }
    }

    private void Load()
    {
        lock (_lockObj)
        {
            try
            {
                _profiles.Clear();
                if (File.Exists(_filePath))
                {
                    string json = File.ReadAllText(_filePath);
                    var items = JsonSerializer.Deserialize<List<ComputerProfile>>(json, JsonOptions);
                    if (items != null)
                    {
                        // S7: giải mã secret DPAPI. Giá trị plaintext cũ (không prefix enc:v1:)
                        // đọc được bình thường — sẽ tự migrate sang mã hoá ở lần Persist kế tiếp.
                        foreach (var item in items)
                        {
                            item.Token = SecretProtector.Unprotect(item.Token) ?? string.Empty;
                            item.SshPassword = SecretProtector.Unprotect(item.SshPassword);
                        }
                        _profiles.AddRange(items);
                    }
                }
            }
            catch (Exception ex)
            {
                // Q8: KHÔNG nuốt im lặng — log rõ + backup file hỏng để user không mất
                // dữ liệu vĩnh viễn (có thể khôi phục tay từ file .corrupt-*).
                string warn = $"[ComputerProfileStore] Không đọc được {_filePath}: {ex.Message} — danh sách profile tạm thời rỗng.";
                System.Diagnostics.Trace.TraceWarning(warn);
                try { Console.Error.WriteLine(warn); } catch { /* ignore */ }
                try
                {
                    if (File.Exists(_filePath))
                    {
                        string backupPath = $"{_filePath}.corrupt-{DateTime.Now:yyyyMMdd-HHmmss}";
                        File.Copy(_filePath, backupPath, overwrite: true);
                        System.Diagnostics.Trace.TraceWarning(
                            $"[ComputerProfileStore] Đã backup file hỏng sang: {backupPath}");
                    }
                }
                catch { /* backup best-effort */ }
            }
        }
    }

    private void Persist()
    {
        try
        {
            string? dir = Path.GetDirectoryName(_filePath);
            if (!string.IsNullOrEmpty(dir) && !Directory.Exists(dir))
            {
                Directory.CreateDirectory(dir);
            }

            // S7: serialize bản sao với secret đã mã hoá DPAPI — KHÔNG mutate object
            // trong bộ nhớ (UI/binding vẫn dùng plaintext runtime).
            var storageList = _profiles.Select(CloneForStorage).ToList();
            string json = JsonSerializer.Serialize(storageList, JsonOptions);

            // Q7: ghi atomic — ghi file tạm rồi File.Move(overwrite) để crash giữa chừng
            // không phá hỏng profiles.json hiện có.
            string tmpPath = _filePath + ".tmp";
            File.WriteAllText(tmpPath, json);
            File.Move(tmpPath, _filePath, overwrite: true);
        }
        catch (Exception ex)
        {
            System.Diagnostics.Debug.WriteLine($"[ComputerProfileStore] Error persisting profiles to {_filePath}: {ex.Message}");
        }
    }

    /// <summary>Bản sao chỉ gồm các field được lưu (bỏ state runtime), secret đã mã hoá.</summary>
    private static ComputerProfile CloneForStorage(ComputerProfile p) => new()
    {
        Id = p.Id,
        Name = p.Name,
        Host = p.Host,
        Port = p.Port,
        Token = SecretProtector.Protect(p.Token) ?? string.Empty,
        Notes = p.Notes,
        MacAddress = p.MacAddress,
        SshPort = p.SshPort,
        SshUsername = p.SshUsername,
        SshPassword = SecretProtector.Protect(p.SshPassword),
        LastConnectedAt = p.LastConnectedAt,
        LastAppInstallerPath = p.LastAppInstallerPath,
        LastUninstallPackage = p.LastUninstallPackage,
        LastLaunchPackage = p.LastLaunchPackage,
        SetupAllowedClientIPs = p.SetupAllowedClientIPs,
        SetupTargetFps = p.SetupTargetFps,
        SetupJpegQuality = p.SetupJpegQuality,
        SetupMaxConcurrentClients = p.SetupMaxConcurrentClients,
        TlsCertFingerprint = p.TlsCertFingerprint,
        CreatedAt = p.CreatedAt
    };
}
