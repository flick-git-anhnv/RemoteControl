using System;
using System.Collections.Generic;
using System.Text;
using System.Threading;
using System.Threading.Tasks;
using Renci.SshNet;

namespace IPGS.RemoteControl.CcuClient
{
    /// <summary>Hệ điều hành / môi trường desktop của máy đích, đủ để chọn bộ kịch bản kiosk.</summary>
    public enum KioskTargetOs
    {
        /// <summary>Không đủ bằng chứng chắc chắn — để người dùng chọn tay.</summary>
        Unknown,
        /// <summary>Ubuntu Desktop (GNOME Shell) → scripts/linux-kiosk.</summary>
        UbuntuGnome,
        /// <summary>Lubuntu (LXQt/Openbox) → scripts/lubuntu-kiosk.</summary>
        Lubuntu,
        /// <summary>Windows (OpenSSH for Windows).</summary>
        Windows,
    }

    public sealed record KioskTargetInfo(KioskTargetOs Os, string Detail);

    /// <summary>
    /// Tự nhận diện máy đích để cửa sổ Deploy Kiosk không bắt chọn tay.
    /// Quy tắc (chỉ kết luận khi chắc chắn, còn lại trả <see cref="KioskTargetOs.Unknown"/>):
    ///  1. Windows: dùng lại <see cref="RemoteOsDetector"/> (SSH banner "OpenSSH_for_Windows").
    ///  2. Linux: tiến trình đang chạy quyết định trước (gnome-shell / lxqt-session);
    ///     nếu chưa ai đăng nhập (không có tiến trình nào) thì xét gói đã cài;
    ///     cả hai cùng có hoặc cùng không → Unknown.
    /// /etc/os-release KHÔNG dùng để phân biệt: Ubuntu và Lubuntu đều ghi ID=ubuntu.
    /// </summary>
    public static class KioskTargetDetector
    {
        // Chỉ in key=value để Parse không phụ thuộc thứ tự/ngôn ngữ.
        // dpkg-query + 'install ok installed' (dpkg -s trả 0 cả khi gói chỉ còn file cấu hình).
        internal const string LinuxProbeCommand =
            "echo \"uname=$(uname -s 2>/dev/null)\"; " +
            "echo \"gnome_run=$(pgrep -x gnome-shell >/dev/null 2>&1 && echo 1 || echo 0)\"; " +
            "echo \"lxqt_run=$(pgrep -x lxqt-session >/dev/null 2>&1 && echo 1 || echo 0)\"; " +
            "echo \"gnome_pkg=$(dpkg-query -W -f='${Status}' gnome-shell 2>/dev/null | grep -q 'install ok installed' && echo 1 || echo 0)\"; " +
            "echo \"lxqt_pkg=$(dpkg-query -W -f='${Status}' lxqt-session 2>/dev/null | grep -q 'install ok installed' && echo 1 || echo 0)\"; " +
            "echo \"pretty=$(. /etc/os-release 2>/dev/null; echo \"$PRETTY_NAME\")\"";

        /// <summary>Phân tích output của <see cref="LinuxProbeCommand"/> (thuần, test được không cần SSH).</summary>
        public static KioskTargetInfo ParseLinuxProbe(string? output)
        {
            var kv = new Dictionary<string, string>(StringComparer.OrdinalIgnoreCase);
            foreach (string raw in (output ?? string.Empty).Split('\n'))
            {
                string line = raw.Trim();
                int eq = line.IndexOf('=');
                if (eq > 0) kv[line[..eq]] = line[(eq + 1)..].Trim();
            }

            string Get(string k) => kv.TryGetValue(k, out var v) ? v : string.Empty;
            bool Is1(string k) => Get(k) == "1";

            if (!string.Equals(Get("uname"), "Linux", StringComparison.OrdinalIgnoreCase))
                return new KioskTargetInfo(KioskTargetOs.Unknown, "Không xác định được hệ điều hành máy đích.");

            string pretty = Get("pretty");
            string name = string.IsNullOrEmpty(pretty) ? "Linux" : pretty;
            bool gRun = Is1("gnome_run"), lRun = Is1("lxqt_run");
            bool gPkg = Is1("gnome_pkg"), lPkg = Is1("lxqt_pkg");

            if (gRun && !lRun)
                return new KioskTargetInfo(KioskTargetOs.UbuntuGnome, $"{name} — đang chạy GNOME Shell");
            if (lRun && !gRun)
                return new KioskTargetInfo(KioskTargetOs.Lubuntu, $"{name} — đang chạy LXQt");

            if (!gRun && !lRun)
            {
                if (gPkg && !lPkg)
                    return new KioskTargetInfo(KioskTargetOs.UbuntuGnome, $"{name} — đã cài GNOME Shell (chưa có phiên đăng nhập)");
                if (lPkg && !gPkg)
                    return new KioskTargetInfo(KioskTargetOs.Lubuntu, $"{name} — đã cài LXQt (chưa có phiên đăng nhập)");
            }

            return new KioskTargetInfo(KioskTargetOs.Unknown,
                $"{name} — không phân biệt được GNOME hay LXQt (cả hai/không cái nào có).");
        }

        /// <summary>Kết nối SSH, dò và đóng kết nối. Ném exception nếu không kết nối được.</summary>
        public static Task<KioskTargetInfo> DetectAsync(
            string host, int port, string username, string password, CancellationToken ct = default)
        {
            return Task.Run(() =>
            {
                using var ssh = SshClientFactory.CreateSsh(host, port, username, password);
                ssh.Connect();
                if (!ssh.IsConnected)
                    throw new Exception("Không thể kết nối SSH để nhận diện hệ điều hành.");

                try
                {
                    if (RemoteOsDetector.DetectRemoteOs(ssh) == RemoteOsType.Windows)
                        return new KioskTargetInfo(KioskTargetOs.Windows, "Windows (OpenSSH for Windows)");

                    using var cmd = ssh.CreateCommand(LinuxProbeCommand, Encoding.UTF8);
                    cmd.CommandTimeout = TimeSpan.FromSeconds(15);
                    cmd.Execute();
                    return ParseLinuxProbe(cmd.Result);
                }
                finally
                {
                    ssh.Disconnect();
                }
            }, ct);
        }
    }
}
