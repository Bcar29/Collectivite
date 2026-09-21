
using Collectivite.Models;
using Microsoft.EntityFrameworkCore;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    public class MandatPaiementService
    {
        /// <summary>
        /// Calcule la somme des montants des mouvements pour un mandat
        /// </summary>
        public async Task<decimal> GetMontantPayeAsync(int idMandat)
        {
            using var context = new AppDbContext();

            return await context.Mouvements
                .Where(m => m.idMandat == idMandat)
                .SumAsync(m => m.Montant);
        }

        /// <summary>
        /// Retourne le statut du mandat en fonction du montant payé
        /// </summary>
        public Mandat.StatutMandat GetStatut(decimal montantNet, decimal montantPaye)
        {
            if (montantPaye <= 0)
                return Mandat.StatutMandat.Non_Payé;

            if (montantPaye >= montantNet)
                return Mandat.StatutMandat.Payé;

            return Mandat.StatutMandat.Partiel;
        }

        /// <summary>
        /// Calcule le montant payé et retourne le statut d'un mandat
        /// </summary>
        public async Task<(decimal MontantPaye, Mandat.StatutMandat Statut)> GetInfoPaiementAsync(int idMandat, decimal montantNet)
        {
            var montantPaye = await GetMontantPayeAsync(idMandat);
            var statut = GetStatut(montantNet, montantPaye);

            return (montantPaye, statut);
        }

        /// <summary>
        /// Calcule en une seule requête le montant payé de chaque mandat de la liste (au lieu
        /// d'un aller-retour par mandat) : à utiliser partout où l'on affiche une liste de
        /// mandats avec leur statut de paiement.
        /// </summary>
        public async Task<Dictionary<int, decimal>> GetMontantsPayesAsync(IEnumerable<int> idsMandats)
        {
            var ids = idsMandats.ToList();
            if (ids.Count == 0)
                return new Dictionary<int, decimal>();

            using var context = new AppDbContext();

            return await context.Mouvements
                .Where(m => m.idMandat != null && ids.Contains(m.idMandat.Value))
                .GroupBy(m => m.idMandat!.Value)
                .Select(g => new { Id = g.Key, Total = g.Sum(x => x.Montant) })
                .ToDictionaryAsync(x => x.Id, x => x.Total);
        }
    }
}