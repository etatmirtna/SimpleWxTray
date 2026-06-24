using System.Windows;

namespace SimpleWxTray.Views;

public partial class TrayPopupWindow : Window
{
    public TrayPopupWindow()
    {
        InitializeComponent();
    }

    // Auto-hide when user clicks anywhere outside the popup
    private void Window_Deactivated(object sender, EventArgs e) => Hide();
}