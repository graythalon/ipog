using System;
using System.Windows;

namespace PodFlow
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
                MessageBox.Show("Fatal error occurred: " + ex.Message, "PodFlow Error", MessageBoxButton.OK, MessageBoxImage.Error);
            }
        }
    }
}
