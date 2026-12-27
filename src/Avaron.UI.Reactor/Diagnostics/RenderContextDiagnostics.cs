using System.Globalization;
using System.Text.Json;
using Avaron.UI.Reactor.Core.Diagnostics;

namespace Avaron.UI.Reactor;

public sealed partial class RenderContext
{
    internal ComponentSnapshot Describe(string name, bool isRoot, object? props)
    {
        var propertyValues = new List<DiagnosticValue>();
        if (props is not null)
        {
            foreach (var property in props.GetType().GetProperties())
            {
                if (property.GetMethod is not { IsStatic: false } || property.GetIndexParameters().Length != 0)
                    continue;
                string value;
                try { value = DiagnosticText(property.GetValue(props)); }
                catch (System.Reflection.TargetInvocationException) { value = "<unavailable>"; }
                propertyValues.Add(new(propertyValues.Count, property.Name, "Prop", property.PropertyType.Name, value, false, false));
            }
        }

        var state = new List<DiagnosticValue>();
        var contexts = new List<DiagnosticValue>();
        for (var i = 0; i < _slots.Count; i++)
        {
            if (_slots[i] is IDiagnosticState live)
                state.Add(new(i, $"state[{i}]", "State", live.Type.Name, DiagnosticText(live.BoxedValue), true, false));
            else if (_slots[i] is ContextSlot { Key: { } key })
            {
                var value = _contextValues.TryGetValue(key, out var provided)
                    ? provided : key.GetType().GetProperty("DefaultValue")?.GetValue(key);
                contexts.Add(new(i, $"context[{i}]", "Context", key.GetType().GetGenericArguments()[0].Name,
                    DiagnosticText(value), false, false));
            }
        }
        return new(name, "Component", isRoot, propertyValues, state, contexts);
    }

    internal static string DiagnosticText(object? value) => value switch
    {
        null => "null",
        string text => text,
        IFormattable formatted => formatted.ToString(null, CultureInfo.InvariantCulture),
        _ => value.ToString() ?? string.Empty
    };

    internal bool TrySetDiagnosticState(int index, string text, out string? error)
    {
        if (_isDisposed || (uint)index >= (uint)_slots.Count || _slots[index] is not IDiagnosticState state)
        {
            error = "hook is not editable state";
            return false;
        }
        try
        {
            state.BoxedValue = state.Type == typeof(string) ? text : JsonSerializer.Deserialize(text, state.Type);
        }
        catch (Exception failure) when (failure is JsonException or NotSupportedException or InvalidCastException)
        {
            error = failure.Message;
            return false;
        }
        error = null;
        return RequestDiagnosticRender();
    }

    internal bool RequestDiagnosticRender()
    {
        if (_isDisposed) return false;
        requestRender();
        return true;
    }

}
