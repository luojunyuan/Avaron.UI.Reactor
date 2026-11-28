using Avaron.UI.Reactor;
using System.Windows.Controls;
using System.Windows.Input;
using WPFGallery.Navigation;

namespace WPFGallery.Navigation
{
    public interface INavigationService
    {
        void Navigate(Type type, bool adjustFocus = true);
        void NavigateTo(Type type);
        void SetFrame(Frame frame);
        void NavigateBack();
        void NavigateForward();
        bool IsBackHistoryNonEmpty();
        event EventHandler<NavigatingEventArgs>? Navigating;
    }
}

namespace Avaron.UI.Reactor.Gallery
{
    internal sealed class GalleryPageViewModelStore
    {
        private readonly Dictionary<string, object> _items = new(StringComparer.Ordinal);
        private readonly Dictionary<string, object> _pages = new(StringComparer.Ordinal);
        private readonly Dictionary<string, Ref<FrameworkElement?>> _pageRoots = new(StringComparer.Ordinal);
        private static readonly HashSet<string> SingletonPageNames = ["IconsPage", "SettingsPage"];
        private readonly GalleryNavigationService _navigation = new();
        private string? _activePageName;
        private bool _focusPageOnNextLoad;
        private Page? _pendingFocusPage;
        private RoutedEventHandler? _pendingFocusHandler;

        public void SetNavigation(
            Action<Type, bool> navigate,
            Action navigateBack,
            Action navigateForward,
            Func<bool> canNavigateBack,
            Func<bool> canNavigateForward)
        {
            _navigation.Configure(navigate, navigateBack, navigateForward, canNavigateBack, canNavigateForward);
        }

        public void SetActivePage(string pageName)
        {
            if (StringComparer.Ordinal.Equals(_activePageName, pageName))
            {
                return;
            }

            CancelPendingFocus();
            _activePageName = pageName;

            foreach (var cachedPageName in _pages.Keys.ToArray())
            {
                if (!StringComparer.Ordinal.Equals(cachedPageName, pageName) && !SingletonPageNames.Contains(cachedPageName))
                {
                    _pages.Remove(cachedPageName);
                }
            }

            foreach (var cachedPageName in _items.Keys.ToArray())
            {
                if (!StringComparer.Ordinal.Equals(cachedPageName, pageName) && !SingletonPageNames.Contains(cachedPageName))
                {
                    _items.Remove(cachedPageName);
                }
            }
        }

        public void RequestPageFocus(bool shouldFocus)
        {
            _focusPageOnNextLoad = shouldFocus;
            if (!shouldFocus)
            {
                CancelPendingFocus();
            }
        }

        public object? Get(string pageName)
        {
            if (_items.TryGetValue(pageName, out var existing))
            {
                return existing;
            }

            var typeName = pageName + "ViewModel";
            var type = typeof(GalleryPageViewModelStore).Assembly.GetTypes()
                .FirstOrDefault(candidate => StringComparer.Ordinal.Equals(candidate.Name, typeName));
            if (type is null)
            {
                return null;
            }

            var navigationConstructor = type.GetConstructor([typeof(INavigationService)]);
            var parameterlessConstructor = type.GetConstructor(Type.EmptyTypes);
            var viewModel = navigationConstructor is not null
                ? navigationConstructor.Invoke([_navigation])
                : parameterlessConstructor?.Invoke(null);
            if (viewModel is null)
            {
                throw new InvalidOperationException($"Gallery ViewModel '{type.FullName}' has no supported constructor.");
            }

            _items.Add(pageName, viewModel);
            return viewModel;
        }

        public object GetPage(string pageName)
        {
            if (_pages.TryGetValue(pageName, out var existing))
            {
                ApplyRequestedFocus(existing);
                return existing;
            }

            var assembly = typeof(GalleryPageViewModelStore).Assembly;
            var type = assembly.GetTypes()
                .Where(candidate => StringComparer.Ordinal.Equals(candidate.Name, pageName) &&
                    typeof(Page).IsAssignableFrom(candidate))
                .SingleOrDefault() ??
                throw new InvalidOperationException($"Gallery source view '{pageName}' was not compiled.");
            var viewModel = Get(pageName);
            object? page = null;
            foreach (var constructor in type.GetConstructors().OrderByDescending(static item => item.GetParameters().Length))
            {
                var parameters = constructor.GetParameters();
                if (parameters.Length == 0)
                {
                    page = constructor.Invoke(null);
                    break;
                }

                if (parameters.Length == 1 && viewModel is not null && parameters[0].ParameterType.IsInstanceOfType(viewModel))
                {
                    page = constructor.Invoke([viewModel]);
                    break;
                }
            }

            if (page is null)
            {
                throw new InvalidOperationException($"Gallery source view '{type.FullName}' has no supported constructor.");
            }

            if (page is FrameworkElement frameworkElement)
            {
                frameworkElement.DataContext = page;
            }

            _pages.Add(pageName, page);
            ApplyRequestedFocus(page);
            return page;
        }

        private void ApplyRequestedFocus(object page)
        {
            if (!_focusPageOnNextLoad)
            {
                return;
            }

            _focusPageOnNextLoad = false;
            if (page is not Page galleryPage)
            {
                return;
            }

            if (galleryPage.IsLoaded)
            {
                MoveFocusToPage(galleryPage);
                return;
            }

            RoutedEventHandler onLoaded = null!;
            onLoaded = (_, _) =>
            {
                galleryPage.Loaded -= onLoaded;
                _pendingFocusPage = null;
                _pendingFocusHandler = null;
                MoveFocusToPage(galleryPage);
            };

            _pendingFocusPage = galleryPage;
            _pendingFocusHandler = onLoaded;
            galleryPage.Loaded += onLoaded;
        }

        private void CancelPendingFocus()
        {
            if (_pendingFocusPage is not null && _pendingFocusHandler is not null)
            {
                _pendingFocusPage.Loaded -= _pendingFocusHandler;
            }

            _pendingFocusPage = null;
            _pendingFocusHandler = null;
        }

        private static void MoveFocusToPage(Page page) =>
            page.MoveFocus(new TraversalRequest(FocusNavigationDirection.First));

        public Ref<FrameworkElement?> GetPageRootRef(string pageName)
        {
            if (!_pageRoots.TryGetValue(pageName, out var rootRef))
            {
                rootRef = new Ref<FrameworkElement?>(null);
                _pageRoots.Add(pageName, rootRef);
            }

            return rootRef;
        }
    }

    internal sealed class GalleryNavigationService : INavigationService
    {
        private Action<Type, bool>? _navigate;
        private Action? _navigateBack;
        private Action? _navigateForward;
        private Func<bool>? _canNavigateBack;
        private Func<bool>? _canNavigateForward;

        public event EventHandler<NavigatingEventArgs>? Navigating;

        public void Configure(
            Action<Type, bool> navigate,
            Action navigateBack,
            Action navigateForward,
            Func<bool> canNavigateBack,
            Func<bool> canNavigateForward)
        {
            _navigate = navigate;
            _navigateBack = navigateBack;
            _navigateForward = navigateForward;
            _canNavigateBack = canNavigateBack;
            _canNavigateForward = canNavigateForward;
        }

        public void Navigate(Type type, bool adjustFocus = true) => _navigate?.Invoke(type, adjustFocus);

        public void NavigateTo(Type type)
        {
            Navigating?.Invoke(this, new NavigatingEventArgs(type));
            _navigate?.Invoke(type, true);
        }

        public void SetFrame(Frame frame) => _ = frame;

        public void NavigateBack() => _navigateBack?.Invoke();

        public void NavigateForward() => _navigateForward?.Invoke();

        public bool IsBackHistoryNonEmpty() => _canNavigateBack?.Invoke() ?? false;
    }
}
