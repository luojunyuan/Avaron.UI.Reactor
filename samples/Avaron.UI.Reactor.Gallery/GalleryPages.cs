using System.Windows;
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

        return new WpfNativeInstanceElement(page)
        {
            Key = pageName,
            FrameworkElementRef = viewModels.GetPageRootRef(pageName)
        };
    }
}
