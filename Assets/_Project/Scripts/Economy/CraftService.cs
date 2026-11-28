#nullable enable
using System;
using AF.Save;

namespace AF.Economy
{
    /// <summary>
    /// Servicio de «Artesanías» (T11): compra cosméticos sin efecto jugable con semillas del perfil (sumidero económico)
    /// y equipa adornos de canoa, tapas de sellado y marcos de avatar. Sin motor.
    /// </summary>
    public sealed class CraftService
    {
        private readonly Profile _profile;
        private readonly IProfileStore _store;

        public CraftService(Profile profile, IProfileStore store)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _store = store ?? throw new ArgumentNullException(nameof(store));
        }

        public int Seeds => _profile.Wallet.Seeds;

        public bool IsOwned(string itemId)
        {
            return !string.IsNullOrEmpty(itemId) && _profile.Entitlements.Crafts.Contains(itemId);
        }

        public string? EquippedFor(CraftCategory category)
        {
            switch (category)
            {
                case CraftCategory.CanoeOrnament: return _profile.Entitlements.CanoeOrnamentEquipped;
                case CraftCategory.SealLid: return _profile.Entitlements.SealLidEquipped;
                default: return null;
            }
        }

        public bool IsEquipped(string itemId)
        {
            if (!CraftCatalog.TryGet(itemId, out CraftItem item))
            {
                return false;
            }

            return string.Equals(EquippedFor(item.Category), item.Id, StringComparison.Ordinal);
        }

        /// <summary>Compra <paramref name="itemId"/> con semillas, lo equipa automáticamente y guarda el perfil.</summary>
        public bool TryBuy(string itemId)
        {
            if (!CraftCatalog.TryPurchase(_profile.Wallet.Seeds, _profile.Entitlements.Crafts, itemId, out int remaining))
            {
                return false;
            }

            _profile.Wallet.Seeds = remaining;
            if (CraftCatalog.TryGet(itemId, out CraftItem item))
            {
                ApplyEquip(item);
                if (item.Category == CraftCategory.AvatarFrame && !_profile.Entitlements.Frames.Contains(item.Id))
                {
                    _profile.Entitlements.Frames.Add(item.Id);
                }
            }

            _store.Save(_profile);
            return true;
        }

        /// <summary>Equipa (o desequipa si <paramref name="itemId"/> es null) un cosmético ya poseído.</summary>
        public bool Equip(string itemId)
        {
            if (!IsOwned(itemId) || !CraftCatalog.TryGet(itemId, out CraftItem item))
            {
                return false;
            }

            ApplyEquip(item);
            _store.Save(_profile);
            return true;
        }

        private void ApplyEquip(CraftItem item)
        {
            switch (item.Category)
            {
                case CraftCategory.CanoeOrnament:
                    _profile.Entitlements.CanoeOrnamentEquipped = item.Id;
                    break;
                case CraftCategory.SealLid:
                    _profile.Entitlements.SealLidEquipped = item.Id;
                    break;
            }
        }
    }
}
