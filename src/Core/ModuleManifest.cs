using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Reflection;
using Newtonsoft.Json;

namespace StreamTools.Core
{
    public sealed class ModuleManifest
    {
        [JsonProperty("name")]
        public string Name { get; set; }

        [JsonProperty("version")]
        public string Version { get; set; }

        [JsonProperty("author")]
        public string Author { get; set; }

        [JsonProperty("collaborators")]
        public List<string> Collaborators { get; set; } = new List<string>();

        /// <summary>Optional short description displayed in the StreamTools page header.</summary>
        [JsonProperty("description")]
        public string Description { get; set; }

        /// <summary>Optional Segoe MDL2 Assets glyph (e.g., "\uE72E") shown in the navigation sidebar.</summary>
        [JsonProperty("icon")]
        public string Icon { get; set; }

        public static ModuleManifest LoadFor(Type moduleType, string moduleFolder = null)
        {
            if (moduleType == null)
                throw new ArgumentNullException(nameof(moduleType));

            var asm = moduleType.Assembly;
            var resourceNames = asm.GetManifestResourceNames();

            string matchedResource = FindResourceName(asm, resourceNames, moduleType, moduleFolder);

            if (matchedResource != null)
            {
                using (var stream = asm.GetManifestResourceStream(matchedResource))
                {
                    if (stream != null)
                    {
                        using (var reader = new StreamReader(stream))
                        {
                            var manifest = JsonConvert.DeserializeObject<ModuleManifest>(reader.ReadToEnd());
                            if (manifest != null)
                            {
                                if (manifest.Collaborators == null)
                                    manifest.Collaborators = new List<string>();
                                return manifest;
                            }
                        }
                    }
                }
            }

            return new ModuleManifest { Name = moduleType.Name, Version = "0.0" };
        }

        private static string FindResourceName(
            Assembly asm,
            string[] resourceNames,
            Type moduleType,
            string moduleFolder)
        {
            if (!string.IsNullOrEmpty(moduleType.Namespace))
            {
                var exact = moduleType.Namespace + ".manifest.json";
                var exactMatch = resourceNames.FirstOrDefault(r =>
                    string.Equals(r, exact, StringComparison.OrdinalIgnoreCase));
                if (exactMatch != null)
                    return exactMatch;
            }

            var metadataEntries = asm.GetCustomAttributes<AssemblyMetadataAttribute>()
                .Where(a => a.Key != null && a.Key.StartsWith("ModuleManifest:", StringComparison.OrdinalIgnoreCase))
                .Select(a => new
                {
                    Folder = a.Key.Substring("ModuleManifest:".Length).Trim('\\', '/'),
                    Resource = a.Value
                })
                .ToList();

            if (!string.IsNullOrWhiteSpace(moduleFolder))
            {
                var normalizedFolder = moduleFolder.Trim('\\', '/');
                var byExplicitFolder = metadataEntries.FirstOrDefault(e =>
                    string.Equals(e.Folder, normalizedFolder, StringComparison.OrdinalIgnoreCase));
                if (byExplicitFolder != null)
                {
                    var matched = resourceNames.FirstOrDefault(r =>
                        string.Equals(r, byExplicitFolder.Resource, StringComparison.OrdinalIgnoreCase));
                    if (matched != null)
                        return matched;
                }

                var explicitSuffix = "." + normalizedFolder + ".manifest.json";
                var byExplicitSuffix = resourceNames.FirstOrDefault(r =>
                    r.Replace('\\', '.').Replace('/', '.').EndsWith(explicitSuffix, StringComparison.OrdinalIgnoreCase));
                if (byExplicitSuffix != null)
                    return byExplicitSuffix;
            }

            var candidates = GetCandidateNames(moduleType);
            foreach (var candidate in candidates)
            {
                var byMetadata = metadataEntries.FirstOrDefault(e =>
                    string.Equals(e.Folder, candidate, StringComparison.OrdinalIgnoreCase));
                if (byMetadata != null)
                {
                    var matched = resourceNames.FirstOrDefault(r =>
                        string.Equals(r, byMetadata.Resource, StringComparison.OrdinalIgnoreCase));
                    if (matched != null)
                        return matched;
                }

                var suffix = "." + candidate + ".manifest.json";
                var bySuffix = resourceNames.FirstOrDefault(r =>
                    r.Replace('\\', '.').Replace('/', '.').EndsWith(suffix, StringComparison.OrdinalIgnoreCase));
                if (bySuffix != null)
                    return bySuffix;
            }

            return null;
        }

        private static IEnumerable<string> GetCandidateNames(Type moduleType)
        {
            var seen = new HashSet<string>(StringComparer.OrdinalIgnoreCase);

            if (!string.IsNullOrEmpty(moduleType.Namespace))
            {
                var lastSegment = moduleType.Namespace.Split('.').LastOrDefault();
                if (!string.IsNullOrWhiteSpace(lastSegment) && seen.Add(lastSegment))
                    yield return lastSegment;
            }

            var className = moduleType.Name;
            foreach (var suffix in new[] { "Module", "ToolModule", "Plugin" })
            {
                if (className.Length > suffix.Length &&
                    className.EndsWith(suffix, StringComparison.OrdinalIgnoreCase))
                {
                    var trimmed = className.Substring(0, className.Length - suffix.Length);
                    if (seen.Add(trimmed))
                        yield return trimmed;
                }
            }

            if (seen.Add(className))
                yield return className;
        }
    }
}