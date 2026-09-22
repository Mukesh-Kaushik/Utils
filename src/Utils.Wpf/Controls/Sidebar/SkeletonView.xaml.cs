namespace Utils.Wpf.Controls.Sidebar;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Controls;
using System.Windows.Data;
using System.Windows.Documents;
using System.Windows.Input;
using System.Windows.Media;
using System.Windows.Media.Imaging;
using System.Windows.Navigation;
using System.Windows.Shapes;
using ReactiveUI;

/// <summary>
/// Interaction logic for SkeletonView.xaml
/// </summary>
public partial class SkeletonView : UserControl
{
    public SkeletonView()
    {
        InitializeComponent();
    }
}

public class SkeletonViewModel : ReactiveObject
{
    private string _loadingMessage = "Loading content...";

    public string LoadingMessage
    {
        get => _loadingMessage;
        set => this.RaiseAndSetIfChanged( ref _loadingMessage, value );
    }
}
