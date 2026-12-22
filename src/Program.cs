using System;
using System.IO;
using System.Linq;
using System.Net.Http;
using System.Windows;
using StreamTools.Core;
using StreamTools.Core.Theming;

namespace StreamTools;

internal static class Program
{
    [STAThread]
    private static void Main()
    {
        string folder = Path.Combine(Environment.GetFolderPath(Environment.SpecialFolder.LocalApplicationData),
            "MixItUp-StreamTools", "Data");
        void Log(string message)
        {
            try { File.AppendAllText(Path.Combine(folder, "errors.log"), $"{DateTimeOffset.Now:u} {message}\n"); }
            catch (IOException) { }
            catch (UnauthorizedAccessException) { }
        }

        try
        {
            Directory.CreateDirectory(folder);
            using var http = new HttpClient { Timeout = TimeSpan.FromSeconds(5) };
            var api = new MixItUpApi(http);
            var bridge = EventBridge.Create(folder, api, Log);
            bridge.StartAsync().GetAwaiter().GetResult();
            try
            {
                var app = new Application();
                ThemeEngine.Instance.Initialize(folder);
                var context = new ToolContext
                {
                    DataFolder = folder,
                    GetActions = api.GetCommands,
                    FindById = api.FindTwitchUser,
                    FindByLogin = api.FindTwitchUser,
                    LogError = Log
                };
                var modules = typeof(Program).Assembly.GetTypes()
                    .Where(t => typeof(IToolModule).IsAssignableFrom(t) && !t.IsAbstract)
                    .Select(t => (IToolModule)Activator.CreateInstance(t))
                    .OrderBy(m => m.Title, StringComparer.OrdinalIgnoreCase);
                app.Run(new StreamToolsWindow(context, modules));
            }
            finally
            {
                bridge.StopAsync().GetAwaiter().GetResult();
                bridge.DisposeAsync().AsTask().GetAwaiter().GetResult();
            }
        }
        catch (Exception ex)
        {
            Log(ex.ToString());
            MessageBox.Show(ex.GetBaseException().Message, "StreamTools", MessageBoxButton.OK, MessageBoxImage.Error);
        }
    }
}
