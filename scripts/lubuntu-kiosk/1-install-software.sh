#!/bin/bash
# 1-install-software.sh (Lubuntu/LXQt) — Cài phần mềm/tinh chỉnh cần thiết + áp dụng
# lựa chọn ẩn/hiện UI cho kiosk iPGS trên Lubuntu (LXQt + Openbox), KHÔNG phải GNOME.
#
# ĐÂY LÀ BẢN SONG SONG của scripts/linux-kiosk/1-install-software.sh (bản gốc chỉ chạy
# đúng trên Ubuntu Desktop/GNOME Shell). LXQt KHÔNG có gnome-shell/gnome-extensions/
# gsettings schema của GNOME nên toàn bộ cơ chế "Just Perfection"/"Block Caribou" không
# áp dụng được — phải thay bằng cơ chế riêng của LXQt/Openbox bên dưới.
#
# CHƯA TEST TRÊN MÁY LUBUNTU THẬT (khác các script scripts/linux-kiosk/ đã verify nhiều
# lần trên ZCU thật) — trước khi dùng cho sản xuất, PHẢI chạy thử trên 1 máy Lubuntu
# thật rồi cập nhật lesson theo đúng quy trình (C:\Users\nguye\.claude\lessons\).
#
# Khác biệt quan trọng so với GNOME:
#   - Panel LXQt (lxqt-panel) ẩn/hiện bằng cách bật/tắt AUTOSTART của chính panel,
#     KHÔNG có khái niệm "extension ẩn panel" như GNOME. Ẩn hẳn panel = kill + không
#     autostart lxqt-panel nữa (khác với chỉ ẩn 1 phần top bar như Just Perfection).
#   - Desktop icons do pcmanfm-qt (--desktop) vẽ, tắt bằng cách gỡ autostart của nó
#     (không cần "trusted" flag như Nautilus/GNOME Files).
#   - LXQt mặc định KHÔNG có bàn phím ảo tự bật theo cảm ứng như GNOME Shell 42 (đây là
#     hành vi hard-code riêng của GNOME Shell, không tồn tại ở Openbox/LXQt) — nên KHÔNG
#     cần bước "chặn bàn phím ảo hệ thống" như bản GNOME. Nếu máy có cài sẵn "onboard"/
#     "florence" (virtual keyboard rời) và bị tự bật, xử lý riêng bằng cách gỡ autostart
#     của gói đó — không có ở đây vì Lubuntu mặc định không cài các gói này.
#
# Chạy (mặc định ẩn tất cả, không cần đối số):
#   bash scripts/lubuntu-kiosk/1-install-software.sh
#
# Chạy có chọn lọc từng mục (mỗi tham số 1=ẩn/bật, 0=hiện lại/bỏ qua, mặc định 1):
#   bash scripts/lubuntu-kiosk/1-install-software.sh <hide_panel> <hide_desktop_icons> <install_unclutter>
# Ví dụ: ẩn panel, HIỆN LẠI desktop icons, cài unclutter:
#   bash scripts/lubuntu-kiosk/1-install-software.sh 1 0 1

set -e

HIDE_PANEL="${1:-1}"
HIDE_DESKTOP_ICONS="${2:-1}"
INSTALL_UNCLUTTER="${3:-1}"

echo "=== [1] Cài phần mềm cho Kiosk iPGS — Lubuntu (LXQt/Openbox) ==="
echo "  Home hiện tại: $HOME"
echo "  Ẩn Panel=$HIDE_PANEL  ẨnDesktopIcons=$HIDE_DESKTOP_ICONS  Unclutter=$INSTALL_UNCLUTTER"
echo ""

if [ "$EUID" -eq 0 ]; then
    echo "LỖI: đừng chạy script bằng 'sudo bash ...' hay user root." >&2
    echo "     Chạy trực tiếp: bash scripts/lubuntu-kiosk/1-install-software.sh" >&2
    exit 1
fi

# Helper sudo cho SSH session không có TTY.
_sudo() {
    if [ -n "${KIOSK_SUDO_PASS:-}" ]; then
        echo "$KIOSK_SUDO_PASS" | sudo -S "$@" 2>/dev/null
    else
        sudo "$@"
    fi
}

# F17-tương-đương: cài OFFLINE bằng dpkg -i từ $KIOSK_DEB_OFFLINE_DIR nếu có (giữ đúng
# cơ chế nhúng .deb như bản Ubuntu/GNOME), fallback apt install khi không có.
_install_deb_offline_or_apt() {
    local pkg="$1"; shift
    local deb_glob="${KIOSK_DEB_OFFLINE_DIR:-}/${pkg}_amd64.deb"
    if [ -n "${KIOSK_DEB_OFFLINE_DIR:-}" ] && ls $deb_glob >/dev/null 2>&1; then
        local all_debs=("$deb_glob")
        local dep
        for dep in "$@"; do
            local dep_glob="${KIOSK_DEB_OFFLINE_DIR}/${dep}_amd64.deb"
            ls $dep_glob >/dev/null 2>&1 && all_debs+=("$dep_glob")
        done
        _sudo dpkg -i "${all_debs[@]}"
        if ! dpkg -s "$pkg" 2>/dev/null | grep -q "^Status: install ok installed"; then
            echo "  ⚠️ $pkg chưa cấu hình xong sau dpkg -i offline (lệch version dependency?) — thử sửa qua apt (cần mạng)..."
            _sudo apt-get install -f -y 2>&1 || echo "  ⚠️ Không sửa được offline — $pkg có thể chưa hoạt động đúng, cần kiểm tra tay."
        fi
    else
        _sudo apt install -y "$pkg"
    fi
}

echo "=== [1/3] Cài công cụ cần thiết (curl, unzip) ==="
if ! command -v curl >/dev/null 2>&1; then
    _install_deb_offline_or_apt curl libcurl4
else
    echo "  → curl đã có, bỏ qua."
fi
if ! command -v unzip >/dev/null 2>&1; then
    _install_deb_offline_or_apt unzip
else
    echo "  → unzip đã có, bỏ qua."
fi

# ─────────────────────────────────────────────────────────────
# [2/3] Ẩn/hiện Panel LXQt + Desktop Icons (pcmanfm-qt --desktop).
#
# LXQt KHÔNG có schema gsettings/dconf như GNOME — cấu hình autostart panel/desktop
# nằm trong file .desktop chuẩn XDG tại /etc/xdg/autostart (mặc định hệ thống) và
# $HOME/.config/autostart (override theo user, KHÔNG cần sudo, đúng scope "user hiện
# tại" như bản GNOME). Ghi "Hidden=true" đè lên bản hệ thống để tắt autostart, xoá file
# override để trả lại mặc định.
mkdir -p "$HOME/.config/autostart"

_override_autostart() {
    local desktop_id="$1"   # tên file .desktop, VD lxqt-panel.desktop
    local hide="$2"         # 1 = ẩn (Hidden=true), 0 = trả lại mặc định (xoá override)
    local override="$HOME/.config/autostart/$desktop_id"
    if [ "$hide" = "1" ]; then
        cat > "$override" <<EOF
[Desktop Entry]
Hidden=true
EOF
        echo "  → Đã ẩn autostart '$desktop_id' (override: $override)."
    else
        rm -f "$override"
        echo "  → Đã bỏ override autostart '$desktop_id' (trả lại mặc định hệ thống)."
    fi
}

echo "=== [2/3] Ẩn/hiện Panel LXQt + Desktop Icons ==="
# Panel LXQt: file autostart hệ thống thường là lxqt-panel.desktop (kiểm tra cả 2 tên
# phổ biến tuỳ bản đóng gói distro).
if [ "${SKIP_PANEL:-0}" != "1" ]; then
    for _panel_id in lxqt-panel.desktop lxqtpanel.desktop; do
        if [ -f "/etc/xdg/autostart/$_panel_id" ]; then
            _override_autostart "$_panel_id" "$HIDE_PANEL"
        fi
    done
fi

# Desktop icons LXQt do pcmanfm-qt vẽ qua module "desktop", autostart bằng file
# lxqt-desktop.desktop (Exec=pcmanfm-qt --desktop --profile=lxqt — xác nhận thật trên
# Lubuntu 22.04/lxqt-session, KHÔNG phải "pcmanfm-qt-desktop-pref.desktop" như đoán ban
# đầu). Không cần "gio set trusted" như GNOME Files — pcmanfm-qt chạy icon .desktop
# trên Desktop được ngay sau khi chmod +x.
if [ "${SKIP_DESKTOP_ICONS:-0}" != "1" ]; then
    for _pcmanfm_id in lxqt-desktop.desktop pcmanfm-qt-desktop-pref.desktop; do
        if [ -f "/etc/xdg/autostart/$_pcmanfm_id" ]; then
            _override_autostart "$_pcmanfm_id" "$HIDE_DESKTOP_ICONS"
        fi
    done
fi

# Áp dụng ẩn/hiện panel + desktop icons NGAY LẬP TỨC nếu phiên X11/LXQt của user đang chạy.
_uid="$(id -u)"
_x11_env_init() {
    export XDG_RUNTIME_DIR="${XDG_RUNTIME_DIR:-/run/user/$_uid}"
    local sysenv
    sysenv="$(systemctl --user show-environment 2>/dev/null || true)"
    _import_sysenv() {
        local key="$1" val
        val="$(printf '%s\n' "$sysenv" | sed -n "s/^${key}=//p" | head -n1)"
        [ -n "$val" ] && export "${key}=${val}" || true
    }
    _import_sysenv XDG_CONFIG_DIRS
    _import_sysenv XDG_DATA_DIRS
    _import_sysenv XDG_MENU_PREFIX
    _import_sysenv XDG_SESSION_DESKTOP
    _import_sysenv XDG_CONFIG_HOME
    _import_sysenv XDG_DATA_HOME
    _import_sysenv QT_QPA_PLATFORMTHEME
    export XDG_MENU_PREFIX="${XDG_MENU_PREFIX:-lxqt-}"
    if [ -z "${DISPLAY:-}" ]; then
        DISPLAY="$(printf '%s\n' "$sysenv" | sed -n 's/^DISPLAY=//p' | head -n1)"
    fi
    export DISPLAY="${DISPLAY:-:0}"
    if [ -z "${XAUTHORITY:-}" ] || [ ! -r "${XAUTHORITY:-}" ]; then
        local xa
        xa="$(printf '%s\n' "$sysenv" | sed -n 's/^XAUTHORITY=//p' | head -n1)"
        [ -n "$xa" ] && [ -r "$xa" ] || xa="$(ls "$HOME/.Xauthority" "/run/user/$_uid/gdm/Xauthority" "/run/user/$_uid"/xauth_* /tmp/xauth_* 2>/dev/null | head -n1 || true)"
        [ -n "$xa" ] && [ -r "$xa" ] || xa="$(ps -eo comm,args 2>/dev/null | awk '$1 ~ /^Xorg/ { for (i=2; i<=NF; i++) if ($i=="-auth" && i<NF) { print $(i+1); exit } }')"
        if [ -n "$xa" ]; then export XAUTHORITY="$xa"; fi
    fi
    if [ -z "${DBUS_SESSION_BUS_ADDRESS:-}" ]; then
        local dbus
        dbus="$(printf '%s\n' "$sysenv" | sed -n 's/^DBUS_SESSION_BUS_ADDRESS=//p' | head -n1)"
        if [ -n "$dbus" ]; then
            export DBUS_SESSION_BUS_ADDRESS="$dbus"
        elif [ -S "$XDG_RUNTIME_DIR/bus" ]; then
            export DBUS_SESSION_BUS_ADDRESS="unix:path=$XDG_RUNTIME_DIR/bus"
        fi
    fi
}

_launch_x11_detached() {
    export XDG_CURRENT_DESKTOP="${XDG_CURRENT_DESKTOP:-LXQt}"
    export QT_QPA_PLATFORM="${QT_QPA_PLATFORM:-xcb}"
    if command -v systemd-run >/dev/null 2>&1 && timeout 2 systemd-run --user --scope --quiet -- true >/dev/null 2>&1; then
        nohup systemd-run --user --scope --quiet -- "$@" >/dev/null 2>&1 </dev/null &
    else
        setsid nohup "$@" >/dev/null 2>&1 </dev/null &
    fi
}

_has_x11_session() {
    pgrep -u "$_uid" -x lxqt-session >/dev/null 2>&1 || pgrep -u "$_uid" -x openbox >/dev/null 2>&1
}

_has_pcmanfm_desktop() {
    local p
    for p in $(pgrep -u "$_uid" -x pcmanfm-qt 2>/dev/null || true); do
        tr '\0' ' ' < "/proc/$p/cmdline" 2>/dev/null | grep -q -- '--desktop' && return 0
    done
    return 1
}

if [ "${SKIP_PANEL:-0}" != "1" ]; then
    if [ "$HIDE_PANEL" = "1" ]; then
        pkill -u "$_uid" -x lxqt-panel 2>/dev/null || true
        echo "  → Đã ẩn ngay lxqt-panel (nếu đang chạy)."
    elif _has_x11_session && ! pgrep -u "$_uid" -x lxqt-panel >/dev/null 2>&1; then
        _x11_env_init
        _launch_x11_detached lxqt-panel
        sleep 0.5
        if pgrep -u "$_uid" -x lxqt-panel >/dev/null 2>&1; then
            echo "  → Đã bật lại ngay lxqt-panel trong phiên X11 hiện tại (verified)."
        else
            echo "  ⚠️ Đã gửi lệnh bật lxqt-panel nhưng chưa thấy tiến trình chạy (sẽ tự bật khi đăng nhập lại)."
        fi
    fi
else
    echo "  → [SKIP] Giữ nguyên cấu hình Panel LXQt (SKIP_PANEL=1)."
fi

if [ "${SKIP_DESKTOP_ICONS:-0}" != "1" ]; then
    if [ "$HIDE_DESKTOP_ICONS" = "1" ]; then
        if _has_pcmanfm_desktop || pgrep -u "$_uid" -x pcmanfm-qt >/dev/null 2>&1; then
            if _has_x11_session; then
                _x11_env_init
                timeout 2 pcmanfm-qt --desktop-off >/dev/null 2>&1 || true
            fi
            pkill -u "$_uid" -x pcmanfm-qt 2>/dev/null || true
            echo "  → Đã ẩn ngay desktop icons (pcmanfm-qt)."
        fi
    elif _has_x11_session && ! _has_pcmanfm_desktop; then
        _x11_env_init
        _launch_x11_detached pcmanfm-qt --desktop --profile=lxqt
        echo "  → Đã bật lại ngay desktop icons (pcmanfm-qt --desktop) trong phiên X11 hiện tại."
    fi
else
    echo "  → [SKIP] Giữ nguyên cấu hình Desktop Icons (SKIP_DESKTOP_ICONS=1)."
fi

# ─────────────────────────────────────────────────────────────
# Unclutter 2 CHIỀU theo hiệu ứng "ẩn con trỏ chuột": 1 = cài + bật tự chạy, 0 = tắt
# tự chạy + dừng tiến trình đang chạy (con trỏ hiện lại). KHÔNG gỡ package khi = 0.
# Ô này là NƠI DUY NHẤT quản lý unclutter (trước đây unclutter.desktop do ô "Autostart"
# ở tab phần mềm tạo/xoá → bỏ tick ô này không có tác dụng gì).
# Gói unclutter (Ubuntu/Lubuntu) còn tự chạy qua /etc/X11/Xsession.d/90unclutter theo cờ
# START_UNCLUTTER trong /etc/default/unclutter (mặc định "true") → phải đổi cả cờ này,
# không chỉ file autostart của user.
UNCLUTTER_AUTOSTART="$HOME/.config/autostart/unclutter.desktop"
_set_unclutter_default() {  # $1 = true | false
    [ -f /etc/default/unclutter ] || return 0
    if grep -q '^START_UNCLUTTER=' /etc/default/unclutter; then
        _sudo sed -i "s/^START_UNCLUTTER=.*/START_UNCLUTTER=\"$1\"/" /etc/default/unclutter || true
    else
        _sudo bash -c "echo 'START_UNCLUTTER=\"$1\"' >> /etc/default/unclutter" || true
    fi
}
if [ "${SKIP_UNCLUTTER:-0}" = "1" ]; then
    echo "=== [3/3] [SKIP] Giữ nguyên cấu hình unclutter (SKIP_UNCLUTTER=1) ==="
elif [ "$INSTALL_UNCLUTTER" = "1" ]; then
    echo "=== [3/3] Cài + bật unclutter (ẩn con trỏ chuột) ==="
    if ! dpkg -s unclutter >/dev/null 2>&1; then
        _install_deb_offline_or_apt unclutter
    else
        echo "  → unclutter đã cài, bỏ qua bước cài."
    fi
    _set_unclutter_default true
    mkdir -p "$HOME/.config/autostart"
    cat > "$UNCLUTTER_AUTOSTART" <<EOF
[Desktop Entry]
Type=Application
Name=Unclutter
Exec=unclutter -idle 1
EOF
    # Chạy ngay (tách hẳn khỏi phiên SSH — systemd-run/setsid + đóng mọi fd để kênh SSH không bị treo)
    if command -v unclutter >/dev/null 2>&1 && _has_x11_session && ! pgrep -u "$_uid" -x unclutter >/dev/null 2>&1; then
        _x11_env_init
        _launch_x11_detached unclutter -idle 1
    fi
    echo "  → Đã bật unclutter (autostart: $UNCLUTTER_AUTOSTART + START_UNCLUTTER=true)."
else
    echo "=== [3/3] Tắt unclutter (hiện lại con trỏ chuột — giữ package, không gỡ cài) ==="
    rm -f "$UNCLUTTER_AUTOSTART"
    _set_unclutter_default false
    pkill -u "$_uid" -x unclutter 2>/dev/null || true
    echo "  → Đã xoá autostart unclutter + START_UNCLUTTER=false + dừng tiến trình unclutter."
fi

echo ""
echo "✓ Xong phần cài phần mềm. Chạy tiếp: bash scripts/lubuntu-kiosk/2-configure-system.sh [kiosk_user] [app_exec]"
echo "  LƯU Ý: đã áp dụng ngay cho phiên LXQt đang chạy (nếu có) và lưu autostart cho các lần đăng nhập sau."
