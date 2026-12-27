namespace Avaron.UI.Reactor.Hooks;

/// <summary>Namespace-compatible alias for the WPF focus registration manager.</summary>
public class FocusManager : global::Avaron.UI.Reactor.FocusManager
{
    public new IReadOnlyList<string> Fields => base.Fields;
    public new void Clear() => base.Clear();
    public new void FocusField(string fieldName) => base.FocusField(fieldName);
    public new void FocusFirst(IReadOnlyList<string> fieldNames) => base.FocusFirst(fieldNames);
    public new void FocusNext(string? currentField = null) => base.FocusNext(currentField);
    public new void FocusPrevious(string? currentField = null) => base.FocusPrevious(currentField);
    public new bool IsFirstField(string fieldName) => base.IsFirstField(fieldName);
    public new bool IsLastField(string fieldName) => base.IsLastField(fieldName);
    public new void Register(string fieldName) => base.Register(fieldName);
    public void SetControl(string fieldName, System.Windows.Controls.Control control) =>
        base.SetControl(fieldName, control);
    public new void SetSubmitHandler(Action handler) => base.SetSubmitHandler(handler);
}
