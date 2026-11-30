#nullable enable
using System;
using AF.Save;

namespace AF.Economy
{
    /// <summary>
    /// Servicio de «Artesanías» (T11): compra cosméticos sin efecto jugable con semillas (sumidero económico) y equipa adornos
    /// de canoa y tapas de sellado. Sin motor. Toda compra pasa por <see cref="Wallet.Apply"/> con
    /// <see cref="Transaction.Craft"/> (08 §2.2: toda mutación de la cartera), así que el HUD y el Mercado se enteran por
    /// <see cref="Wallet.Changed"/> y sale <c>spend_virtual_currency</c> con <c>item_name</c> = <c>craft</c>.
    /// </summary>
    public sealed class CraftService
    {
        private readonly Profile _profile;
        private readonly IProfileStore _store;
        private readonly Wallet _wallet;

        public CraftService(Profile profile, IProfileStore store, Wallet wallet)
        {
            _profile = profile ?? throw new ArgumentNullException(nameof(profile));
            _store = store ?? throw new ArgumentNullException(nameof(store));
            _wallet = wallet ?? throw new ArgumentNullException(nameof(wallet));
        }

        public int Seeds => _wallet.Seeds;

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

        /// <summary>
        /// Compra <paramref name="itemId"/> con semillas y lo equipa. El artículo se apunta antes de cobrar para que la misma
        /// escritura de <see cref="Wallet.Apply"/> guarde el cobro y el artículo; si la cartera rechaza (saldo), se deshace.
        /// False si no está en el catálogo, ya es suyo o no alcanza el saldo.
        /// </summary>
        public bool TryBuy(string itemId)
        {
            if (!CraftCatalog.TryGet(itemId, out CraftItem item) || IsOwned(item.Id) || _wallet.Seeds < item.PriceSeeds)
            {
                return false;
            }

            string? equippedBefore = EquippedFor(item.Category);
            _profile.Entitlements.Crafts.Add(item.Id);
            ApplyEquip(item.Category, item.Id);
            if (_wallet.Apply(Transaction.Craft(item.PriceSeeds)).IsApplied)
            {
                return true;
            }

            _profile.Entitlements.Crafts.Remove(item.Id);
            ApplyEquip(item.Category, equippedBefore);
            return false;
        }

        /// <summary>Equipa un cosmético ya poseído y guarda el perfil.</summary>
        public bool Equip(string itemId)
        {
            if (!IsOwned(itemId) || !CraftCatalog.TryGet(itemId, out CraftItem item))
            {
                return false;
            }

            ApplyEquip(item.Category, item.Id);
            _store.Save(_profile);
            return true;
        }

        private void ApplyEquip(CraftCategory category, string? id)
        {
            switch (category)
            {
                case CraftCategory.CanoeOrnament:
                    _profile.Entitlements.CanoeOrnamentEquipped = id;
                    break;
                case CraftCategory.SealLid:
                    _profile.Entitlements.SealLidEquipped = id;
                    break;
            }
        }
    }
}
