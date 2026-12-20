using System.Windows.Controls;
using EncodeNavi.ViewModel;

namespace EncodeNavi.View
{
    public partial class TargetSizeControl : UserControl
    {
        public TargetSizeControl()
        {
            InitializeComponent();

            Loaded += (_, _) => DataContext = new TargetSizeViewModel();
            Unloaded += (_, _) =>
            {
                (DataContext as IDisposable)?.Dispose();
                DataContext = null;
            };
        }
    }
}
