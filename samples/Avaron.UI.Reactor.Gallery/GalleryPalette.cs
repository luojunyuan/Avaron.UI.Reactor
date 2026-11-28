using System.Windows;
using System.Windows.Controls;

namespace Avaron.UI.Reactor.Gallery;

internal static class GalleryPalette
{
    public static Style? ResourceStyle(string key) =>
        Application.Current?.TryFindResource(key) as Style;
}
