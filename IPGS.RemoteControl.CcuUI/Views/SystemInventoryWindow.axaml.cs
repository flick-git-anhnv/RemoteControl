using Avalonia.Controls;
using System;
using System.Text.Json;

namespace IPGS.RemoteControl.CcuUI.Views;

public partial class SystemInventoryWindow : Window
{
    public SystemInventoryWindow()
    {
        InitializeComponent();
    }

    public void LoadFromJson(string json)
    {
        try
        {
            using var doc = JsonDocument.Parse(json);
            var root = doc.RootElement;
            
            if (root.TryGetProperty("error", out var err))
            {
                this.FindControl<TextBlock>("PART_CpuText")!.Text = "Lỗi: " + err.GetString();
                return;
            }

            this.FindControl<TextBlock>("PART_CpuText")!.Text = root.TryGetProperty("cpu", out var c) ? c.GetString() : "Không rõ";
            
            string memStr = root.TryGetProperty("memory", out var m) ? m.GetString() ?? "Không rõ" : "Không rõ";
            if (memStr.EndsWith(" MB"))
            {
                if (long.TryParse(memStr.Replace(" MB", "").Trim(), out long mb))
                {
                    memStr = $"{Math.Round(mb / 1024.0, 2)} GB";
                }
            }
            this.FindControl<TextBlock>("PART_MemText")!.Text = memStr;
            
            this.FindControl<TextBlock>("PART_OsText")!.Text = root.TryGetProperty("os", out var o) ? o.GetString() : "Không rõ";
            this.FindControl<TextBlock>("PART_ArchText")!.Text = root.TryGetProperty("arch", out var a) ? a.GetString() : "Không rõ";
        }
        catch
        {
            this.FindControl<TextBlock>("PART_CpuText")!.Text = "Không đọc được thông tin hệ thống từ máy đích.";
        }
    }
}
