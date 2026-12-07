using System.Windows;

namespace FishWord.App;

/// <summary>更新进度小窗：右下角悬浮显示下载进度与状态，不抢焦点。</summary>
public partial class UpdateProgressWindow : Window
{
    public UpdateProgressWindow()
    {
        InitializeComponent();
        var wa = SystemParameters.WorkArea;
        Left = wa.Right - Width - 20;
        Top = wa.Bottom - Height - 20;
    }

    public void SetStatus(string text) => StatusText.Text = text;
    public void SetProgress(double percent) => DownloadProgress.Value = percent;
}
