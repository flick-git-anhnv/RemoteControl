namespace IPGS.RemoteControl.CcuClient;

/// <summary>
/// G052 — "Cài lại remote" trên Lubuntu headless làm cửa sổ remote đen tới khi reboot.
/// <para>
/// ZcuAgent bản cũ tự bật lại <c>pcmanfm-qt --desktop</c> + <c>lxqt-panel</c> (sửa LXQt kẹt 1024x768 khi headless) bằng
/// <c>nohup</c> → hai tiến trình này nằm trong cgroup của <c>ipgs-remote-agent.service</c>. Installer stop/restart agent
/// → systemd giết sạch cgroup → desktop + panel chết theo, lxqt-session không bật lại → chỉ còn nền đen.
/// Agent mới đã chạy chúng trong scope riêng; lớp này lo lượt cài lại ĐẦU TIÊN (agent cũ còn "giữ" desktop/panel):
/// ghi nhận trước khi stop agent, chạy xong thì bật lại đúng cái đã bị dừng theo. Cái vốn không chạy (VD Kiosk
/// đã tắt panel/desktop) thì không đụng tới.
/// </para>
/// </summary>
public static class LxqtShellRestorer
{
    public const string DesktopMarker = "LXQT_DESKTOP=1";
    public const string PanelMarker = "LXQT_PANEL=1";
    public const string RestoredMarker = "LXQT_RESTORED=1";

    // pcmanfm-qt chế độ desktop (không tính cửa sổ quản lý file). Lọc theo tên tiến trình rồi đọc /proc/<pid>/cmdline —
    // KHÔNG dùng "pgrep -f ...--desktop": dòng lệnh bash do SSH chạy chứa chính chuỗi đó → tự khớp, báo sai.
    private const string HasDesktopFunction =
        "has_desktop() { for p in $(pgrep -u \"$uid\" -x pcmanfm-qt 2>/dev/null); do " +
        "tr '\\0' ' ' < /proc/$p/cmdline 2>/dev/null | grep -q -- '--desktop' && return 0; done; return 1; }";

    /// <summary>Lệnh (chạy bằng user SSH, trước khi stop agent): in marker cho desktop/panel LXQt đang chạy.</summary>
    public static string BuildProbeCommand() =>
        "uid=$(id -u); " +
        HasDesktopFunction + "; " +
        $"has_desktop && echo {DesktopMarker}; " +
        $"pgrep -u \"$uid\" -x lxqt-panel >/dev/null 2>&1 && echo {PanelMarker}; " +
        "true";

    /// <summary>
    /// Lệnh bật lại desktop/panel đã chạy trước khi stop agent mà nay không còn. Trả về null nếu trước đó không có gì
    /// để giữ. Chạy trong scope systemd riêng (không có systemd-run thì nohup) để lần restart agent sau không giết nữa.
    /// </summary>
    public static string? BuildRestoreCommand(string username, string? probeOutputBeforeStop)
    {
        bool hadDesktop = LinuxVirtualDisplayCleaner.HasOutputMarker(probeOutputBeforeStop, DesktopMarker);
        bool hadPanel = LinuxVirtualDisplayCleaner.HasOutputMarker(probeOutputBeforeStop, PanelMarker);
        if (!hadDesktop && !hadPanel) return null;

        string safeUser = ShellQuote.ValidateUsername(username, nameof(username));
        var parts = new List<string>
        {
            LinuxVirtualDisplayCleaner.BuildX11EnvSnippet(safeUser),
            "export DISPLAY=\"$disp\" XDG_RUNTIME_DIR=\"/run/user/$uid\" XDG_CURRENT_DESKTOP=LXQt QT_QPA_PLATFORM=xcb",
            "[ -n \"$xauth\" ] && export XAUTHORITY=\"$xauth\"",
            "[ -S \"/run/user/$uid/bus\" ] && export DBUS_SESSION_BUS_ADDRESS=\"unix:path=/run/user/$uid/bus\"",
            "sysenv=$(systemctl --user show-environment 2>/dev/null || true)",
            "for k in XDG_CONFIG_DIRS XDG_DATA_DIRS XDG_MENU_PREFIX XDG_SESSION_DESKTOP XDG_CONFIG_HOME XDG_DATA_HOME QT_QPA_PLATFORMTHEME; do v=$(printf '%s\\n' \"$sysenv\" | sed -n \"s/^${k}=//p\" | head -n1); [ -n \"$v\" ] && export \"${k}=${v}\" || true; done",
            "export XDG_MENU_PREFIX=\"${XDG_MENU_PREFIX:-lxqt-}\"",
            "use_scope=0",
            "if command -v systemd-run >/dev/null 2>&1 && timeout 2 systemd-run --user --scope --quiet -- true >/dev/null 2>&1; then use_scope=1; fi",
            "launch_detached() { if [ \"$use_scope\" = \"1\" ]; then nohup systemd-run --user --scope --quiet -- \"$@\" >/dev/null 2>&1 </dev/null & else nohup \"$@\" >/dev/null 2>&1 </dev/null & fi; }",
            HasDesktopFunction,
        };
        if (hadDesktop)
            parts.Add($"has_desktop || {{ launch_detached pcmanfm-qt --desktop --profile=lxqt; echo {RestoredMarker}; }}");
        if (hadPanel)
            parts.Add($"pgrep -u \"$uid\" -x lxqt-panel >/dev/null 2>&1 || {{ launch_detached lxqt-panel; echo {RestoredMarker}; }}");
        parts.Add("true");
        return string.Join("; ", parts);
    }
}
