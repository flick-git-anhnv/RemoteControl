using System;
using System.Collections.Generic;
using System.Linq;
using System.Net;
using System.Net.Sockets;
using System.Text;
using System.Text.RegularExpressions;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;

namespace IPGS.RemoteControl.CcuClient
{
    /// <summary>Một địa chỉ IPv4 kèm độ dài prefix.</summary>
    public sealed record IpEntry(string Ip, int Prefix)
    {
        /// <summary>Subnet mask dạng thập phân (VD 255.255.255.0).</summary>
        public string Mask
        {
            get
            {
                uint m = Prefix <= 0 ? 0 : Prefix >= 32 ? uint.MaxValue : ~(uint.MaxValue >> Prefix);
                return $"{m >> 24}.{(m >> 16) & 255}.{(m >> 8) & 255}.{m & 255}";
            }
        }
    }

    /// <summary>Gateway mặc định (route 0.0.0.0/0) kèm metric; metric nhỏ hơn = ưu tiên hơn, 0 = mặc định của hệ thống.</summary>
    public sealed record GatewayEntry(string Gateway, int Metric);

    /// <summary>Một card mạng IPv4 đang kết nối trên máy đích.</summary>
    /// <param name="Name">Linux: tên thiết bị (eth0, enp3s0...). Windows: InterfaceAlias ("Ethernet").</param>
    /// <param name="Id">Linux: tên connection NetworkManager. Windows: InterfaceIndex.</param>
    public sealed record NetworkAdapterInfo(string Name, string Id, bool IsDhcp,
        IReadOnlyList<IpEntry> Addresses, IReadOnlyList<GatewayEntry> Gateways, string Dns)
    {
        public string Display => $"{Name} — {(Addresses.Count == 0 ? "chưa có IP" : string.Join(", ", Addresses.Select(a => a.Ip + "/" + a.Prefix)))} ({(IsDhcp ? "DHCP" : "IP tĩnh")})";
    }

    /// <summary>Cấu hình IPv4 muốn áp dụng (DHCP, hoặc danh sách IP tĩnh + gateway + DNS).</summary>
    public sealed record NetworkChangeRequest(bool UseDhcp, IReadOnlyList<IpEntry> Addresses, IReadOnlyList<GatewayEntry> Gateways, string Dns);

    /// <summary>
    /// Đọc và đổi cấu hình IPv4 của máy đích qua SSH. Linux/Ubuntu/Lubuntu dùng NetworkManager (nmcli);
    /// Windows dùng cmdlet NetTCPIP. Việc đổi IP chạy bằng script TÁCH khỏi phiên SSH (vì đổi IP sẽ làm đứt SSH) và
    /// tự hoàn tác về cấu hình cũ nếu sau khi đổi không ping được gateway mới.
    /// </summary>
    public sealed class RemoteNetworkConfigService
    {
        private static readonly Regex DeviceNameRegex = new(@"^[A-Za-z0-9][A-Za-z0-9._:-]{0,14}$", RegexOptions.Compiled);

        // ── Kiểm tra đầu vào (script nội suy các giá trị này nên chỉ nhận đúng định dạng IPv4) ──

        public static bool IsValidIPv4(string? s)
            => !string.IsNullOrWhiteSpace(s)
               && s.Count(c => c == '.') == 3
               && IPAddress.TryParse(s.Trim(), out var ip)
               && ip.AddressFamily == AddressFamily.InterNetwork
               && s.Trim().All(c => char.IsAsciiDigit(c) || c == '.');

        /// <summary>Nhận "24", "/24" hoặc subnet mask "255.255.255.0" → độ dài prefix (1–32). Sai định dạng → false.</summary>
        public static bool TryParsePrefix(string? text, out int prefix)
        {
            prefix = 0;
            text = (text ?? string.Empty).Trim().TrimStart('/');
            if (text.Length == 0) return false;
            if (int.TryParse(text, out int n)) { prefix = n; return n is >= 1 and <= 32; }
            if (!IsValidIPv4(text)) return false;
            uint m = BitConverter.ToUInt32(IPAddress.Parse(text).GetAddressBytes().Reverse().ToArray(), 0);
            if (m == 0) return false;
            // Mask hợp lệ = chuỗi bit 1 liên tục từ trái: ~m + 1 phải là luỹ thừa của 2.
            uint inv = ~m;
            if ((inv & (inv + 1)) != 0) return false;
            prefix = System.Numerics.BitOperations.PopCount(m);
            return true;
        }

        /// <summary>Kiểm tra một địa chỉ IP tĩnh; trả thông báo lỗi tiếng Việt hoặc null nếu hợp lệ.</summary>
        public static string? ValidateIp(string? ip, int prefix)
        {
            if (!IsValidIPv4(ip)) return "Địa chỉ IPv4 không hợp lệ (ví dụ 192.168.1.100).";
            var a = IPAddress.Parse(ip!.Trim()).GetAddressBytes();
            if (a[0] == 0 || a[0] == 127 || a[0] >= 224) return "Địa chỉ IP phải là địa chỉ máy (unicast), không dùng 0.x, 127.x hoặc dải multicast.";
            if (prefix is < 1 or > 32) return "Subnet mask / tiền tố CIDR không hợp lệ (255.255.255.0 hoặc số từ 1 đến 32).";
            return null;
        }

        /// <summary>Kiểm tra một gateway: đúng IPv4 và metric 0–9999.</summary>
        public static string? ValidateGateway(string? gw, int metric)
        {
            if (!IsValidIPv4(gw)) return "Địa chỉ gateway không hợp lệ (ví dụ 192.168.1.1).";
            if (metric is < 0 or > 9999) return "Metric phải từ 0 đến 9999.";
            return null;
        }

        /// <summary>Kiểm tra toàn bộ yêu cầu; trả thông báo lỗi tiếng Việt hoặc null nếu hợp lệ.</summary>
        public static string? Validate(NetworkChangeRequest r)
        {
            if (r.UseDhcp) return null;
            if (r.Addresses.Count == 0) return "Cần ít nhất một địa chỉ IP tĩnh.";
            foreach (var a in r.Addresses)
            {
                var e = ValidateIp(a.Ip, a.Prefix);
                if (e != null) return $"{a.Ip}: {e}";
            }
            if (r.Addresses.Select(a => a.Ip.Trim()).Distinct().Count() != r.Addresses.Count) return "Có địa chỉ IP bị trùng trong danh sách.";
            foreach (var g in r.Gateways)
            {
                var e = ValidateGateway(g.Gateway, g.Metric);
                if (e != null) return $"{g.Gateway}: {e}";
                if (!r.Addresses.Any(a => SameSubnet(a.Ip, g.Gateway, a.Prefix)))
                    return $"Gateway {g.Gateway} không cùng mạng con với địa chỉ IP nào trong danh sách.";
            }
            if (r.Gateways.Select(g => g.Gateway.Trim()).Distinct().Count() != r.Gateways.Count) return "Có gateway bị trùng trong danh sách.";
            foreach (var d in SplitDns(r.Dns))
                if (!IsValidIPv4(d)) return $"DNS '{d}' không hợp lệ.";
            return null;
        }

        private static IEnumerable<string> SplitDns(string? dns)
            => (dns ?? string.Empty).Split(new[] { ',', ';', ' ' }, StringSplitOptions.RemoveEmptyEntries).Select(x => x.Trim());

        private static bool SameSubnet(string a, string b, int prefix)
        {
            uint Num(string s) => BitConverter.ToUInt32(IPAddress.Parse(s).GetAddressBytes().Reverse().ToArray(), 0);
            uint mask = prefix >= 32 ? uint.MaxValue : ~(uint.MaxValue >> prefix);
            return (Num(a) & mask) == (Num(b) & mask);
        }

        private static string B64(string script) => Convert.ToBase64String(Encoding.UTF8.GetBytes(script));

        // ── Đọc cấu hình ──

        /// <summary>Script bash liệt kê card Ethernet/Wi-Fi đang kết nối: <c>dev|connection|method|ip/prefix|gateway|dns,dns</c>.</summary>
        internal const string LinuxReadScript =
            "command -v nmcli >/dev/null 2>&1 || { echo NO_NMCLI; exit 0; }\n" +
            "nmcli -t -f DEVICE,TYPE,STATE dev status | while IFS=: read -r d t st; do\n" +
            "  case \"$t\" in ethernet|wifi) ;; *) continue;; esac\n" +
            "  [ \"$st\" = connected ] || continue\n" +
            "  c=$(nmcli -g GENERAL.CONNECTION dev show \"$d\")\n" +
            "  m=$(nmcli -g ipv4.method con show \"$c\")\n" +
            "  a=$(ip -4 -o addr show dev \"$d\" | awk '{print $4}' | paste -sd';')\n" +
            "  g=$(ip -4 route show default dev \"$d\" | awk '{gw=\"\"; mt=0; for(i=1;i<=NF;i++){if($i==\"via\")gw=$(i+1); if($i==\"metric\")mt=$(i+1)} if(gw!=\"\") print gw\"@\"mt}' | paste -sd';')\n" +
            "  n=$(nmcli -t -f IP4.DNS dev show \"$d\" | cut -d: -f2- | tr '\\n' ',' | sed 's/,$//')\n" +
            "  echo \"$d|$c|$m|$a|$g|$n\"\n" +
            "done\n";

        internal static string LinuxReadCommand() => "echo " + B64(LinuxReadScript) + " | base64 -d | bash";

        internal static string BuildWindowsReadScript() =>
            "$ProgressPreference='SilentlyContinue'; $ErrorActionPreference='SilentlyContinue'; " +
            "[Console]::OutputEncoding=[System.Text.Encoding]::UTF8; " +
            "Get-NetIPConfiguration | Where-Object { $_.IPv4Address -and $_.NetAdapter.Status -eq 'Up' } | ForEach-Object { " +
            "$ad=(@($_.IPv4Address | ForEach-Object { $_.IPAddress + '/' + $_.PrefixLength }) -join ';'); " +
            "$gw=(@(Get-NetRoute -InterfaceIndex $_.InterfaceIndex -DestinationPrefix '0.0.0.0/0' -PolicyStore ActiveStore -ErrorAction SilentlyContinue | ForEach-Object { [string]$_.NextHop + '@' + [string]$_.RouteMetric }) -join ';'); " +
            "$dns=(@($_.DNSServer | Where-Object { $_.AddressFamily -eq 2 } | ForEach-Object { $_.ServerAddresses }) -join ','); " +
            "$dh=[string](Get-NetIPInterface -InterfaceIndex $_.InterfaceIndex -AddressFamily IPv4).Dhcp; " +
            "[string]$_.InterfaceAlias + '|' + [string]$_.InterfaceIndex + '|' + $dh + '|' + $ad + '|' + $gw + '|' + $dns }";

        public static string BuildWindowsReadCommand()
            => RemoteAppInstallService.EncodePowerShell(BuildWindowsReadScript());

        /// <summary>Phân tích output của hai script đọc (6 cột '|'; cột 4 = "ip/prefix;ip/prefix", cột 5 = "gateway@metric;...").</summary>
        public static List<NetworkAdapterInfo> ParseAdapters(string? output, RemoteOsType os)
        {
            var list = new List<NetworkAdapterInfo>();
            foreach (var raw in (output ?? string.Empty).Split('\n'))
            {
                var p = raw.Trim().Split('|');
                if (p.Length < 6) continue;

                var addrs = new List<IpEntry>();
                foreach (var part in p[3].Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    int slash = part.IndexOf('/');
                    if (slash <= 0 || !int.TryParse(part[(slash + 1)..], out int prefix)) continue;
                    addrs.Add(new IpEntry(part[..slash].Trim(), prefix));
                }
                var gws = new List<GatewayEntry>();
                foreach (var part in p[4].Split(';', StringSplitOptions.RemoveEmptyEntries))
                {
                    var gm = part.Split('@');
                    int.TryParse(gm.Length > 1 ? gm[1] : "0", out int metric);
                    if (gm[0].Trim().Length > 0) gws.Add(new GatewayEntry(gm[0].Trim(), metric));
                }
                // Máy đích có thể có nhiều tuyến mặc định cùng gateway (VD tuyến ngoài NetworkManager + tuyến DHCP) → gộp, giữ metric nhỏ nhất.
                gws = gws.GroupBy(g => g.Gateway).Select(grp => grp.OrderBy(g => g.Metric).First()).ToList();
                bool dhcp = os == RemoteOsType.Windows
                    ? p[2].Equals("Enabled", StringComparison.OrdinalIgnoreCase)
                    : !p[2].Equals("manual", StringComparison.OrdinalIgnoreCase);
                list.Add(new NetworkAdapterInfo(p[0], p[1], dhcp, addrs, gws, p[5]));
            }
            return list;
        }

        public Task<(RemoteOsType Os, List<NetworkAdapterInfo> Adapters)> GetAdaptersAsync(
            RemoteAppInstallOptions o, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                using var ssh = SshClientFactory.CreateSsh(o.Host, o.SshPort, o.Username, o.Password);
                ssh.Connect();
                var os = RemoteOsDetector.DetectRemoteOs(ssh);
                string text;
                if (os == RemoteOsType.Windows)
                {
                    var (winOut, winErr, winExit) = SshClientFactory.ExecuteWindowsPowerShell(
                        ssh, BuildWindowsReadScript(), "netread", TimeSpan.FromSeconds(30));
                    if (string.IsNullOrWhiteSpace(winOut) && winExit != 0)
                        throw new InvalidOperationException("Không đọc được cấu hình mạng trên máy Windows: " +
                            (SshClientFactory.SummarizeError(winErr) ?? $"mã thoát {winExit}"));
                    text = winOut;
                }
                else
                {
                    using var cmd = ssh.CreateCommand(LinuxReadCommand(), Encoding.UTF8);
                    cmd.CommandTimeout = TimeSpan.FromSeconds(30);
                    text = cmd.Execute();
                }
                ssh.Disconnect();
                if (text.Contains("NO_NMCLI"))
                    throw new InvalidOperationException("Máy Linux này không có NetworkManager (nmcli) — chưa hỗ trợ đổi IP tự động (VD Ubuntu Server dùng netplan).");
                return (os, ParseAdapters(text, os));
            }, ct);
        }

        // ── Áp dụng cấu hình ──

        /// <summary>Script bash (chạy bằng root, tách phiên) đổi IP bằng nmcli, tự hoàn tác nếu không ping được gateway.</summary>
        public static string BuildLinuxApplyScript(string connection, NetworkChangeRequest r)
        {
            string con = ShellQuote.Quote(connection);
            var sb = new StringBuilder();
            sb.Append("#!/bin/bash\nexec >>/tmp/kz-netcfg.log 2>&1\necho \"--- $(date) ---\"\n");
            sb.Append($"CON={con}\n");
            sb.Append("OM=$(nmcli -g ipv4.method con show \"$CON\"); OA=$(nmcli -g ipv4.addresses con show \"$CON\")\n");
            sb.Append("OG=$(nmcli -g ipv4.gateway con show \"$CON\"); OD=$(nmcli -g ipv4.dns con show \"$CON\")\n");
            sb.Append("OR=$(nmcli -g ipv4.routes con show \"$CON\"); OT=$(nmcli -g ipv4.route-metric con show \"$CON\")\n");
            sb.Append("sleep 2\n");
            if (r.UseDhcp)
            {
                sb.Append("nmcli con mod \"$CON\" ipv4.method auto ipv4.addresses \"\" ipv4.gateway \"\" ipv4.dns \"\" ipv4.routes \"\" ipv4.route-metric -1\n");
                sb.Append("nmcli con up \"$CON\" || echo 'LOI: con up that bai'\n");
            }
            else
            {
                string addrs = string.Join(",", r.Addresses.Select(a => $"{a.Ip.Trim()}/{a.Prefix}"));
                string dns = string.Join(",", SplitDns(r.Dns));
                // Gateway ưu tiên cao nhất (metric nhỏ nhất) → ipv4.gateway; còn lại → ipv4.routes "0.0.0.0/0 gw metric".
                var gws = r.Gateways.OrderBy(g => g.Metric).ToList();
                string gw1 = gws.Count > 0 ? gws[0].Gateway.Trim() : string.Empty;
                string metric = gws.Count > 0 && gws[0].Metric > 0 ? gws[0].Metric.ToString() : "-1";
                string routes = string.Join(",", gws.Skip(1).Select(g => $"0.0.0.0/0 {g.Gateway.Trim()} {g.Metric}"));
                sb.Append($"nmcli con mod \"$CON\" ipv4.method manual ipv4.addresses '{addrs}' ipv4.gateway '{gw1}' ipv4.route-metric {metric} ipv4.routes '{routes}' ipv4.dns '{dns}'\n");
                sb.Append("nmcli con up \"$CON\" || echo 'LOI: con up that bai'\n");
                if (gw1.Length > 0)
                {
                    sb.Append("ok=0; for i in 1 2 3 4 5 6 7 8; do ping -c1 -W2 " + gw1 + " >/dev/null 2>&1 && ok=1 && break; sleep 2; done\n");
                    sb.Append("if [ $ok -ne 1 ]; then echo 'Khong ping duoc gateway moi -> hoan tac'; ");
                    sb.Append("nmcli con mod \"$CON\" ipv4.method \"$OM\" ipv4.addresses \"$OA\" ipv4.gateway \"$OG\" ipv4.dns \"$OD\" ipv4.routes \"$OR\" ipv4.route-metric \"${OT:--1}\"; nmcli con up \"$CON\"; fi\n");
                }
            }
            return sb.ToString();
        }

        /// <summary>Script PowerShell (ASCII, chạy tách phiên) đổi IP bằng NetTCPIP, tự hoàn tác nếu không ping được gateway.</summary>
        public static string BuildWindowsApplyScript(int ifIndex, NetworkChangeRequest r)
        {
            string dnsArr = "@(" + string.Join(",", SplitDns(r.Dns).Select(d => "'" + d + "'")) + ")";
            string addrArr = "@(" + string.Join(",", r.Addresses.Select(a => $"[pscustomobject]@{{ip='{a.Ip.Trim()}';p={a.Prefix}}}")) + ")";
            var gws = r.Gateways.OrderBy(g => g.Metric).ToList();
            string gwArr = "@(" + string.Join(",", gws.Select(g => $"[pscustomobject]@{{gw='{g.Gateway.Trim()}';m={g.Metric}}}")) + ")";
            var sb = new StringBuilder();
            sb.Append("$ErrorActionPreference='Stop'; $idx=" + ifIndex + "; $log='C:\\ProgramData\\kztek-netcfg.log'\n");
            sb.Append("function L($m){ Add-Content -Path $log -Value ((Get-Date -Format 'yyyy-MM-dd HH:mm:ss') + ' ' + $m) }\n");
            sb.Append("$oldDhcp = ((Get-NetIPInterface -InterfaceIndex $idx -AddressFamily IPv4).Dhcp -eq 'Enabled')\n");
            sb.Append("$oldAddrs = @(Get-NetIPAddress -InterfaceIndex $idx -AddressFamily IPv4 | ForEach-Object { [pscustomobject]@{ip=$_.IPAddress;p=$_.PrefixLength} })\n");
            sb.Append("$oldGws = @(Get-NetRoute -InterfaceIndex $idx -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | ForEach-Object { [pscustomobject]@{gw=[string]$_.NextHop;m=[int]$_.RouteMetric} })\n");
            sb.Append("$oldDns = @((Get-DnsClientServerAddress -InterfaceIndex $idx -AddressFamily IPv4).ServerAddresses)\n");
            sb.Append("function ClearIp { Get-NetRoute -InterfaceIndex $idx -DestinationPrefix '0.0.0.0/0' -ErrorAction SilentlyContinue | Remove-NetRoute -Confirm:$false -ErrorAction SilentlyContinue; ");
            sb.Append("Get-NetIPAddress -InterfaceIndex $idx -AddressFamily IPv4 -ErrorAction SilentlyContinue | Remove-NetIPAddress -Confirm:$false -ErrorAction SilentlyContinue }\n");
            sb.Append("function SetStatic($addrs,$gws,$dns) { Set-NetIPInterface -InterfaceIndex $idx -Dhcp Disabled; ClearIp; ");
            sb.Append("foreach ($a in $addrs) { New-NetIPAddress -InterfaceIndex $idx -IPAddress $a.ip -PrefixLength $a.p | Out-Null }; ");
            sb.Append("foreach ($g in $gws) { New-NetRoute -InterfaceIndex $idx -DestinationPrefix '0.0.0.0/0' -NextHop $g.gw -RouteMetric $g.m | Out-Null }; ");
            sb.Append("if (@($dns).Count -gt 0) { Set-DnsClientServerAddress -InterfaceIndex $idx -ServerAddresses $dns } else { Set-DnsClientServerAddress -InterfaceIndex $idx -ResetServerAddresses } }\n");
            sb.Append("function SetDhcp { ClearIp; Set-NetIPInterface -InterfaceIndex $idx -Dhcp Enabled; Set-DnsClientServerAddress -InterfaceIndex $idx -ResetServerAddresses; ipconfig /renew | Out-Null }\n");
            sb.Append("function Rollback { L 'Hoan tac ve cau hinh cu'; try { if ($oldDhcp) { SetDhcp } else { SetStatic $oldAddrs $oldGws $oldDns } } catch { L ('Hoan tac loi: ' + $_.Exception.Message) } }\n");
            sb.Append("Start-Sleep -Seconds 2\n");
            sb.Append("try {\n");
            if (r.UseDhcp)
                sb.Append("  SetDhcp; L 'Da chuyen sang DHCP'\n");
            else
            {
                sb.Append($"  SetStatic {addrArr} {gwArr} {dnsArr}; L 'Da dat IP tinh'\n");
                if (gws.Count > 0)
                    sb.Append($"  Start-Sleep -Seconds 4; if (-not (Test-Connection -ComputerName '{gws[0].Gateway.Trim()}' -Count 3 -Quiet)) {{ L 'Khong ping duoc gateway moi'; Rollback }}\n");
            }
            sb.Append("} catch { L ('Loi: ' + $_.Exception.Message); Rollback }\n");
            return sb.ToString();
        }

        /// <summary>Script ghi script đổi IP vào ProgramData rồi chạy bằng WMI Win32_Process.Create để thoát khỏi phiên SSH.</summary>
        internal static string BuildWindowsLaunchApplyScript(int ifIndex, NetworkChangeRequest r)
        {
            string inner = B64(BuildWindowsApplyScript(ifIndex, r));
            return
                "$ErrorActionPreference='Stop'; " +
                "$f='C:\\ProgramData\\kztek-netcfg.ps1'; " +
                "[IO.File]::WriteAllBytes($f,[Convert]::FromBase64String('" + inner + "')); " +
                "$res = Invoke-CimMethod -ClassName Win32_Process -MethodName Create -Arguments @{ CommandLine = 'powershell.exe -NoProfile -ExecutionPolicy Bypass -File \"' + $f + '\"' }; " +
                "if ($res.ReturnValue -ne 0) { [Console]::Error.WriteLine('Win32_Process.Create loi ' + $res.ReturnValue); exit 1 }; Write-Output 'OK'";
        }

        /// <summary>Lệnh ngoài (EncodedCommand): ghi script vào ProgramData rồi chạy bằng WMI Win32_Process.Create để thoát khỏi phiên SSH.</summary>
        public static string BuildWindowsLaunchApplyCommand(int ifIndex, NetworkChangeRequest r)
            => RemoteAppInstallService.EncodePowerShell(BuildWindowsLaunchApplyScript(ifIndex, r));

        /// <summary>
        /// Gửi lệnh đổi IP rồi trả về ngay (SSH sẽ đứt khi IP đổi). Việc áp dụng/hoàn tác chạy nền trên máy đích.
        /// </summary>
        public Task LaunchApplyAsync(RemoteAppInstallOptions o, RemoteOsType os, NetworkAdapterInfo adapter,
            NetworkChangeRequest request, Action<string>? onLog = null, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                void Log(string m) => onLog?.Invoke(m);
                string? err = Validate(request);
                if (err != null) throw new ArgumentException(err);

                using var ssh = SshClientFactory.CreateSsh(o.Host, o.SshPort, o.Username, o.Password);
                ssh.Connect();

                if (os == RemoteOsType.Windows)
                {
                    if (!int.TryParse(adapter.Id, out int idx)) throw new InvalidOperationException("Không xác định được InterfaceIndex của card mạng.");
                    var (_, errText, exitStatus) = SshClientFactory.ExecuteWindowsPowerShell(
                        ssh, BuildWindowsLaunchApplyScript(idx, request), "netapply", TimeSpan.FromSeconds(30));
                    if (exitStatus != 0)
                        throw new InvalidOperationException("Không khởi chạy được tiến trình đổi IP trên Windows. " + errText.Trim());
                    Log("📤 Đã gửi lệnh đổi IP tới Windows (chạy nền, nhật ký: C:\\ProgramData\\kztek-netcfg.log).");
                }
                else
                {
                    if (!DeviceNameRegex.IsMatch(adapter.Name)) throw new InvalidOperationException("Tên card mạng không hợp lệ.");
                    if (string.IsNullOrWhiteSpace(adapter.Id)) throw new InvalidOperationException("Card mạng chưa có connection NetworkManager.");
                    string b64 = B64(BuildLinuxApplyScript(adapter.Id, request));
                    // Ghi script (không cần root), rồi chạy bằng root ở nền: sudo đọc mật khẩu từ stdin (đồng bộ) trước khi bash -c tách tiến trình.
                    using (var w = ssh.CreateCommand("echo " + b64 + " | base64 -d > /tmp/kz-netcfg.sh && chmod 700 /tmp/kz-netcfg.sh")) { w.Execute(); if ((w.ExitStatus ?? -1) != 0) throw new InvalidOperationException("Không ghi được script tạm trên máy đích."); }
                    int rc = RemoteAppInstallService.RunSudoCommand(ssh,
                        "sudo -S -p '' bash -c 'setsid nohup bash /tmp/kz-netcfg.sh >/dev/null 2>&1 </dev/null &'",
                        o.SudoPassword, null, silent: true);
                    if (rc != 0) throw new InvalidOperationException($"sudo thất bại (mã {rc}) — kiểm tra mật khẩu sudo.");
                    Log("📤 Đã gửi lệnh đổi IP tới Linux (chạy nền, nhật ký: /tmp/kz-netcfg.log).");
                }
                try { ssh.Disconnect(); } catch { /* SSH có thể đã đứt */ }
            }, ct);
        }

        /// <summary>Chờ cổng TCP mở (dùng kiểm tra SSH ở IP mới). Trả true nếu kết nối được trong thời hạn.</summary>
        public static async Task<bool> WaitForTcpAsync(string host, int port, TimeSpan timeout, CancellationToken ct = default)
        {
            var end = DateTime.UtcNow + timeout;
            while (DateTime.UtcNow < end && !ct.IsCancellationRequested)
            {
                try
                {
                    using var c = new TcpClient();
                    var t = c.ConnectAsync(host, port);
                    if (await Task.WhenAny(t, Task.Delay(2000, ct)) == t && c.Connected) return true;
                }
                catch { /* chưa lên */ }
                try { await Task.Delay(2000, ct); } catch (OperationCanceledException) { break; }
            }
            return false;
        }
    }
}
