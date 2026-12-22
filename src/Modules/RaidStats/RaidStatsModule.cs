using System.Windows;
using StreamTools.Core;

namespace StreamTools.Modules.RaidStats
{
    public sealed class RaidStatsModule : IToolModule
    {
        public ModuleManifest Manifest { get; } = ModuleManifest.LoadFor(typeof(RaidStatsModule));
        public string Title => Manifest.Name ?? "Raid stats (private)";
        public FrameworkElement CreateView(ToolContext context) => new RaidStatsView(context);
    }
}
