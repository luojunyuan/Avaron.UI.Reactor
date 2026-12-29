using System.Windows.Input;

namespace Compatibility;

internal static class ReviewCommandInterop
{
    private sealed class TrackingCommand : ICommand
    {
        internal bool Enabled = true;
        internal int Subscriptions;
        internal List<string> Calls { get; } = [];
        public event EventHandler? CanExecuteChanged
        {
            add => Subscriptions++;
            remove => Subscriptions--;
        }
        public bool CanExecute(object? parameter)
        {
            Calls.Add("can:" + (parameter ?? "null"));
            return Enabled;
        }
        public void Execute(object? parameter) => Calls.Add("run:" + (parameter ?? "null"));
    }

    internal static string[] Observe()
    {
        var command = new TrackingCommand();
        var plain = Interop.FromCommand(command, "Save", description: "detail", parameter: 7);
        command.Enabled = false;
        var disabled = Interop.FromCommand(command, "Save");
        var typed = Interop.FromCommand<string>(command, "Open", description: "typed");
        var values = new List<string>
        {
            "plain:" + plain.Label + "/" + plain.Description + "/" + plain.CanExecute + "/" + plain.IsEnabled,
            "disabled:" + disabled.CanExecute + "/" + disabled.IsEnabled,
            "typed:" + typed.Label + "/" + typed.Description + "/" + typed.CanExecute + "/" + typed.IsEnabled
        };
        plain.Execute!();
        typed.Execute!("file");
        values.Add("calls:" + string.Join(",", command.Calls) + "/subscriptions:" + command.Subscriptions);
        return values.ToArray();
    }
}
