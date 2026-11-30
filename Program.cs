using FinalProjectFleetLink.Helpers;
using FinalProjectFleetLink.UI;

namespace FinalProjectFleetLink
{
    internal static class Program
    {
        /// <summary>
        ///  The main entry point for the application.
        /// </summary>
        [STAThread]
        static async Task Main()
        {
            ApplicationConfiguration.Initialize();
            Application.SetUnhandledExceptionMode(UnhandledExceptionMode.CatchException);

            Application.ThreadException += (_, e) =>
            {
                ExceptionHelper.Log(e.Exception, "Application.ThreadException");
                Ui.Error(ExceptionHelper.GenericFriendlyMessage, "Unexpected Error");
            };

            AppDomain.CurrentDomain.UnhandledException += (_, e) =>
            {
                var ex = e.ExceptionObject as Exception;
                ExceptionHelper.Log(ex, "AppDomain.UnhandledException");
                MessageBox.Show(
                    ExceptionHelper.GenericFriendlyMessage,
                    "Unexpected Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
            };

            TaskScheduler.UnobservedTaskException += (_, e) =>
            {
                ExceptionHelper.Log(e.Exception, "TaskScheduler.UnobservedTaskException");
                e.SetObserved();
            };

            try
            {
                await DatabaseSeeder.SeedAsync();
            }
            catch (Exception ex)
            {
                ExceptionHelper.Log(ex, "Startup");
                MessageBox.Show(
                    "FleetLink could not initialize the database:\n" + ExceptionHelper.ToFriendlyMessage(ex),
                    "Startup Error",
                    MessageBoxButtons.OK,
                    MessageBoxIcon.Error);
                return;
            }

            Application.Run(new Forms.NewLoginForm());
        }
    }
}
