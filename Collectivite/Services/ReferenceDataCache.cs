using Collectivite.Models;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    /// <summary>
    /// Cache en mémoire (par processus) des données de référence quasi-statiques utilisées comme
    /// listes de sélection dans les formulaires (Communes, Tiers actifs, nomenclatures "dépense
    /// sans enfants") : sans ce cache, chaque ouverture de dialogue "Nouveau/Modifier" recharge ces
    /// listes en entier, ce qui devient sensible dès que la base n'est plus en local (VPN).
    ///
    /// Volontairement limité aux listes de sélection : ne cache jamais une donnée qui entre dans un
    /// calcul (montants, hiérarchie budgétaire) — ces calculs continuent d'interroger la base
    /// directement pour rester à jour.
    ///
    /// Invalidation : un TTL de sécurité (5 min) couvre les changements faits depuis un autre
    /// poste ; les écritures locales (Create/Update/Delete/ToggleActif des services concernés)
    /// invalident explicitement l'entrée correspondante pour un effet immédiat.
    /// </summary>
    public static class ReferenceDataCache
    {
        private static readonly TimeSpan Ttl = TimeSpan.FromMinutes(5);

        private static List<Commune>? _communes;
        private static DateTime _communesLoadedAt;

        private static List<Tiers>? _tiersActifs;
        private static DateTime _tiersActifsLoadedAt;

        private static List<Nommenclature>? _nommenclaturesDepenseFeuilles;
        private static DateTime _nommenclaturesDepenseFeuillesLoadedAt;

        private static bool EstPerime(DateTime chargeLe) => DateTime.Now - chargeLe > Ttl;

        public static async Task<List<Commune>> GetCommunesAsync()
        {
            if (_communes == null || EstPerime(_communesLoadedAt))
            {
                _communes = await new CommuneService().GetAllCommuneAsync();
                _communesLoadedAt = DateTime.Now;
            }

            return _communes;
        }

        public static void InvalidateCommunes() => _communes = null;

        public static async Task<List<Tiers>> GetTiersActifsAsync()
        {
            if (_tiersActifs == null || EstPerime(_tiersActifsLoadedAt))
            {
                _tiersActifs = await new TiersService().GetTiersActifsAsync();
                _tiersActifsLoadedAt = DateTime.Now;
            }

            return _tiersActifs;
        }

        public static void InvalidateTiers() => _tiersActifs = null;

        public static async Task<List<Nommenclature>> GetNommenclaturesDepenseFeuillesAsync()
        {
            if (_nommenclaturesDepenseFeuilles == null || EstPerime(_nommenclaturesDepenseFeuillesLoadedAt))
            {
                _nommenclaturesDepenseFeuilles = await new ExpressionBesoinService().GetNommenclaturesAsync();
                _nommenclaturesDepenseFeuillesLoadedAt = DateTime.Now;
            }

            return _nommenclaturesDepenseFeuilles;
        }

        public static void InvalidateNommenclatures() => _nommenclaturesDepenseFeuilles = null;
    }
}
