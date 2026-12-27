using System.Windows;
using System.Windows.Threading;

namespace Diablo1Trainer;

public partial class App : Application
{
    public App()
    {
        DispatcherUnhandledException += OnDispatcherUnhandledException;
    }

    private void OnDispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
    {
        MessageBox.Show(
            $"오류가 발생했습니다:\n{e.Exception.Message}\n\n{e.Exception.StackTrace}",
            "Diablo1Trainer 오류",
            MessageBoxButton.OK,
            MessageBoxImage.Error);
        e.Handled = true;
    }
}
