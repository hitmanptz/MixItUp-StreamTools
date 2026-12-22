using System.Collections.Generic;

namespace StreamTools.Modules.ActionPaywall;

public record DiscoveredAction(string Id, string Name, string Group, string TriggersLabel, string WiringLabel);
public record ActionCatalogResult(List<DiscoveredAction> Actions, string Warning);
