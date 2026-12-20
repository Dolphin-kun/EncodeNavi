using System.Windows;
using EncodeNavi.View;
using EncodeNavi.ViewModel;

namespace EncodeNavi.OutputDialog
{
    internal sealed class DetailsWindow : Window
    {
        private const double DefaultWidth = 440;

        public DetailsWindow(Window? owner, bool preferLeft)
        {
            var viewModel = new EncodeNaviViewModel();

            Title = Texts.DetailsWindowTitle;
            Content = new EncodeNaviControl { DataContext = viewModel };
            ShowInTaskbar = false;
            Width = DefaultWidth;

            SetResourceReference(StyleProperty, typeof(Window));
            SetResourceReference(BackgroundProperty, SystemColors.ControlBrushKey);
            SetResourceReference(ForegroundProperty, SystemColors.WindowTextBrushKey);

            Closed += (_, _) => viewModel.Dispose();

            if (owner is null)
            {
                Height = 720;
                WindowStartupLocation = WindowStartupLocation.CenterScreen;
                return;
            }

            Owner = owner;

            WindowStartupLocation = WindowStartupLocation.Manual;
            Height = owner.ActualHeight;
            Top = owner.Top;
            var screen = SystemParameters.WorkArea;
            var right = owner.Left + owner.ActualWidth;
            var left = owner.Left - DefaultWidth;
            var fitsRight = right + DefaultWidth <= screen.Right;
            var fitsLeft = left >= screen.Left;
            Left = (preferLeft ? fitsLeft || !fitsRight : !fitsRight && fitsLeft) ? Math.Max(screen.Left, left) : right;
        }
    }
}
