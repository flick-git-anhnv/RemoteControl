using System.Text;
using static IPGS.RemoteControl.WinAgent.Native.NativeMethods;

namespace IPGS.RemoteControl.WinAgent.Platform;

/// <summary>
/// Đồng bộ luồng hiện tại sang Input Desktop đang hiển thị trên màn hình (ví dụ chuyển từ
/// <c>Default</c> sang <c>Winlogon</c> khi Windows bật UAC Secure Desktop hoặc Lock Screen, và ngược lại).
/// Chỉ tiến trình chạy bằng quyền <c>LocalSystem</c> (<c>SYSTEM</c>) mới có quyền chuyển sang <c>Winlogon</c>;
/// nếu chạy dưới quyền user thường, hàm trả về <see langword="false"/> an toàn mà không ném ngoại lệ.
/// </summary>
internal static class InputDesktopSwitcher
{
    [ThreadStatic]
    private static IntPtr _ownedDesktop;

    public static bool SyncThreadToInputDesktop(out bool desktopChanged)
    {
        desktopChanged = false;

        IntPtr hInput = OpenInputDesktop(0, false, GENERIC_ALL);
        if (hInput == IntPtr.Zero)
            return false;

        try
        {
            IntPtr hCurrent = GetThreadDesktop(GetCurrentThreadId());
            string? inputName = GetDesktopName(hInput);
            string? currentName = GetDesktopName(hCurrent);

            if (inputName is not null && string.Equals(inputName, currentName, StringComparison.OrdinalIgnoreCase))
            {
                CloseDesktop(hInput);
                return true;
            }

            if (!SetThreadDesktop(hInput))
            {
                CloseDesktop(hInput);
                return false;
            }

            // Chỉ đóng handle desktop cũ do luồng này tự mở trước đó sau khi SetThreadDesktop thành công.
            if (_ownedDesktop != IntPtr.Zero)
                CloseDesktop(_ownedDesktop);
            _ownedDesktop = hInput;
            desktopChanged = true;
            return true;
        }
        catch
        {
            CloseDesktop(hInput);
            return false;
        }
    }

    private static string? GetDesktopName(IntPtr hDesktop)
    {
        if (hDesktop == IntPtr.Zero) return null;
        var buf = new byte[256];
        if (!GetUserObjectInformationW(hDesktop, UOI_NAME, buf, (uint)buf.Length, out uint needed) || needed < 2)
            return null;

        int charBytes = (int)Math.Min(needed, (uint)buf.Length);
        return Encoding.Unicode.GetString(buf, 0, charBytes).TrimEnd('\0');
    }
}
