using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Text.Json;

namespace TeluzaPets.Core
{
    internal sealed class ModFile
    {
        public string Name { get; set; } = "";
        public List<ItemDef>? Foods { get; set; }
        public List<ItemDef>? Toys { get; set; }
        public List<ItemDef>? Care { get; set; }
        public Dictionary<string, SpeciesDef>? Species { get; set; }
    }

    public static class ModLoader
    {
        public static readonly List<string> Summary = new();
        public static int LoadedFiles { get; private set; }
        public static int AddedItems { get; private set; }
        public static int AddedSpecies { get; private set; }

        private static readonly JsonSerializerOptions Options = new()
        {
            PropertyNameCaseInsensitive = true,
            AllowTrailingCommas = true,
            ReadCommentHandling = JsonCommentHandling.Skip
        };

        public static void ApplyAll()
        {
            Summary.Clear();
            LoadedFiles = 0;
            AddedItems = 0;
            AddedSpecies = 0;

            foreach (var dir in new[] { SaveManager.BundledModsDir, SaveManager.ModsDir })
            {
                if (!Directory.Exists(dir)) continue;
                foreach (var path in Directory.GetFiles(dir, "*.json").OrderBy(p => p))
                {
                    TryLoad(path);
                }
            }

            if (Summary.Count == 0) Summary.Add("No mods found. Drop a .json file in the mods folder.");
        }

        private static void TryLoad(string path)
        {
            try
            {
                var mod = JsonSerializer.Deserialize<ModFile>(File.ReadAllText(path), Options);
                if (mod == null) return;

                int items = 0;
                items += MergeItems(mod.Foods, ItemKind.Food);
                items += MergeItems(mod.Toys, ItemKind.Toy);
                items += MergeItems(mod.Care, ItemKind.Care);

                int species = 0;
                if (mod.Species != null)
                {
                    foreach (var kv in mod.Species)
                    {
                        if (string.IsNullOrWhiteSpace(kv.Key) || GameData.Species.ContainsKey(kv.Key)) continue;
                        var def = kv.Value ?? new SpeciesDef();
                        def.Id = kv.Key;
                        if (string.IsNullOrWhiteSpace(def.Name)) def.Name = kv.Key;
                        if (string.IsNullOrWhiteSpace(def.Ears)) def.Ears = "round";
                        if (string.IsNullOrWhiteSpace(def.Tail)) def.Tail = "puff";
                        GameData.Species[kv.Key] = def;
                        species++;
                    }
                }

                LoadedFiles++;
                AddedItems += items;
                AddedSpecies += species;
                Summary.Add($"{(string.IsNullOrWhiteSpace(mod.Name) ? Path.GetFileName(path) : mod.Name)} — +{items} item(s), +{species} species");
            }
            catch (Exception ex)
            {
                Summary.Add($"FAILED {Path.GetFileName(path)}: {ex.Message}");
                SaveManager.Log("Mod load failed (" + path + "): " + ex);
            }
        }

        private static int MergeItems(List<ItemDef>? list, ItemKind kind)
        {
            if (list == null) return 0;
            int added = 0;
            foreach (var item in list)
            {
                if (item == null || string.IsNullOrWhiteSpace(item.Id)) continue;
                if (GameData.Items.Any(i => i.Id == item.Id)) continue;
                item.Kind = kind;
                if (string.IsNullOrWhiteSpace(item.Name)) item.Name = item.Id;
                if (string.IsNullOrWhiteSpace(item.Icon)) item.Icon = "\u25CF";
                if (string.IsNullOrWhiteSpace(item.Color)) item.Color = "#7FE7B7";
                GameData.Items.Add(item);
                added++;
            }
            return added;
        }
    }
}