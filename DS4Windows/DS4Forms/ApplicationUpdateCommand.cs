using System;
using System.Threading.Tasks;
using System.Windows.Input;

namespace DS4WinWPF.DS4Forms;

// Settings, About and the startup check share a single UI-thread command.
// Both buttons stay disabled until the result dialog has closed.
internal sealed class ApplicationUpdateCommand(Func<bool, Task> check, bool isPortableLab) : ICommand
{
    private bool running;

    public bool IsPortableLab { get; } = isPortableLab;
    public event EventHandler CanExecuteChanged;
    public bool CanExecute(object parameter) => !IsPortableLab && !running;
    public async void Execute(object parameter) => await RunAsync(showResult: true);

    internal async Task RunAsync(bool showResult)
    {
        if (!CanExecute(null)) return;
        running = true;
        CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        try
        {
            await check(showResult);
        }
        finally
        {
            running = false;
            CanExecuteChanged?.Invoke(this, EventArgs.Empty);
        }
    }
}
