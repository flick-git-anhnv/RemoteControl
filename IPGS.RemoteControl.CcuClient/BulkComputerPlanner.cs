namespace IPGS.RemoteControl.CcuClient;

/// <summary>
/// Logic thuần của cửa sổ "Thêm nhiều máy": sinh danh sách IP từ dải (IP bắt đầu → IP kết thúc
/// hoặc IP bắt đầu + số máy) và đánh số tên máy nối tiếp theo tiền tố (PC1, PC2…).
/// </summary>
public static class BulkComputerPlanner
{
    /// <summary>Số máy tối đa mỗi lần tạo danh sách (một dải /24).</summary>
    public const int MaxMachines = 254;

    /// <summary>Parse IPv4 dạng a.b.c.d (mỗi phần 0-255, chỉ chữ số) thành số nguyên 32-bit.</summary>
    public static bool TryParseIPv4(string? text, out uint value)
    {
        value = 0;
        var parts = (text ?? string.Empty).Trim().Split('.');
        if (parts.Length != 4) return false;

        uint result = 0;
        foreach (var part in parts)
        {
            if (part.Length is 0 or > 3 || !part.All(char.IsAsciiDigit)) return false;
            int octet = int.Parse(part);
            if (octet > 255) return false;
            result = (result << 8) | (uint)octet;
        }

        value = result;
        return true;
    }

    public static string FormatIPv4(uint value)
        => $"{value >> 24}.{(value >> 16) & 255}.{(value >> 8) & 255}.{value & 255}";

    /// <summary>IP đuôi .0 (địa chỉ mạng) và .255 (broadcast) của dải /24 — không phải máy.</summary>
    private static bool IsNetworkOrBroadcast(uint ip) => (ip & 255) is 0 or 255;

    /// <summary>
    /// Sinh danh sách IP. <paramref name="countText"/> có giá trị thì dùng số máy (bỏ qua IP kết thúc);
    /// bỏ trống cả số máy lẫn IP kết thúc thì chỉ có IP bắt đầu. Bỏ qua IP đuôi .0/.255.
    /// Trả về null kèm <paramref name="error"/> khi dữ liệu nhập sai.
    /// </summary>
    public static IReadOnlyList<string>? ExpandRange(string? startIp, string? endIp, string? countText, out string error)
    {
        error = string.Empty;
        if (!TryParseIPv4(startIp, out uint start))
        {
            error = "IP bắt đầu không hợp lệ (VD 192.168.1.100).";
            return null;
        }
        if (IsNetworkOrBroadcast(start))
        {
            error = "IP bắt đầu không được có đuôi .0 hoặc .255.";
            return null;
        }

        var result = new List<string>();
        string countRaw = countText?.Trim() ?? string.Empty;
        string endRaw = endIp?.Trim() ?? string.Empty;

        if (countRaw.Length > 0)
        {
            if (!int.TryParse(countRaw, out int count) || count < 1 || count > MaxMachines)
            {
                error = $"Số máy phải là số từ 1 đến {MaxMachines}.";
                return null;
            }
            for (ulong ip = start; ip <= uint.MaxValue && result.Count < count; ip++)
            {
                if (!IsNetworkOrBroadcast((uint)ip)) result.Add(FormatIPv4((uint)ip));
            }
            if (result.Count < count)
            {
                error = "Dải IP vượt quá 255.255.255.255.";
                return null;
            }
            return result;
        }

        if (endRaw.Length == 0)
        {
            result.Add(FormatIPv4(start));
            return result;
        }

        if (!TryParseIPv4(endRaw, out uint end))
        {
            error = "IP kết thúc không hợp lệ (VD 192.168.1.150).";
            return null;
        }
        if (end < start)
        {
            error = "IP kết thúc phải lớn hơn hoặc bằng IP bắt đầu.";
            return null;
        }

        for (ulong ip = start; ip <= end; ip++)
        {
            if (IsNetworkOrBroadcast((uint)ip)) continue;
            if (result.Count == MaxMachines)
            {
                error = $"Dải IP có hơn {MaxMachines} máy — chia nhỏ dải hoặc nhập số máy.";
                return null;
            }
            result.Add(FormatIPv4((uint)ip));
        }
        return result;
    }

    /// <summary>
    /// Số thứ tự tiếp theo cho tiền tố: lớn nhất trong các tên dạng <c>{prefix}{số}</c> đang có + 1
    /// (không phân biệt hoa/thường). Không có tên nào khớp (hoặc tiền tố trống) → 1.
    /// </summary>
    public static int NextNameNumber(string? prefix, IEnumerable<string?> existingNames)
    {
        if (string.IsNullOrWhiteSpace(prefix)) return 1;

        int max = 0;
        foreach (var raw in existingNames)
        {
            string name = raw?.Trim() ?? string.Empty;
            if (name.Length <= prefix.Length || !name.StartsWith(prefix, StringComparison.OrdinalIgnoreCase)) continue;
            string tail = name.Substring(prefix.Length);
            if (tail.All(char.IsAsciiDigit) && int.TryParse(tail, out int number) && number > max)
                max = number;
        }
        return max == int.MaxValue ? max : max + 1;
    }

    /// <summary>Tên máy = tiền tố + số; tiền tố trống → tên trống (danh sách hiển thị IP:cổng).</summary>
    public static string BuildName(string? prefix, int number)
        => string.IsNullOrWhiteSpace(prefix) ? string.Empty : prefix + number;
}
