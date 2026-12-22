using System.Windows;
using StreamTools.Core;

namespace StreamTools.Modules.AutoShoutouts
{
    public sealed class AutoShoutoutsModule : IToolModule
    {
        public ModuleManifest Manifest { get; } = ModuleManifest.LoadFor(typeof(AutoShoutoutsModule));
        public string Title => Manifest.Name ?? "Auto Shoutouts";
        public FrameworkElement CreateView(ToolContext context) => new AutoShoutoutsView(context);
    }
}
