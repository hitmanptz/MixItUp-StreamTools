using System.Windows;

namespace StreamTools.Core
{
    public interface IToolModule
    {
        ModuleManifest Manifest { get; }
        string Title { get; }
        FrameworkElement CreateView(ToolContext context);
    }
}
