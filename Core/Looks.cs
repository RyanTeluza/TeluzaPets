using System;
using System.Collections.Generic;
using System.Linq;
using System.Windows.Media;
using TeluzaPets.UI;

namespace TeluzaPets.Core
{
    /// <summary>
    /// A colourway for a buddy. Every species ships a few; their spot patterns stack on top.
    /// </summary>
    public sealed class VariantDef
    {
        public string Id { get; set; } = "";
        public string Name { get; set; } = "";
        public string Body { get; set; } = "";
        /// <summary>darker shade of the body: ears, tail, hooves</summary>
        public string Accent { get; set; } = "";
        /// <summary>face patch / belly</summary>
        public string Belly { get; set; } = "";
        public string Blush { get; set; } = "";
        /// <summary>none | spots | stars | stripes | patch</summary>
        public string Pattern { get; set; } = "none";
    }

    /// <summary>
    /// Turns a species plus a colourway into the four colours the renderer needs,
    /// and remembers what the buddy's pattern should be.
    /// </summary>
    public static class Looks
    {
        /// <summary>The colourway every species gets for free.</summary>
        public static readonly VariantDef Natural = new() { Id = "natural", Name = "Classic", Pattern = "none" };

        public static readonly (string Id, string Name, string Pattern)[] All =
        {
            ("natural", "Classic", "none"),
            ("spot", "Spotted", "spots"),
            ("star", "Starlight", "stars"),
            ("stripe", "Striped", "stripes"),
            ("patch", "Patchwork", "patch"),
        };

        /// <summary>Body colours, matched to each species' own accent so the mood is kept.</summary>
        private static readonly (string Species, string[] Body, string[] Accent, string[] Belly, string[] Blush)[] Palettes =
        {
            ("mochi", new[] { "#8FE3C4", "#FFB3C7", "#FFE6A3", "#B6DCFF", "#CBC1FF" },
                      new[] { "#4FB493", "#E07A94", "#D9B44A", "#5F93C4", "#8674C4" },
                      new[] { "#E4FFF5", "#FFF0F5", "#FFF9E2", "#EFF8FF", "#F3F0FF" },
                      new[] { "#FF9FB2", "#FF8FA3", "#FFA6A6", "#FFB3C7", "#FFAFC6" }),
            ("neko", new[] { "#FFC49B", "#D9DEE6", "#4A4E58", "#FFE0B8", "#FFA8A0" },
                     new[] { "#E08D5F", "#8E97A6", "#23262E", "#D9A96A", "#D46A62" },
                     new[] { "#FFF0E0", "#F4F6FA", "#7A8090", "#FFF7EC", "#FFE9E4" },
                     new[] { "#FF8FA3", "#FFA6C9", "#FFB3C7", "#FFA6A6", "#FF8F8F" }),
            ("usagi", new[] { "#D4C2FF", "#F7C6D0", "#BFE7FF", "#FFF0C2", "#D8D8E6" },
                      new[] { "#8F7AD6", "#D4808F", "#6A9EC4", "#D0B25E", "#8A8AA0" },
                      new[] { "#F6EEFF", "#FFF2F5", "#F1FBFF", "#FFFBE9", "#F7F7FC" },
                      new[] { "#FFA6C9", "#FF9FB2", "#FFB3C7", "#FFC49B", "#FFAFC6" }),
            ("drago", new[] { "#7BD3A8", "#8FB4FF", "#FF9E8A", "#D8BCFF", "#F2DE8A" },
                      new[] { "#2E7D63", "#3D63A8", "#A8503C", "#6C4FA0", "#9C8434" },
                      new[] { "#E3FFD9", "#EEF4FF", "#FFEDE6", "#F7F0FF", "#FFFBEA" },
                      new[] { "#FFB08A", "#FFA6C9", "#FFC49B", "#FF9FB2", "#FFA6A6" }),
            ("piyo", new[] { "#FFE27A", "#9FE8FF", "#FF9FB2", "#B6E3A0", "#F2C69B" },
                     new[] { "#E8B93B", "#4A9FC4", "#D46A8E", "#5E9A52", "#C08A5A" },
                     new[] { "#FFF8D9", "#F2FDFF", "#FFF2F6", "#F1FDEC", "#FFF4E8" },
                     new[] { "#FFA6A6", "#FFC49B", "#FF9FB2", "#FFB08A", "#FFAFC6" }),
        };

        /// <summary>Species outside the built-in palette list fall back to their first four shades.</summary>
        public static (VariantDef Def, int Index) Pick(string speciesId, int index, SpeciesDef species)
        {
            var ids = All.Select(a => a.Id).ToArray();
            var pal = Palettes.FirstOrDefault(p => p.Species == speciesId);

            if (pal.Body == null)
            {
                pal = (speciesId,
                    new[] { species.Body, "#FFB3C7", "#B6DCFF", "#CBC1FF", "#D8D8E6" },
                    new[] { species.Accent, "#E07A94", "#5F93C4", "#8674C4", "#8A8AA0" },
                    new[] { species.Belly, "#FFF0F5", "#EFF8FF", "#F3F0FF", "#F7F7FC" },
                    new[] { species.Blush, "#FF8FA3", "#FFB3C7", "#FFAFC6", "#FF9FB2" });
            }

            int count = pal.Body.Length;
            index = ((index % count) + count) % count;
            // pattern follows the colourway index, so colour 2 is always the spotted one
            int p = ids.Length == 0 ? 0 : index % ids.Length;
            var def = new VariantDef
            {
                Id = All[p].Id,
                Name = All[p].Name,
                Body = pal.Body[index],
                Accent = pal.Accent[index],
                Belly = pal.Belly[index],
                Blush = pal.Blush[index],
                Pattern = All[p].Pattern
            };
            return (def, index);
        }

        /// <summary>Colourway index for an id. The first one is always the species' own colours.</summary>
        public static int VariantIndex(string speciesId, string variantId)
        {
            for (int i = 0; i < All.Length; i++)
                if (All[i].Id == variantId) return i;
            return 0;
        }

        public static string VariantName(string speciesId, string variantId)
        {
            var sp = GameData.SpeciesOf(speciesId);
            var (d, _) = Pick(speciesId, VariantIndex(speciesId, variantId), sp);
            return d.Name;
        }

        public static string RandomVariantId() => All[Random.Shared.Next(All.Length)].Id;

        /// <summary>Real colours for a species + variant pair.</summary>
        public static (Color Body, Color Accent, Color Belly, Color Blush, string Pattern) Resolve(string speciesId, string variantId)
        {
            var sp = GameData.SpeciesOf(speciesId);
            var (d, _) = Pick(speciesId, VariantIndex(speciesId, variantId), sp);
            Color body = ColorUtil.Parse(d.Body, ColorUtil.Parse(sp.Body));
            Color accent = ColorUtil.Parse(d.Accent, ColorUtil.Parse(sp.Accent));
            Color belly = ColorUtil.Parse(d.Belly, ColorUtil.Parse(sp.Belly));
            Color blush = ColorUtil.Parse(d.Blush, ColorUtil.Parse(sp.Blush));
            return (body, accent, belly, blush, d.Pattern);
        }

        public static IReadOnlyList<VariantDef> VariantsFor(string speciesId)
        {
            var sp = GameData.SpeciesOf(speciesId);
            var list = new List<VariantDef>();
            for (int i = 0; i < All.Length; i++)
            {
                var (d, _) = Pick(speciesId, i, sp);
                list.Add(d);
            }
            return list;
        }
    }
}
