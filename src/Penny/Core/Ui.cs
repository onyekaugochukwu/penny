using System.Windows;
using System.Windows.Media;

namespace Penny
{
    /// <summary>Attached properties used by the toolbar button templates.</summary>
    public static class Ui
    {
        public static readonly DependencyProperty IconProperty =
            DependencyProperty.RegisterAttached("Icon", typeof(Geometry), typeof(Ui), new PropertyMetadata(null));
        public static Geometry GetIcon(DependencyObject o) => (Geometry)o.GetValue(IconProperty);
        public static void SetIcon(DependencyObject o, Geometry v) => o.SetValue(IconProperty, v);

        public static readonly DependencyProperty HasFlyoutProperty =
            DependencyProperty.RegisterAttached("HasFlyout", typeof(bool), typeof(Ui), new PropertyMetadata(false));
        public static bool GetHasFlyout(DependencyObject o) => (bool)o.GetValue(HasFlyoutProperty);
        public static void SetHasFlyout(DependencyObject o, bool v) => o.SetValue(HasFlyoutProperty, v);

        public static readonly DependencyProperty HintProperty =
            DependencyProperty.RegisterAttached("Hint", typeof(string), typeof(Ui), new PropertyMetadata(null));
        public static string GetHint(DependencyObject o) => (string)o.GetValue(HintProperty);
        public static void SetHint(DependencyObject o, string v) => o.SetValue(HintProperty, v);

        public static Geometry Icon(string name) => (Geometry)Application.Current.FindResource("Icon." + name);
    }
}
