using System.Runtime.InteropServices;
using Microsoft.Extensions.Logging;
using static IPGS.RemoteControl.WinAgent.Native.NativeMethods;

namespace IPGS.RemoteControl.WinAgent.Platform;

/// <summary>
/// Chế độ riêng tư trên Windows: một cửa sổ đen luôn trên cùng phủ toàn bộ màn hình ảo (mọi màn hình), được đánh dấu
/// <c>WDA_EXCLUDEFROMCAPTURE</c> — người đứng trước máy đích thấy đen, còn ảnh GDI chụp gửi về CCU không có cửa sổ này
/// (vẫn thấy desktop thật).
/// <para>
/// Cửa sổ "xuyên chuột" (WS_EX_TRANSPARENT) nên thao tác từ CCU (SendInput) vẫn tới đúng ứng dụng bên dưới; chuột/phím
/// thật tại máy đích KHÔNG bị khoá. Cần Windows 10 bản 2004 trở lên — bản cũ hơn không loại được cửa sổ khỏi ảnh chụp
/// nên từ chối bật (nếu không CCU cũng chỉ thấy màn hình đen). Cửa sổ thuộc tiến trình agent: agent thoát/crash thì
/// cửa sổ tự mất, không để màn hình đen mãi.
/// </para>
/// </summary>
internal sealed class Win32PrivacyScreen
{
    private const string ClassName = "IPGS.RemoteControl.PrivacyScreen";
    /// <summary>Chu kỳ đặt lại vị trí/kích thước + topmost (cửa sổ khác chen lên trên, đổi số màn hình / độ phân giải).</summary>
    private const int ReassertMs = 1000;

    private readonly ILogger _logger;
    private readonly object _gate = new();
    private Thread? _thread;
    private volatile bool _stop;

    public Win32PrivacyScreen(ILogger logger) => _logger = logger;

    /// <summary>Bật/tắt che màn hình. Trả về trạng thái thật sau khi đổi (true = đang che).</summary>
    public Task<bool> SetAsync(bool enabled) => Task.Run(() => enabled ? Show() : Hide());

    private bool Show()
    {
        lock (_gate)
        {
            if (_thread is { IsAlive: true }) return true;

            _stop = false;
            var ready = new TaskCompletionSource<bool>(TaskCreationOptions.RunContinuationsAsynchronously);
            _thread = new Thread(() => ThreadMain(ready)) { IsBackground = true, Name = "WinAgent-Privacy" };
            _thread.Start();

            bool ok = ready.Task.Wait(5000) && ready.Task.Result;
            if (!ok) _stop = true;
            return ok;
        }
    }

    private bool Hide()
    {
        lock (_gate)
        {
            _stop = true;
            _thread?.Join(3000);
            _thread = null;
            return false;
        }
    }

    // Tạo, giữ và huỷ cửa sổ trên CÙNG một luồng (yêu cầu của Win32).
    private void ThreadMain(TaskCompletionSource<bool> ready)
    {
        IntPtr hwnd = IntPtr.Zero;
        try
        {
            IntPtr hInst = GetModuleHandleW(null);
            var wc = new WNDCLASSEXW
            {
                cbSize        = (uint)Marshal.SizeOf<WNDCLASSEXW>(),
                lpfnWndProc   = GetProcAddress(GetModuleHandleW("user32.dll"), "DefWindowProcW"),
                hInstance     = hInst,
                hbrBackground = GetStockObject(BLACK_BRUSH),
                lpszClassName = ClassName,
            };
            RegisterClassExW(ref wc); // lần bật thứ 2 trở đi trả 0 vì lớp đã đăng ký — bình thường

            hwnd = CreateWindowExW(
                WS_EX_TOPMOST | WS_EX_TOOLWINDOW | WS_EX_NOACTIVATE | WS_EX_LAYERED | WS_EX_TRANSPARENT,
                ClassName, "IPGS Privacy", WS_POPUP, 0, 0, 0, 0, IntPtr.Zero, IntPtr.Zero, hInst, IntPtr.Zero);
            if (hwnd == IntPtr.Zero)
            {
                _logger.LogError("Không tạo được cửa sổ che màn hình (lỗi Win32 {Err})", Marshal.GetLastWin32Error());
                ready.TrySetResult(false);
                return;
            }

            // PHẢI loại khỏi ảnh chụp TRƯỚC khi hiện — nếu không CCU cũng chỉ thấy màn hình đen.
            if (!SetWindowDisplayAffinity(hwnd, WDA_EXCLUDEFROMCAPTURE))
            {
                _logger.LogError(
                    "Không loại được cửa sổ che khỏi ảnh chụp (lỗi Win32 {Err}) — cần Windows 10 bản 2004 trở lên",
                    Marshal.GetLastWin32Error());
                ready.TrySetResult(false);
                return;
            }

            SetLayeredWindowAttributes(hwnd, 0, 255, LWA_ALPHA);
            CoverVirtualScreen(hwnd);
            ready.TrySetResult(true);

            long next = Environment.TickCount64 + ReassertMs;
            while (!_stop)
            {
                while (PeekMessageW(out var msg, IntPtr.Zero, 0, 0, PM_REMOVE))
                {
                    TranslateMessage(ref msg);
                    DispatchMessageW(ref msg);
                }
                if (Environment.TickCount64 >= next)
                {
                    CoverVirtualScreen(hwnd);
                    next = Environment.TickCount64 + ReassertMs;
                }
                Thread.Sleep(50);
            }
        }
        catch (Exception ex)
        {
            _logger.LogError(ex, "Lỗi chế độ riêng tư");
            ready.TrySetResult(false);
        }
        finally
        {
            if (hwnd != IntPtr.Zero) DestroyWindow(hwnd);
        }
    }

    private static void CoverVirtualScreen(IntPtr hwnd) =>
        SetWindowPos(hwnd, HWND_TOPMOST,
            GetSystemMetrics(SM_XVIRTUALSCREEN), GetSystemMetrics(SM_YVIRTUALSCREEN),
            GetSystemMetrics(SM_CXVIRTUALSCREEN), GetSystemMetrics(SM_CYVIRTUALSCREEN),
            SWP_NOACTIVATE | SWP_SHOWWINDOW);
}
