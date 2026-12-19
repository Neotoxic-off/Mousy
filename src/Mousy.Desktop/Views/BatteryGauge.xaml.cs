using System.Globalization;
using Microsoft.UI.Xaml;
using Microsoft.UI.Xaml.Automation;
using Microsoft.UI.Xaml.Controls;
using Microsoft.UI.Xaml.Media;

namespace Mousy.Desktop.Views;

/// <summary>Battery icon filled to the level: green, red at 20% and below. Percent -1 means unknown.</summary>
internal sealed partial class BatteryGauge : UserControl
{
    public static readonly DependencyProperty PercentProperty = DependencyProperty.Register(
        nameof(Percent), typeof(int), typeof(BatteryGauge), new PropertyMetadata(-1, OnChanged));

    public static readonly DependencyProperty IsChargingProperty = DependencyProperty.Register(
        nameof(IsCharging), typeof(bool), typeof(BatteryGauge), new PropertyMetadata(false, OnChanged));

    public static readonly DependencyProperty ShowsLabelProperty = DependencyProperty.Register(
        nameof(ShowsLabel), typeof(bool), typeof(BatteryGauge), new PropertyMetadata(true, OnChanged));

    private const int LowPercent = 20;

    // Inner width of the outline: 30 px wide, minus the 3 px cap, the 1.5 px borders and the 2 px padding.
    private const double FillMaxWidth = 20;

    public BatteryGauge()
    {
        InitializeComponent();
        Update();
    }

    public int Percent
    {
        get => (int)GetValue(PercentProperty);
        set => SetValue(PercentProperty, value);
    }

    public bool IsCharging
    {
        get => (bool)GetValue(IsChargingProperty);
        set => SetValue(IsChargingProperty, value);
    }

    /// <summary>False where the percent is already written larger next to the gauge.</summary>
    public bool ShowsLabel
    {
        get => (bool)GetValue(ShowsLabelProperty);
        set => SetValue(ShowsLabelProperty, value);
    }

    private static void OnChanged(DependencyObject sender, DependencyPropertyChangedEventArgs args) => ((BatteryGauge)sender).Update();

    private void Update()
    {
        bool known = Percent is >= 0 and <= 100;
        string level = known ? string.Format(CultureInfo.InvariantCulture, "{0}%", Percent) : "?";
        Fill.Width = known ? FillMaxWidth * Percent / 100 : 0;
        Fill.Background = (Brush)Application.Current.Resources[known && Percent <= LowPercent ? "DangerBrush" : "GoodBrush"];
        Label.Text = level;
        Label.Visibility = ShowsLabel ? Visibility.Visible : Visibility.Collapsed;
        ChargingIcon.Visibility = IsCharging ? Visibility.Visible : Visibility.Collapsed;
        AutomationProperties.SetName(this, IsCharging ? $"Battery {level}, charging" : $"Battery {level}");
    }
}
