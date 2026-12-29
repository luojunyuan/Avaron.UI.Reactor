using System.Reflection;
using System.Windows;
using System.Windows.Markup;

namespace Avaron.UI.Reactor.Hosting;

public interface IXamlType
{
    Type UnderlyingType { get; }
    string FullName { get; }
    object ActivateInstance();
}

public readonly record struct XmlnsDefinition(string XmlNamespace, string Namespace);

public interface IXamlMetadataProvider
{
    IXamlType? GetXamlType(Type type);
    IXamlType? GetXamlType(string fullName);
    XmlnsDefinition[] GetXmlnsDefinitions();
}

/// <summary>Control lookup in one WPF assembly. Activate on the owning UI thread.</summary>
public sealed class XamlMetaDataProvider : IXamlMetadataProvider
{
    private sealed record ControlType(Type UnderlyingType) : IXamlType
    {
        public string FullName => UnderlyingType.FullName!;
        public object ActivateInstance() => Activator.CreateInstance(UnderlyingType)!;
    }

    private readonly Assembly _assembly;
    public XamlMetaDataProvider() : this(typeof(ReactorApp).Assembly) { }
    public XamlMetaDataProvider(Assembly assembly) => _assembly = assembly ?? throw new ArgumentNullException(nameof(assembly));
    public IXamlType? GetXamlType(Type type)
    {
        ArgumentNullException.ThrowIfNull(type);
        return type.Assembly == _assembly && type.IsVisible && !type.IsAbstract && !type.ContainsGenericParameters &&
            typeof(DependencyObject).IsAssignableFrom(type) && type.GetConstructor(Type.EmptyTypes) != null
            ? new ControlType(type) : null;
    }
    public IXamlType? GetXamlType(string fullName)
    {
        ArgumentException.ThrowIfNullOrWhiteSpace(fullName);
        return _assembly.GetType(fullName) is { } type ? GetXamlType(type) : null;
    }
    public XmlnsDefinition[] GetXmlnsDefinitions() => _assembly.GetCustomAttributes<XmlnsDefinitionAttribute>()
        .Select(x => new XmlnsDefinition(x.XmlNamespace, x.ClrNamespace)).ToArray();
}

public static partial class ReactorApp
{
    private static readonly object ProviderLock = new();
    private static IXamlMetadataProvider[] _providers = [];
    internal static IXamlMetadataProvider[] Providers => Volatile.Read(ref _providers);

    public static void RegisterControlAssembly(IXamlMetadataProvider provider)
    {
        ArgumentNullException.ThrowIfNull(provider);
        lock (ProviderLock)
        {
            if (Array.IndexOf(_providers, provider) < 0)
                Volatile.Write(ref _providers, [.. _providers, provider]);
        }
    }

    public static void RegisterControlAssembly(Assembly assembly)
    {
        if (!TryRegisterControlAssembly(assembly))
            throw new InvalidOperationException($"No IXamlMetadataProvider found in {assembly.GetName().Name}.");
    }

    public static bool TryRegisterControlAssembly(Assembly assembly)
    {
        ArgumentNullException.ThrowIfNull(assembly);
        var type = assembly.GetExportedTypes().FirstOrDefault(t =>
            typeof(IXamlMetadataProvider).IsAssignableFrom(t) && !typeof(Application).IsAssignableFrom(t) &&
            !t.IsAbstract && !t.ContainsGenericParameters && t.GetConstructor(Type.EmptyTypes) != null);
        if (type is null) return false;
        if (Providers.Any(p => p.GetType() == type)) return true;
        var instance = (IXamlMetadataProvider)Activator.CreateInstance(type)!;
        lock (ProviderLock)
        {
            if (!_providers.Any(p => p.GetType() == type)) RegisterControlAssembly(instance);
        }
        return true;
    }
}

public partial class ReactorApplication : IXamlMetadataProvider, IComponentConnector
{
    private readonly XamlMetaDataProvider _core = new();
    private bool _initialized;
    public void InitializeComponent()
    {
        VerifyAccess();
        if (_initialized) return;
        if (Assembly.GetEntryAssembly() is { } host) ReactorApp.TryRegisterControlAssembly(host);
        _initialized = true;
    }

    private IEnumerable<IXamlMetadataProvider> Extensions => ReactorApp.Providers.Where(p => !ReferenceEquals(p, this));
    public IXamlType? GetXamlType(Type type) => _core.GetXamlType(type) ??
        Extensions.Select(p => p.GetXamlType(type)).FirstOrDefault(t => t != null);
    public IXamlType? GetXamlType(string fullName) => _core.GetXamlType(fullName) ??
        Extensions.Select(p => p.GetXamlType(fullName)).FirstOrDefault(t => t != null);
    public XmlnsDefinition[] GetXmlnsDefinitions() => _core.GetXmlnsDefinitions()
        .Concat(Extensions.SelectMany(p => p.GetXmlnsDefinitions())).Distinct().ToArray();

    public IComponentConnector? GetBindingConnector(int connectionId, object target)
    {
        ArgumentNullException.ThrowIfNull(target);
        var connector = target as IComponentConnector ?? (target as FrameworkElement)?.TemplatedParent as IComponentConnector;
        return ReferenceEquals(connector, this) ? null : connector;
    }
    public void Connect(int connectionId, object target)
    {
        var connector = GetBindingConnector(connectionId, target)
            ?? throw new InvalidOperationException($"No WPF component connector for connection {connectionId}.");
        connector.Connect(connectionId, target);
    }
}
