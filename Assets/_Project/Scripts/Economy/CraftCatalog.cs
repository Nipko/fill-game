#nullable enable
using System;
using System.Collections.Generic;

namespace AF.Economy
{
    /// <summary>Categoría de cosmético comprable con semillas en «Artesanías» (T11; sin efecto jugable).</summary>
    public enum CraftCategory
    {
        /// <summary>Adornos para la canoa de Capi en el Mapa del río v2.</summary>
        CanoeOrnament = 0,

        /// <summary>Tapas de sellado alternativas para las cuias.</summary>
        SealLid = 1,

        // Los marcos de avatar (frame_gold_river 4.000 y frame_emerald_canopy 5.500) salieron del catálogo el 2026-11-29:
        // «Tu avatar» solo sabe poner los marcos de país (AvatarFrames) y el jugador pagaba por nada. Vuelven con una decisión.
    }

    /// <summary>Artículo cosmético de «Artesanías» (T11).</summary>
    public readonly struct CraftItem
    {
        public CraftItem(string id, CraftCategory category, int priceSeeds)
        {
            Id = id ?? throw new ArgumentNullException(nameof(id));
            Category = category;
            PriceSeeds = priceSeeds;
        }

        public string Id { get; }
        public CraftCategory Category { get; }
        public int PriceSeeds { get; }
    }

    /// <summary>Progreso unificado de un mundo en el Cuaderno de Expedición (T11).</summary>
    public readonly struct ExpeditionWorldProgress
    {
        public ExpeditionWorldProgress(int world, int collected, int total, string completionRewardId)
        {
            World = world;
            Collected = collected < 0 ? 0 : collected > total ? total : collected;
            Total = total < 0 ? 0 : total;
            CompletionRewardId = completionRewardId ?? string.Empty;
        }

        public int World { get; }
        public int Collected { get; }
        public int Total { get; }
        public string CompletionRewardId { get; }
        public bool Completed => Total > 0 && Collected >= Total;
        public float Ratio => Total <= 0 ? 0f : Collected / (float)Total;
    }

    /// <summary>
    /// Catálogo puro del sumidero cosmético por semillas («Artesanías», T11; 2.500–6.000 semillas, sin efecto jugable)
    /// para absorber el excedente de semillas de jugadores fieles (05-economia-monetizacion.md).
    /// </summary>
    public static class CraftCatalog
    {
        public static readonly IReadOnlyList<CraftItem> All = Array.AsReadOnly(new[]
        {
            new CraftItem("canoe_firefly_lantern", CraftCategory.CanoeOrnament, 2500),
            new CraftItem("canoe_fruit_basket", CraftCategory.CanoeOrnament, 3500),
            new CraftItem("canoe_palm_canopy", CraftCategory.CanoeOrnament, 5000),
            new CraftItem("lid_vitoria_regia", CraftCategory.SealLid, 3000),
            new CraftItem("lid_marajoara", CraftCategory.SealLid, 4500),
            new CraftItem("lid_carved_wood", CraftCategory.SealLid, 6000),
        });

        public static bool TryGet(string id, out CraftItem item)
        {
            for (int i = 0; i < All.Count; i++)
            {
                if (string.Equals(All[i].Id, id, StringComparison.Ordinal))
                {
                    item = All[i];
                    return true;
                }
            }

            item = default;
            return false;
        }

        /// <summary>
        /// Cuántos artículos de <paramref name="ownedIds"/> están en el catálogo (el Cuaderno de Expedición): un id que ya no se
        /// vende no cuenta.
        /// </summary>
        public static int CountOwned(IEnumerable<string> ownedIds)
        {
            if (ownedIds == null)
            {
                throw new ArgumentNullException(nameof(ownedIds));
            }

            int n = 0;
            foreach (string id in ownedIds)
            {
                if (TryGet(id, out _))
                {
                    n++;
                }
            }

            return n;
        }
    }
}
