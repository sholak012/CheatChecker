using System;
using System.Windows;
using System.Windows.Threading;

// ИСПРАВЛЕНИЕ: Явно указываем, что используем MessageBox из WPF
using MessageBox = System.Windows.MessageBox;

namespace CheatChecker
{
    public partial class App : System.Windows.Application
    {
        public App()
        {
            // Ловим ошибки в UI потоке
            this.DispatcherUnhandledException += App_DispatcherUnhandledException;
            // Ловим ошибки в фоновых потоках
            AppDomain.CurrentDomain.UnhandledException += CurrentDomain_UnhandledException;
        }

        private void App_DispatcherUnhandledException(object sender, DispatcherUnhandledExceptionEventArgs e)
        {
            MessageBox.Show($"Критическая ошибка UI:\n{e.Exception.Message}\n\n{e.Exception.StackTrace}", 
                            "Ошибка", MessageBoxButton.OK, MessageBoxImage.Error);
            e.Handled = true; // Пытаемся не закрывать приложение
        }

        private void CurrentDomain_UnhandledException(object sender, UnhandledExceptionEventArgs e)
        {
            var ex = e.ExceptionObject as Exception;
            MessageBox.Show($"Критическая системная ошибка:\n{ex?.Message}\n\n{ex?.StackTrace}", 
                            "Fatal Error", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}