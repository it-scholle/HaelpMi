using System.Windows.Controls;

namespace HaelpMi.UI.Helpers;

/// <summary>
/// Knopfbeschriftungen kommen aus Gerätenamen („PC_0922“) und werden deshalb als TextBlock gesetzt: In einem String würde Windows „_“ als
/// Zugriffstaste werten und verschlucken (Test <c>SonderzeichenTests</c>).
/// </summary>
public static class Knopftext
{
    public static void Setze(ContentControl steuerelement, string text) =>
        steuerelement.SetValue(ContentControl.ContentProperty, new TextBlock { Text = text });

    public static string? Lies(ContentControl steuerelement) => (steuerelement.Content as TextBlock)?.Text ?? steuerelement.Content as string;
}
