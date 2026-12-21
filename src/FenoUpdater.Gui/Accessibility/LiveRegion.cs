using System.ComponentModel;
using System.Windows;
using System.Windows.Automation;
using System.Windows.Automation.Peers;
using System.Windows.Controls;

namespace FenoUpdater.Gui.Accessibility;

/// <summary>
/// Makes a <see cref="TextBlock"/> a real live region: WPF does not raise
/// <c>LiveRegionChanged</c> when the text changes, so Narrator/NVDA would stay silent.
/// Usage: <c>a11y:LiveRegion.Announce="Polite"</c>. Use it for every status message (WCAG 4.1.3).
/// </summary>
public static class LiveRegion
{
    public static readonly DependencyProperty AnnounceProperty = DependencyProperty.RegisterAttached(
        "Announce", typeof(AutomationLiveSetting), typeof(LiveRegion),
        new PropertyMetadata(AutomationLiveSetting.Off, OnAnnounceChanged));

    private static readonly DependencyPropertyDescriptor TextDescriptor =
        DependencyPropertyDescriptor.FromProperty(TextBlock.TextProperty, typeof(TextBlock));

    public static AutomationLiveSetting GetAnnounce(DependencyObject element) =>
        (AutomationLiveSetting)element.GetValue(AnnounceProperty);

    public static void SetAnnounce(DependencyObject element, AutomationLiveSetting value) =>
        element.SetValue(AnnounceProperty, value);

    private static void OnAnnounceChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
    {
        if (d is not TextBlock textBlock)
        {
            return;
        }

        var setting = (AutomationLiveSetting)e.NewValue;
        AutomationProperties.SetLiveSetting(textBlock, setting);
        TextDescriptor.RemoveValueChanged(textBlock, OnTextChanged);
        if (setting != AutomationLiveSetting.Off)
        {
            TextDescriptor.AddValueChanged(textBlock, OnTextChanged);
        }
    }

    private static void OnTextChanged(object? sender, EventArgs e)
    {
        if (sender is TextBlock textBlock && !string.IsNullOrEmpty(textBlock.Text))
        {
            var peer = UIElementAutomationPeer.FromElement(textBlock) ?? UIElementAutomationPeer.CreatePeerForElement(textBlock);
            peer?.RaiseAutomationEvent(AutomationEvents.LiveRegionChanged);
        }
    }
}
