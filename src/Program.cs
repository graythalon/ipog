using System;
using System.Windows;

namespace Weepogs
{
    public class Program
    {
        [STAThread]
        public static void Main(string[] args)
        {
            try
            {
                Application app = new Application();
                MainWindow window = new MainWindow();
                app.Run(window);
            }
            catch (Exception ex)
            {
                MessageBox.Show("Fatal error occurred: " + ex.Message, "weepogs Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
