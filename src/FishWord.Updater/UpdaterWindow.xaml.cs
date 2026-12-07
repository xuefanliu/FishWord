using System.Windows;
using System.Windows.Input;

namespace FishWord.Updater;

public partial class UpdaterWindow : Window
{
    public UpdaterWindow()
    {
        InitializeComponent();
        PositionBottomRight();
    }

    private void PositionBottomRight()
    {
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - Width - 20;
        Top = wa.Bottom - Height - 20;
    }

    public void SetStatus(string text) => StatusText.Text = text;
    public void SetProgress(double percent) => Progress.Value = percent;
    public void SetIndeterminate(bool on) => Progress.IsIndeterminate = on;

    private void TitleBar_MouseLeftButtonDown(object sender, MouseButtonEventArgs e)
    {
        if (e.LeftButton == MouseButtonState.Pressed)
            DragMove();
    }

    private void MinButton_Click(object sender, RoutedEventArgs e)
        => WindowState = WindowState.Minimized;
}
