using System.Windows;
using System.Windows.Controls;

namespace HaelpMi.UI.Helpers;

/// <summary>Beschriftungen als TextBlock, damit ein „_“ im Text nie als Zugriffstaste gilt.</summary>
public static class UpdateLabels
{
    public static void Set(ContentControl control, string text) => control.Content = new TextBlock { Text = text, TextWrapping = TextWrapping.Wrap };

    public static void SetHeader(HeaderedContentControl control, string text) => control.Header = new TextBlock { Text = text };
}
