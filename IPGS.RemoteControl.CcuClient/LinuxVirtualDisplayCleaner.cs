using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Text.RegularExpressions;

namespace IPGS.RemoteControl.CcuClient;

/// <summary>Thông tin một connector DRM đọc từ <c>/sys/class/drm/card*-*</c>.</summary>
public sealed record DrmConnectorInfo(string CardConnector, string ConnectorName, bool IsConnected, int EdidBytes);

/// <summary>Thông tin một output đọc từ <c>xrandr --query</c>.</summary>
public sealed record XrandrOutputInfo(string Name, bool IsConnected, bool IsPrimary);

/// <summary>Kết quả phân tích kết nối màn hình thật/ảo trên máy Linux.</summary>
public sealed record VirtualDisplayAnalysis(
    bool ShouldDisable,
    string Reason,
    IReadOnlyList<string> VirtualDrmConnectors,
    IReadOnlyList<string> VirtualXrandrOutputs,
    string? PrimaryExternalXrandrOutput,
    IReadOnlyList<string> ExternalDrmWithEdid)
{
    /// <summary>
    /// Constructor 5 tham số giữ tương thích ngược cho các caller/test cũ không truyền <see cref="ExternalDrmWithEdid"/>.
    /// </summary>
    public VirtualDisplayAnalysis(
        bool ShouldDisable,
        string Reason,
        IReadOnlyList<string> VirtualDrmConnectors,
        IReadOnlyList<string> VirtualXrandrOutputs,
        string? PrimaryExternalXrandrOutput)
        : this(
            ShouldDisable,
            Reason,
            VirtualDrmConnectors,
            VirtualXrandrOutputs,
            PrimaryExternalXrandrOutput,
            Array.Empty<string>())
    {
    }
}

/// <summary>
/// Tự động kiểm tra kết nối màn hình thật/ảo và tắt màn hình ảo (<c>eDP-*</c>, <c>LVDS-*</c>, <c>Virtual-*</c>)
/// trên Ubuntu/Lubuntu trong lúc cài đặt Remote Agent (G019).
/// <para>
/// Quy tắc an toàn: CHỈ tắt màn hình ảo khi đồng thời phát hiện có ít nhất 1 màn hình ngoài
/// (<c>HDMI-*</c>, <c>DP-*</c>, <c>VGA-*</c>, <c>DVI-*</c>) đang ở trạng thái <c>connected</c>,
/// tránh làm đen màn hình chính trên laptop/All-in-One hoặc máy headless.
/// </para>
/// </summary>
public static class LinuxVirtualDisplayCleaner
{
    private static readonly Regex SafeConnectorRegex = new(@"^[A-Za-z0-9\-_]+$", RegexOptions.Compiled);

    private static readonly string[] VirtualPrefixes = ["eDP-", "LVDS-", "Virtual-"];
    private static readonly string[] ExternalPrefixes = ["HDMI-", "DP-", "VGA-", "DVI-"];

    /// <summary>
    /// Tạo đoạn bash dùng chung dò <c>uid</c>, <c>XAUTHORITY</c> (hỗ trợ GDM/LightDM/SDDM) và <c>DISPLAY</c>.
    /// </summary>
    internal static string BuildX11EnvSnippet(string safeUser)
    {
        string quotedUser = ShellQuote.Quote(safeUser);
        return string.Join("; ",
            $"uid=$(id -u {quotedUser} 2>/dev/null || echo 1000)",
            "sysenv=$(XDG_RUNTIME_DIR=\"/run/user/$uid\" systemctl --user show-environment 2>/dev/null || true)",
            "xauth=$(printf '%s\\n' \"$sysenv\" | sed -n 's/^XAUTHORITY=//p' | head -n1)",
            $"[ -n \"$xauth\" ] && [ -r \"$xauth\" ] || xauth=$(ls /home/{safeUser}/.Xauthority /run/user/$uid/gdm/Xauthority /run/user/$uid/xauth_* /tmp/xauth_* 2>/dev/null | head -n1)",
            "[ -n \"$xauth\" ] && [ -r \"$xauth\" ] || xauth=$(ps -eo comm,args 2>/dev/null | awk '$1 ~ /^Xorg/ { for (i=2; i<=NF; i++) if ($i==\"-auth\" && i<NF) { print $(i+1); exit } }')",
            "disp=$(printf '%s\\n' \"$sysenv\" | sed -n 's/^DISPLAY=//p' | head -n1)",
            "[ -n \"$disp\" ] || disp=\":0\"");
    }

    /// <summary>
    /// Tạo lệnh bash probe trạng thái DRM (<c>/sys/class/drm</c>) và <c>xrandr --query</c> qua SSH.
    /// </summary>
    public static string BuildDisplayProbeCommand(string username)
    {
        string safeUser = ShellQuote.ValidateUsername(username, nameof(username));
        return string.Join("; ",
            "for p in /sys/class/drm/card*-*; do " +
            "[ -e \"$p/status\" ] || continue; " +
            "bn=$(basename \"$p\"); " +
            "st=$(cat \"$p/status\" 2>/dev/null || echo unknown); " +
            "ed=$(wc -c < \"$p/edid\" 2>/dev/null || echo 0); " +
            "echo \"DRM:$bn:$st:$ed\"; " +
            "done",
            BuildX11EnvSnippet(safeUser),
            "DISPLAY=\"$disp\" XAUTHORITY=\"$xauth\" xrandr --query 2>/dev/null | awk '/ (connected|disconnected)/{prim=($0 ~ / primary /)?1:0; print \"XRANDR:\" $1 \":\" $2 \":\" prim}'"
        );
    }

    /// <summary>
    /// Quy đổi tên connector DRM (<c>/sys/class/drm</c>) sang tên output tương ứng của Xorg/xrandr
    /// khi <c>xrandr --query</c> không chạy được (VD: <c>HDMI-A-1</c> → <c>HDMI-1</c>).
    /// </summary>
    public static string MapDrmToXrandrName(string drmConnectorName)
    {
        if (string.IsNullOrWhiteSpace(drmConnectorName))
            return drmConnectorName;

        if (drmConnectorName.StartsWith("HDMI-A-", StringComparison.OrdinalIgnoreCase))
            return "HDMI-" + drmConnectorName["HDMI-A-".Length..];

        return drmConnectorName;
    }

    /// <summary>
    /// Phân tích output của <see cref="BuildDisplayProbeCommand"/> để quyết định có tắt màn hình ảo hay không.
    /// </summary>
    public static VirtualDisplayAnalysis AnalyzeDisplayProbe(string? probeOutput)
    {
        var drmList = new List<DrmConnectorInfo>();
        var xrandrList = new List<XrandrOutputInfo>();

        foreach (string raw in (probeOutput ?? string.Empty).Split('\n'))
        {
            string line = raw.Trim();
            if (line.StartsWith("DRM:", StringComparison.Ordinal))
            {
                string[] parts = line.Split(':');
                if (parts.Length >= 4)
                {
                    string cardConn = parts[1].Trim();
                    string connName = StripCardPrefix(cardConn);
                    if (!SafeConnectorRegex.IsMatch(connName)) continue;

                    bool connected = string.Equals(parts[2].Trim(), "connected", StringComparison.OrdinalIgnoreCase);
                    int.TryParse(parts[3].Trim(), out int edidBytes);
                    drmList.Add(new DrmConnectorInfo(cardConn, connName, connected, edidBytes));
                }
            }
            else if (line.StartsWith("XRANDR:", StringComparison.Ordinal))
            {
                string[] parts = line.Split(':');
                if (parts.Length >= 4)
                {
                    string name = parts[1].Trim();
                    if (!SafeConnectorRegex.IsMatch(name)) continue;

                    bool connected = string.Equals(parts[2].Trim(), "connected", StringComparison.OrdinalIgnoreCase);
                    bool primary = parts[3].Trim() == "1";
                    xrandrList.Add(new XrandrOutputInfo(name, connected, primary));
                }
            }
        }

        var virtualDrm = drmList
            .Where(d => d.IsConnected && IsVirtualName(d.ConnectorName))
            .Select(d => d.ConnectorName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var virtualXrandr = xrandrList
            .Where(x => x.IsConnected && IsVirtualName(x.Name))
            .Select(x => x.Name)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var externalDrmConnected = drmList
            .Where(d => d.IsConnected && IsExternalName(d.ConnectorName))
            .ToList();

        var externalDrmWithEdid = externalDrmConnected
            .Where(d => d.EdidBytes > 0)
            .Select(d => d.ConnectorName)
            .Distinct(StringComparer.OrdinalIgnoreCase)
            .ToList();

        var externalXrandrConnected = xrandrList
            .Where(x => x.IsConnected && IsExternalName(x.Name))
            .ToList();

        string? primaryExternal = externalXrandrConnected.FirstOrDefault(x => x.IsPrimary)?.Name
                                  ?? externalXrandrConnected.FirstOrDefault()?.Name
                                  ?? (externalDrmConnected.Count > 0
                                      ? MapDrmToXrandrName(externalDrmConnected[0].ConnectorName)
                                      : null);

        if (virtualDrm.Count == 0 && virtualXrandr.Count == 0)
        {
            return new VirtualDisplayAnalysis(
                false,
                "Không phát hiện màn hình ảo (eDP/LVDS/Virtual) đang ở trạng thái connected.",
                Array.Empty<string>(),
                Array.Empty<string>(),
                primaryExternal,
                externalDrmWithEdid);
        }

        bool hasExternal = externalDrmConnected.Count > 0 || externalXrandrConnected.Count > 0;
        if (!hasExternal)
        {
            string found = string.Join(", ", virtualDrm.Concat(virtualXrandr).Distinct(StringComparer.OrdinalIgnoreCase));
            return new VirtualDisplayAnalysis(
                false,
                $"Phát hiện [{found}] đang connected nhưng KHÔNG có màn hình ngoài (HDMI/DP/VGA) — giữ nguyên để tránh làm đen màn hình chính hoặc headless.",
                virtualDrm,
                virtualXrandr,
                null,
                externalDrmWithEdid);
        }

        // Nếu chỉ có DRM hoặc chỉ có Xrandr báo, đồng bộ fallback tên cho cả hai tầng.
        if (virtualXrandr.Count == 0 && virtualDrm.Count > 0)
            virtualXrandr = virtualDrm.Select(MapDrmToXrandrName).ToList();
        if (virtualDrm.Count == 0 && virtualXrandr.Count > 0)
            virtualDrm = virtualXrandr.ToList();

        string virtualSummary = string.Join(", ", virtualXrandr);
        return new VirtualDisplayAnalysis(
            true,
            $"Phát hiện màn hình ngoài [{primaryExternal}] đang kết nối cùng màn hình ảo [{virtualSummary}] → đủ điều kiện tắt màn hình ảo.",
            virtualDrm,
            virtualXrandr,
            primaryExternal,
            externalDrmWithEdid);
    }

    /// <summary>
    /// Tạo lệnh tắt nóng ngay lập tức qua <c>xrandr</c> (không cần reboot, chạy dưới user đang login X11).
    /// Không nuốt lỗi ở các lệnh <c>--off</c> để caller biết chính xác tắt nóng thành công hay thất bại.
    /// </summary>
    public static string? BuildRuntimeDisableCommand(VirtualDisplayAnalysis analysis, string username)
    {
        if (!analysis.ShouldDisable || analysis.VirtualXrandrOutputs.Count == 0)
            return null;

        string safeUser = ShellQuote.ValidateUsername(username, nameof(username));
        var sb = new StringBuilder();
        sb.Append(BuildX11EnvSnippet(safeUser));
        sb.Append("; rc=0; ");

        if (!string.IsNullOrEmpty(analysis.PrimaryExternalXrandrOutput))
        {
            string ext = ValidateConnector(MapDrmToXrandrName(analysis.PrimaryExternalXrandrOutput));
            sb.Append($"DISPLAY=\"$disp\" XAUTHORITY=\"$xauth\" xrandr --output {ext} --primary --auto || true; ");
        }

        foreach (string v in analysis.VirtualXrandrOutputs)
        {
            string virt = ValidateConnector(MapDrmToXrandrName(v));
            sb.Append($"DISPLAY=\"$disp\" XAUTHORITY=\"$xauth\" xrandr --output {virt} --off || rc=$?; ");
        }

        sb.Append("exit $rc");
        return sb.ToString();
    }

    /// <summary>
    /// Tạo nội dung file <c>/etc/X11/xorg.conf.d/10-monitor-ignore-virtual.conf</c>.
    /// </summary>
    public static string BuildXorgIgnoreConfig(VirtualDisplayAnalysis analysis)
    {
        var sb = new StringBuilder();
        sb.AppendLine("# Tự động tạo bởi IPGS Remote Control Installer (G019)");
        foreach (string v in analysis.VirtualXrandrOutputs)
        {
            string virt = ValidateConnector(MapDrmToXrandrName(v));
            sb.AppendLine("Section \"Monitor\"");
            sb.AppendLine($"    Identifier \"{virt}\"");
            sb.AppendLine("    Option \"Ignore\" \"true\"");
            sb.AppendLine("EndSection");
            sb.AppendLine();
        }

        if (!string.IsNullOrEmpty(analysis.PrimaryExternalXrandrOutput))
        {
            string ext = ValidateConnector(MapDrmToXrandrName(analysis.PrimaryExternalXrandrOutput));
            sb.AppendLine("Section \"Monitor\"");
            sb.AppendLine($"    Identifier \"{ext}\"");
            sb.AppendLine("    Option \"Primary\" \"true\"");
            sb.AppendLine("EndSection");
        }

        return sb.ToString().Replace("\r\n", "\n");
    }

    /// <summary>
    /// Tạo lệnh sudo idempotent để:
    /// <list type="bullet">
    ///   <item>Nếu <see cref="VirtualDisplayAnalysis.ShouldDisable"/>: khóa màn hình ảo qua Xorg (<c>10-monitor-ignore-virtual.conf</c>) và GRUB (<c>video=&lt;virt&gt;:d</c>).</item>
    ///   <item>Nếu <paramref name="targetOs"/> là <see cref="KioskTargetOs.UbuntuGnome"/>: thêm <c>video=&lt;ext_drm&gt;:e</c> cho các cổng ngoài có EDID thật và đặt <c>WaylandEnable=false</c> trong <c>/etc/gdm3/custom.conf</c>.</item>
    ///   <item>Nếu <paramref name="targetOs"/> là <see cref="KioskTargetOs.Lubuntu"/>: tuyệt đối không thêm <c>video=&lt;ext_drm&gt;:e</c>.</item>
    /// </list>
    /// Cuối script in <c>HAS_GRUB_FORCE_ENABLE=1|0</c> và <c>NEEDS_REBOOT=1|0</c>.
    /// </summary>
    public static string? BuildPersistentDisableSudoScript(VirtualDisplayAnalysis analysis, KioskTargetOs targetOs)
    {
        bool hasVirtualToDisable = analysis.ShouldDisable
            && (analysis.VirtualDrmConnectors.Count > 0 || analysis.VirtualXrandrOutputs.Count > 0);

        if (!hasVirtualToDisable && targetOs != KioskTargetOs.UbuntuGnome)
            return null;

        var grubVideoParams = new List<string>();
        if (hasVirtualToDisable)
        {
            foreach (string c in analysis.VirtualDrmConnectors)
                grubVideoParams.Add($"video={ValidateConnector(c)}:d");
        }

        if (targetOs == KioskTargetOs.UbuntuGnome && analysis.ExternalDrmWithEdid is { Count: > 0 })
        {
            foreach (string extDrm in analysis.ExternalDrmWithEdid)
                grubVideoParams.Add($"video={ValidateConnector(extDrm)}:e");
        }

        grubVideoParams = grubVideoParams.Distinct(StringComparer.OrdinalIgnoreCase).ToList();

        var sb = new StringBuilder();
        sb.AppendLine("set -e");
        sb.AppendLine("changed=0");
        sb.AppendLine("grub_changed=0");

        // 1. Xorg Ignore config (chỉ khi cần khóa màn hình ảo, và chỉ đặt changed=1 khi nội dung thay đổi)
        if (hasVirtualToDisable)
        {
            string xorgConf = BuildXorgIgnoreConfig(analysis);
            string xorgBase64 = Convert.ToBase64String(Encoding.UTF8.GetBytes(xorgConf));
            sb.AppendLine("mkdir -p /etc/X11/xorg.conf.d");
            sb.AppendLine("tmp_xorg=$(mktemp)");
            sb.AppendLine($"echo '{xorgBase64}' | base64 -d > \"$tmp_xorg\"");
            sb.AppendLine("if [ ! -f /etc/X11/xorg.conf.d/10-monitor-ignore-virtual.conf ] || ! cmp -s \"$tmp_xorg\" /etc/X11/xorg.conf.d/10-monitor-ignore-virtual.conf; then");
            sb.AppendLine("  mv -f \"$tmp_xorg\" /etc/X11/xorg.conf.d/10-monitor-ignore-virtual.conf");
            sb.AppendLine("  chmod 644 /etc/X11/xorg.conf.d/10-monitor-ignore-virtual.conf");
            sb.AppendLine("  changed=1");
            sb.AppendLine("else");
            sb.AppendLine("  rm -f \"$tmp_xorg\"");
            sb.AppendLine("fi");
        }

        // 2. Kernel GRUB params (idempotent — không trùng, không xóa tham số cũ)
        if (grubVideoParams.Count > 0)
        {
            sb.AppendLine("if [ -f /etc/default/grub ] && grep -qE '^GRUB_CMDLINE_LINUX_DEFAULT=' /etc/default/grub; then");
            foreach (string vp in grubVideoParams)
            {
                sb.AppendLine($"  if ! grep -E '^GRUB_CMDLINE_LINUX_DEFAULT=' /etc/default/grub | grep -qE '(^|[[:space:]\"]){Regex.Escape(vp)}([[:space:]\"]|$)'; then");
                sb.AppendLine($"    sed -i 's/^GRUB_CMDLINE_LINUX_DEFAULT=\"\\(.*\\)\"/GRUB_CMDLINE_LINUX_DEFAULT=\"\\1 {vp}\"/' /etc/default/grub");
                sb.AppendLine("    sed -i 's/^GRUB_CMDLINE_LINUX_DEFAULT=\" /GRUB_CMDLINE_LINUX_DEFAULT=\"/' /etc/default/grub");
                sb.AppendLine("    grub_changed=1");
                sb.AppendLine("    changed=1");
                sb.AppendLine("  fi");
            }
            sb.AppendLine("  if [ \"$grub_changed\" = \"1\" ] && command -v update-grub >/dev/null 2>&1; then");
            sb.AppendLine("    update-grub >/dev/null");
            sb.AppendLine("  fi");
            sb.AppendLine("fi");
        }

        // 3. Ubuntu GNOME: đảm bảo GDM3 dùng Xorg (WaylandEnable=false) nếu chưa cấu hình
        if (targetOs == KioskTargetOs.UbuntuGnome)
        {
            sb.AppendLine("if [ -f /etc/gdm3/custom.conf ]; then");
            sb.AppendLine("  if ! grep -qE '^WaylandEnable=false([[:space:]]|$)' /etc/gdm3/custom.conf; then");
            sb.AppendLine("    if grep -qE '^#?WaylandEnable=' /etc/gdm3/custom.conf; then");
            sb.AppendLine("      sed -i 's/^#\\?WaylandEnable=.*/WaylandEnable=false/' /etc/gdm3/custom.conf");
            sb.AppendLine("    elif grep -qE '^\\[daemon\\]' /etc/gdm3/custom.conf; then");
            sb.AppendLine("      sed -i '/^\\[daemon\\]/a WaylandEnable=false' /etc/gdm3/custom.conf");
            sb.AppendLine("    else");
            sb.AppendLine("      printf '\\n[daemon]\\nWaylandEnable=false\\n' >> /etc/gdm3/custom.conf");
            sb.AppendLine("    fi");
            sb.AppendLine("    changed=1");
            sb.AppendLine("  fi");
            sb.AppendLine("fi");
        }

        sb.AppendLine("has_force_enable=0");
        sb.AppendLine("if [ -f /etc/default/grub ] && grep -E '^GRUB_CMDLINE_LINUX_DEFAULT=' /etc/default/grub | grep -qE 'video=[^[:space:]\"]+:e([[:space:]\"]|$)'; then");
        sb.AppendLine("  has_force_enable=1");
        sb.AppendLine("fi");
        sb.AppendLine("echo \"HAS_GRUB_FORCE_ENABLE=$has_force_enable\"");
        sb.AppendLine("echo \"NEEDS_REBOOT=$changed\"");

        return sb.ToString().Replace("\r\n", "\n");
    }

    /// <summary>Kiểm tra output script persistent có chứa marker dòng khớp chính xác (VD: <c>NEEDS_REBOOT=1</c>).</summary>
    public static bool HasOutputMarker(string? scriptOutput, string marker)
    {
        if (string.IsNullOrWhiteSpace(scriptOutput) || string.IsNullOrWhiteSpace(marker))
            return false;

        foreach (string line in scriptOutput.Split('\n'))
        {
            if (string.Equals(line.Trim(), marker, StringComparison.Ordinal))
                return true;
        }
        return false;
    }

    internal static string StripCardPrefix(string cardConnector)
    {
        int dash = cardConnector.IndexOf('-');
        if (dash > 0 && cardConnector.StartsWith("card", StringComparison.OrdinalIgnoreCase))
            return cardConnector[(dash + 1)..];
        return cardConnector;
    }

    private static bool IsVirtualName(string name)
        => VirtualPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    private static bool IsExternalName(string name)
        => ExternalPrefixes.Any(p => name.StartsWith(p, StringComparison.OrdinalIgnoreCase));

    private static string ValidateConnector(string name)
    {
        if (string.IsNullOrWhiteSpace(name) || !SafeConnectorRegex.IsMatch(name))
            throw new ArgumentException($"Tên connector không hợp lệ: '{name}'", nameof(name));
        return name;
    }
}
