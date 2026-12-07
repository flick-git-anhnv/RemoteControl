using System.Threading.Tasks;
using Avalonia.Controls;
using KztekComponentAvalonia.Controls;

namespace IPGS.RemoteControl.CcuUI.Views;

/// <summary>Hộp thoại xác nhận Có/Hủy dùng chung (đóng bằng X = Hủy).</summary>
public static class ConfirmDialog
{
    /// <param name="danger">true = nút xác nhận màu đỏ (thao tác xoá / khởi động lại / ghi đè).</param>
    public static async Task<bool> ShowAsync(Window owner, string title, string message, string confirmText, bool danger = true)
    {
        bool confirmed = false;
        var dlg = new Window
        {
            Title = title,
            Width = 460,
            SizeToContent = SizeToContent.Height,
            CanResize = false,
            WindowStartupLocation = WindowStartupLocation.CenterOwner
        };

        var btnCancel = new KzButton { Content = "Hủy" };
        btnCancel.Classes.Add("kz-outline");
        var btnOk = new KzButton { Content = confirmText };
        btnOk.Classes.Add(danger ? "kz-danger" : "kz-primary");
        btnCancel.Click += (_, _) => dlg.Close();
        btnOk.Click += (_, _) => { confirmed = true; dlg.Close(); };

        var buttons = new StackPanel
        {
            Orientation = Avalonia.Layout.Orientation.Horizontal,
            Spacing = 8,
            HorizontalAlignment = Avalonia.Layout.HorizontalAlignment.Right
        };
        buttons.Children.Add(btnCancel);
        buttons.Children.Add(btnOk);

        var root = new StackPanel { Margin = new Avalonia.Thickness(24, 20), Spacing = 18 };
        root.Children.Add(new TextBlock { Text = message, TextWrapping = Avalonia.Media.TextWrapping.Wrap });
        root.Children.Add(buttons);
        dlg.Content = root;

        await dlg.ShowDialog(owner);
        return confirmed;
    }
}
