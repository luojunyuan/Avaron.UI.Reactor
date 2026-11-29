using System.Windows;
using System.Windows.Controls;
using System.Windows.Controls.Primitives;
using System.Windows.Data;
using System.ComponentModel;
using System.Windows.Media;
using System.Windows.Shell;
using WPFGallery.Helpers;

namespace Avaron.UI.Reactor.Gallery;

public static class Program
{
    [STAThread]
    public static void Main()
    {
        var application = new Application
        {
            ShutdownMode = ShutdownMode.OnMainWindowClose
        };
        GalleryTheme.Install(application);

        application.Run(new GalleryWindow());
    }
}

internal sealed class GalleryWindow : Window
{
    private readonly Border _highContrastBorder = new()
    {
        BorderBrush = Brushes.Transparent,
        BorderThickness = new Thickness(8, 1, 8, 8)
    };

    private readonly ReactorHost _reactorHost;

    public GalleryWindow()
    {
        Title = "WPF Gallery Reactor";
        Width = 780;
        Height = 470;
        MinWidth = 780;
        MinHeight = 470;
        WindowStartupLocation = WindowStartupLocation.CenterScreen;
        _reactorHost = new ReactorHost(new GalleryRoot(this));
        _highContrastBorder.Child = _reactorHost;
        Content = _highContrastBorder;

        if (!Utility.IsBackdropDisabled() && !Utility.IsBackdropSupported())
        {
            SetResourceReference(BackgroundProperty, "WindowBackground");
        }

        WindowChrome.SetWindowChrome(this, new WindowChrome
        {
            CaptionHeight = 50,
            CornerRadius = new CornerRadius(12),
            GlassFrameThickness = new Thickness(-1),
            ResizeBorderThickness = new Thickness(4),
            UseAeroCaptionButtons = true,
            NonClientFrameEdges = GetPreferredNonClientFrameEdges()
        });

        StateChanged += (_, _) => UpdateMainWindowVisuals();
        Activated += (_, _) => UpdateMainWindowVisuals();
        Deactivated += (_, _) => UpdateMainWindowVisuals();
        SystemParameters.StaticPropertyChanged += OnSystemParametersChanged;
        UpdateMainWindowVisuals();
    }

    public static bool ShouldShowCustomCaptionButtons =>
        Utility.IsBackdropDisabled() || !Utility.IsBackdropSupported() || SystemParameters.HighContrast;

    private void OnSystemParametersChanged(object? sender, PropertyChangedEventArgs args)
    {
        if (args.PropertyName == nameof(SystemParameters.HighContrast))
        {
            Dispatcher.BeginInvoke(UpdateMainWindowVisuals);
        }
    }

    private void UpdateMainWindowVisuals()
    {
        _reactorHost.Margin = WindowState == WindowState.Maximized
            ? SystemParameters.HighContrast ? new Thickness(0, 8, 0, 0) : new Thickness(8)
            : default;

        if (SystemParameters.HighContrast)
        {
            _highContrastBorder.SetResourceReference(
                Border.BorderBrushProperty,
                IsActive ? SystemColors.ActiveCaptionBrushKey : SystemColors.InactiveCaptionBrushKey);
            _highContrastBorder.BorderThickness = new Thickness(8, 1, 8, 8);
        }
        else
        {
            _highContrastBorder.BorderBrush = Brushes.Transparent;
            _highContrastBorder.BorderThickness = default;
        }

        if (Utility.IsWindows11OrGreater() && WindowChrome.GetWindowChrome(this) is { } chrome)
        {
            chrome.NonClientFrameEdges = GetPreferredNonClientFrameEdges();
        }
    }

    private static NonClientFrameEdges GetPreferredNonClientFrameEdges() =>
        SystemParameters.HighContrast || !Utility.IsWindows11OrGreater()
            ? NonClientFrameEdges.None
            : NonClientFrameEdges.Right | NonClientFrameEdges.Bottom | NonClientFrameEdges.Left;
}

internal static class GalleryTheme
{
    public static void Install(Application application)
    {
        var highContrastState = new HighContrastState
        {
            IsHighContrast = SystemParameters.HighContrast
        };

        foreach (var source in new[]
        {
            "pack://application:,,,/PresentationFramework.Fluent;component/Themes/Fluent.xaml",
            "pack://application:,,,/Avaron.UI.Reactor.Gallery;component/Resources/PageStyles.xaml",
            "pack://application:,,,/Avaron.UI.Reactor.Gallery;component/Resources/Templates.xaml",
            "pack://application:,,,/Avaron.UI.Reactor.Gallery;component/Controls/ControlExample.xaml",
            "pack://application:,,,/Avaron.UI.Reactor.Gallery;component/Controls/PageHeader.xaml",
            "pack://application:,,,/Avaron.UI.Reactor.Gallery;component/Controls/ColorPageExample.xaml",
            "pack://application:,,,/Avaron.UI.Reactor.Gallery;component/Controls/ColorTile.xaml"
        })
        {
            application.Resources.MergedDictionaries.Add(new ResourceDictionary
            {
                Source = new Uri(source, UriKind.Absolute)
            });
        }

        // Keep the Gallery source-viewer TextBox size aligned with the intended 14-DIP typography.
        // This theme token varies between WindowsDesktop runtimes.
        application.Resources["ControlContentThemeFontSize"] = 14d;

        application.Resources["BorderlessButtonStyle"] = CreateBorderlessButtonStyle(application, highContrastState);
        application.Resources["TitleBarDefaultButtonStyle"] = CreateTitleBarButtonStyle(
            (application.Resources["BorderlessButtonStyle"] as Style)!);
        application.Resources["TitleBarDefaultCloseButtonStyle"] = CreateCloseButtonStyle(
            (application.Resources["TitleBarDefaultButtonStyle"] as Style)!,
            highContrastState);

        application.Resources["DeemphasizedTextOpacity"] = highContrastState.IsHighContrast ? 1.0 : 0.7;
        SystemParameters.StaticPropertyChanged += (_, args) =>
        {
            if (args.PropertyName == nameof(SystemParameters.HighContrast))
            {
                void UpdateHighContrastResources()
                {
                    highContrastState.IsHighContrast = SystemParameters.HighContrast;
                    application.Resources["DeemphasizedTextOpacity"] = highContrastState.IsHighContrast ? 1.0 : 0.7;
                }

                if (application.Dispatcher.CheckAccess())
                {
                    UpdateHighContrastResources();
                }
                else
                {
                    application.Dispatcher.BeginInvoke(UpdateHighContrastResources);
                }
            }
        };
    }

    private static Style CreateBorderlessButtonStyle(Application application, HighContrastState highContrastState)
    {
        var cornerRadius = application.TryFindResource("ControlCornerRadius") is CornerRadius value
            ? value
            : new CornerRadius(4);
        var style = new Style(typeof(Button));
        style.Setters.Add(new Setter(FrameworkElement.MinWidthProperty, 48d));
        style.Setters.Add(new Setter(FrameworkElement.MinHeightProperty, 32d));
        style.Setters.Add(new Setter(Control.BackgroundProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.BorderBrushProperty, Brushes.Transparent));
        style.Setters.Add(new Setter(Control.ForegroundProperty,
            new DynamicResourceExtension("TextFillColorPrimaryBrush")));
        style.Setters.Add(new Setter(FrameworkElement.VerticalAlignmentProperty, VerticalAlignment.Top));
        style.Setters.Add(new Setter(Control.TemplateProperty, CreateButtonTemplate(cornerRadius)));
        style.Triggers.Add(new Trigger
        {
            Property = UIElement.IsMouseOverProperty,
            Value = true,
            Setters =
            {
                new Setter(Control.BackgroundProperty,
                    new DynamicResourceExtension("ControlAltFillColorTertiaryBrush"))
            }
        });
        style.Triggers.Add(new Trigger
        {
            Property = ButtonBase.IsPressedProperty,
            Value = true,
            Setters =
            {
                new Setter(Control.BackgroundProperty,
                    new DynamicResourceExtension("ControlAltFillColorQuarternaryBrush"))
            }
        });
        style.Triggers.Add(new Trigger
        {
            Property = UIElement.IsEnabledProperty,
            Value = false,
            Setters =
            {
                new Setter(Control.ForegroundProperty,
                    new DynamicResourceExtension("TextFillColorDisabledBrush"))
            }
        });
        style.Triggers.Add(CreateHighContrastHoverTrigger(highContrastState));
        return style;
    }

    private static ControlTemplate CreateButtonTemplate(CornerRadius cornerRadius)
    {
        var enclosingBorder = new FrameworkElementFactory(typeof(Border), "EnclosingBorder");
        enclosingBorder.SetBinding(Border.BackgroundProperty, TemplatedParentBinding(nameof(Control.Background)));
        enclosingBorder.SetBinding(Border.BorderBrushProperty, TemplatedParentBinding(nameof(Control.BorderBrush)));
        enclosingBorder.SetBinding(Border.BorderThicknessProperty, TemplatedParentBinding(nameof(Control.BorderThickness)));
        enclosingBorder.SetValue(Border.CornerRadiusProperty, cornerRadius);
        enclosingBorder.SetValue(UIElement.SnapsToDevicePixelsProperty, true);

        var contentPresenter = new FrameworkElementFactory(typeof(ContentPresenter));
        contentPresenter.SetBinding(ContentPresenter.HorizontalAlignmentProperty,
            TemplatedParentBinding(nameof(Control.HorizontalContentAlignment)));
        contentPresenter.SetBinding(ContentPresenter.VerticalAlignmentProperty,
            TemplatedParentBinding(nameof(Control.VerticalContentAlignment)));
        contentPresenter.SetBinding(ContentPresenter.SnapsToDevicePixelsProperty,
            TemplatedParentBinding(nameof(UIElement.SnapsToDevicePixels)));
        contentPresenter.SetValue(ContentPresenter.RecognizesAccessKeyProperty, true);
        enclosingBorder.AppendChild(contentPresenter);

        var template = new ControlTemplate(typeof(Button))
        {
            VisualTree = enclosingBorder
        };
        return template;
    }

    private static Style CreateTitleBarButtonStyle(Style borderlessButtonStyle)
    {
        var style = new Style(typeof(Button), borderlessButtonStyle);
        style.Setters.Add(new Setter(WindowChrome.IsHitTestVisibleInChromeProperty, true));
        style.Setters.Add(new Setter(Control.TemplateProperty, CreateButtonTemplate(default)));
        return style;
    }

    private static Style CreateCloseButtonStyle(Style titleBarButtonStyle, HighContrastState highContrastState)
    {
        var style = new Style(typeof(Button), titleBarButtonStyle);
        style.Triggers.Add(new Trigger
        {
            Property = UIElement.IsMouseOverProperty,
            Value = true,
            Setters =
            {
                new Setter(Control.BackgroundProperty, new SolidColorBrush(Color.FromRgb(0xC4, 0x2B, 0x1C))),
                new Setter(Control.ForegroundProperty, Brushes.White)
            }
        });
        style.Triggers.Add(CreateHighContrastHoverTrigger(highContrastState));
        return style;
    }

    private static MultiDataTrigger CreateHighContrastHoverTrigger(HighContrastState highContrastState)
    {
        var trigger = new MultiDataTrigger();
        trigger.Conditions.Add(new Condition(
            new Binding(nameof(HighContrastState.IsHighContrast)) { Source = highContrastState },
            true));
        trigger.Conditions.Add(new Condition(
            new Binding(nameof(UIElement.IsMouseOver)) { RelativeSource = new RelativeSource(RelativeSourceMode.Self) },
            true));
        trigger.Setters.Add(new Setter(Control.BackgroundProperty,
            new DynamicResourceExtension("SystemColorHighlightColorBrush")));
        trigger.Setters.Add(new Setter(Control.ForegroundProperty,
            new DynamicResourceExtension("SystemColorHighlightTextColorBrush")));
        return trigger;
    }

    private static Binding TemplatedParentBinding(string path) => new(path)
    {
        RelativeSource = new RelativeSource(RelativeSourceMode.TemplatedParent)
    };
    private sealed class HighContrastState : DependencyObject
    {
        public static readonly DependencyProperty IsHighContrastProperty = DependencyProperty.Register(
            nameof(IsHighContrast),
            typeof(bool),
            typeof(HighContrastState),
            new PropertyMetadata(false));

        public bool IsHighContrast
        {
            get => (bool)GetValue(IsHighContrastProperty);
            set => SetValue(IsHighContrastProperty, value);
        }
    }
}
