using System;

namespace Avaron.UI.Reactor.Hosting;

/// <summary>Marks a member that must be used on the owning WPF dispatcher.</summary>
[AttributeUsage(AttributeTargets.Method | AttributeTargets.Property, Inherited = false)]
public sealed class UIThreadOnlyAttribute : Attribute
{
}
