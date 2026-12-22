using System.Windows;
using StreamTools.Core;

namespace StreamTools.Modules.EarningsTracker
{
    public sealed class EarningsTrackerModule : IToolModule
    {
        public ModuleManifest Manifest { get; } = ModuleManifest.LoadFor(typeof(EarningsTrackerModule));
        public string Title => Manifest.Name ?? "Earnings Tracker";
        public FrameworkElement CreateView(ToolContext context) => new EarningsTrackerView(context);
    }
}
