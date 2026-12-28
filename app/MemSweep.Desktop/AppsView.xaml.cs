using System.Windows;
using System.Windows.Controls;
using MemSweep.Core;

namespace MemSweep.Desktop;

/// <summary>完整視窗的「程式」分頁：所有應用程式與可展開的明細（F-23）。</summary>
public partial class AppsView : UserControl
{
    public AppsView()
    {
        InitializeComponent();
    }

    private void SortClicked(object sender, RoutedEventArgs e)
    {
        if (DataContext is FullWindowModel model)
        {
            model.SortApps(sender == ByDelta);
        }
    }
}
