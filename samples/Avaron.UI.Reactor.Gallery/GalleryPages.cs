using System.Windows;
using System.Windows.Controls;
using Avaron.UI.Reactor;

namespace Avaron.UI.Reactor.Gallery;

internal static class GalleryPages
{
    public static Element Build(GalleryEntry? entry, GalleryPageViewModelStore viewModels)
    {
        var pageName = entry?.PageName ?? "SettingsPage";
        if (viewModels.GetPage(pageName) is not FrameworkElement page)
        {
            throw new InvalidOperationException($"Gallery source page '{pageName}' is not a WPF FrameworkElement.");
        }

        // Frame navigation does not propagate inherited properties into Page content.
        // Set the Gallery body size at the Page root so sample controls inherit it.
        if (ReferenceEquals(page.ReadLocalValue(Control.FontSizeProperty), DependencyProperty.UnsetValue))
        {
            page.SetValue(Control.FontSizeProperty, 14d);
        }

        return new WpfNativeInstanceElement(page)
        {
            Key = pageName,
            FrameworkElementRef = viewModels.GetPageRootRef(pageName)
        };
    }
}
