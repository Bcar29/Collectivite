using Collectivite.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    public class FactureService
    {
        private AppDbContext CreateContext()
        {
            return new AppDbContext();
        }

        private readonly AuditService _auditService = new AuditService();

        #region Récupération

        public async Task<List<Facture>> GetAllFacturesAsync()
        {
            if (!SessionManager.HasPermission("Facture.View"))
                throw new UnauthorizedAccessException("Permission Facture.View requise pour consulter les factures.");

            using var context = CreateContext();
            var exerciceService = ExerciceService.Instance;

            if (exerciceService.CurrentExercice == null)
                return new List<Facture>();

            return await context.Factures
                .Where(f => f.ExerciceId == exerciceService.CurrentExercice.Id)
                .Include(f => f.Tiers)
                .Include(f => f.Exercice)
                .Include(f => f.Details)
                .AsNoTracking()
                .OrderByDescending(f => f.DateFacture)
                .ToListAsync();
        }

        /// <summary>
        /// Récupère les factures de l'exercice courant, paginées. À utiliser pour la liste des
        /// factures (page dédiée) ; <see cref="GetAllFacturesAsync"/> reste utilisé tel quel là où
        /// la liste complète sert de sélecteur (ex. création d'un engagement).
        /// </summary>
        public async Task<(List<Facture> Items, int TotalCount)> GetFacturesPagedAsync(int pageNumber = 1, int pageSize = 20)
        {
            if (!SessionManager.HasPermission("Facture.View"))
                throw new UnauthorizedAccessException("Permission Facture.View requise pour consulter les factures.");

            using var context = CreateContext();
            var exerciceService = ExerciceService.Instance;

            if (exerciceService.CurrentExercice == null)
                return (new List<Facture>(), 0);

            var query = context.Factures
                .Where(f => f.ExerciceId == exerciceService.CurrentExercice.Id)
                .AsNoTracking();

            var totalCount = await query.CountAsync();

            var items = await query
                .Include(f => f.Tiers)
                .Include(f => f.Exercice)
                .Include(f => f.Details)
                .OrderByDescending(f => f.DateFacture)
                .ThenByDescending(f => f.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        public async Task<Facture?> GetFactureByIdAsync(int id)
        {
            if (!SessionManager.HasPermission("Facture.View"))
                throw new UnauthorizedAccessException("Permission Facture.View requise.");

            using var context = CreateContext();

            return await context.Factures
                .Include(f => f.Tiers)
                .Include(f => f.Exercice)
                .Include(f => f.Details)
                .AsNoTracking()
                .FirstOrDefaultAsync(f => f.Id == id);
        }

        #endregion

        #region Numérotation

        /// <summary>
        /// Génère le prochain numéro de facture (aperçu affiché dans le formulaire de création).
        /// Le numéro réellement persisté est toujours regénéré au moment de l'enregistrement via
        /// <see cref="GenererProchainNumeroFactureAsync"/>.
        /// </summary>
        public async Task<string> GenerateNextNumeroAsync()
        {
            using var context = CreateContext();
            var year = ExerciceService.Instance.CurrentExercice?.GetAnnee() ?? DateTime.Now.Year;
            return await GenererProchainNumeroFactureAsync(context, year);
        }

        /// <summary>
        /// Génère le prochain numéro de facture (format F-{année}-{séquence sur 4 chiffres}), en se
        /// basant sur le plus grand numéro déjà attribué pour cette année.
        /// </summary>
        public static async Task<string> GenererProchainNumeroFactureAsync(AppDbContext context, int annee)
        {
            var prefix = $"F-{annee}-";

            var numerosExistants = await context.Factures
                .Where(f => f.NumeroFacture.StartsWith(prefix))
                .Select(f => f.NumeroFacture)
                .ToListAsync();

            int maxSequence = 0;
            foreach (var numero in numerosExistants)
            {
                var suffixe = numero.Substring(numero.LastIndexOf('-') + 1);
                if (int.TryParse(suffixe, out int seq) && seq > maxSequence)
                    maxSequence = seq;
            }

            return prefix + (maxSequence + 1).ToString("D4");
        }

        #endregion

        #region Création (AUDIT)

        public async Task<(bool Success, string Message, Facture? Facture)>
            CreateFactureAsync(Facture facture, List<DetailsFacture> details)
        {
            using var context = CreateContext();

            if (!SessionManager.HasPermission("Facture.Create"))
                return (false, "Permission Facture.Create requise.", null);

            try
            {
                // Le numéro de facture est toujours généré par le serveur (jamais repris tel quel
                // du formulaire) : quelques tentatives en cas de collision entre deux créations
                // concurrentes, protégé par l'index unique en base sur NumeroFacture.
                var exercice = facture.ExerciceId > 0
                    ? await context.Exercices.FindAsync(facture.ExerciceId)
                    : ExerciceService.Instance.CurrentExercice;
                var annee = exercice?.GetAnnee() ?? DateTime.Now.Year;

                const int maxTentatives = 5;
                for (int tentative = 1; tentative <= maxTentatives; tentative++)
                {
                    facture.NumeroFacture = await GenererProchainNumeroFactureAsync(context, annee);

                    try
                    {
                        context.Factures.Add(facture);
                        await context.SaveChangesAsync();
                        break;
                    }
                    catch (DbUpdateException) when (tentative < maxTentatives)
                    {
                        context.Entry(facture).State = EntityState.Detached;
                    }
                }

                foreach (var d in details)
                {
                    d.FactureId = facture.Id;
                    context.DetailsFactures.Add(d);
                }

                await context.SaveChangesAsync();

                // 🔍 AUDIT
                await _auditService.LogAsync(
                    "Création Facture",
                    $"Création facture N° {facture.NumeroFacture}",
                    SessionManager.CurrentUser?.Username ?? "SYSTEM"
                );

                return (true, "✅ Facture créée avec succès.", facture);
            }
            catch (Exception ex)
            {
                return (false, $"Erreur : {ex.Message}", null);
            }
        }

        #endregion

        #region Modification (AUDIT)

        public async Task<(bool Success, string Message, Facture? fact)>
            UpdateFactureAsync(Facture facture, List<DetailsFacture> details)
        {
            using var context = CreateContext();

            if (!SessionManager.HasPermission("Facture.Edit"))
                return (false, "Permission Facture.Edit requise.", null);

            try
            {
                var existing = await context.Factures
                    .Include(f => f.Details)
                    .FirstOrDefaultAsync(f => f.Id == facture.Id);

                if (existing == null)
                    return (false, "Facture introuvable.", null);

                existing.NumeroFacture = facture.NumeroFacture;
                existing.DateFacture = facture.DateFacture;
                existing.MontantHT = facture.MontantHT;
                existing.TauxTVA = facture.TauxTVA;
                existing.MontantTTC = facture.MontantTTC;
                existing.DateEcheance = facture.DateEcheance;
                existing.Description = facture.Description;
                existing.TiersId = facture.TiersId;
                existing.ExerciceId = facture.ExerciceId;
                existing.Status = facture.Status;
                existing.FichierJoin = facture.FichierJoin;

                context.DetailsFactures.RemoveRange(existing.Details);

                foreach (var d in details)
                {
                    d.FactureId = existing.Id;
                    context.DetailsFactures.Add(d);
                }

                await context.SaveChangesAsync();

                // 🔍 AUDIT
                await _auditService.LogAsync(
                    "Modification Facture",
                    $"Modification facture N° {existing.NumeroFacture}",
                    SessionManager.CurrentUser?.Username ?? "SYSTEM"
                );

                return (true, "✅ Facture modifiée avec succès.", existing);
            }
            catch (Exception ex)
            {
                return (false, $"Erreur : {ex.Message}", null);
            }
        }

        #endregion

        #region Suppression (AUDIT)

        public async Task<(bool Success, string Message)> DeleteFactureAsync(int id)
        {
            using var context = CreateContext();

            if (!SessionManager.HasPermission("Facture.Delete"))
                return (false, "Permission Facture.Delete requise.");

            try
            {
                var facture = await context.Factures
                    .Include(f => f.Details)
                    .Include(f => f.Engagements)
                    .FirstOrDefaultAsync(f => f.Id == id);

                if (facture == null)
                    return (false, "Facture introuvable.");

                if (facture.Engagements != null && facture.Engagements.Any())
                    return (false, "Facture liée à des engagements.");

                context.DetailsFactures.RemoveRange(facture.Details);
                context.Factures.Remove(facture);
                await context.SaveChangesAsync();

                // 🔍 AUDIT
                await _auditService.LogAsync(
                    "Suppression Facture",
                    $"Suppression facture N° {facture.NumeroFacture}",
                    SessionManager.CurrentUser?.Username ?? "SYSTEM"
                );

                return (true, "✅ Facture supprimée avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur : {ex.Message}");
            }
        }

        #endregion

        #region Changement de statut (AUDIT)

        public async Task<(bool Success, string Message)> ChangeStatusAsync(int factureId, StatusFact newStatus)
        {
            using var context = CreateContext();

            try
            {
                var facture = await context.Factures.FindAsync(factureId);

                if (facture == null)
                    return (false, "Facture introuvable.");

                var oldStatus = facture.Status;
                facture.Status = newStatus;

                await context.SaveChangesAsync();

                // 🔍 AUDIT
                await _auditService.LogAsync(
                    "Changement statut Facture",
                    $"Facture {facture.NumeroFacture} : {oldStatus} → {newStatus}",
                    SessionManager.CurrentUser?.Username ?? "SYSTEM"
                );

                return (true, $"✅ Statut changé en '{newStatus}'.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur : {ex.Message}");
            }
        }

        #endregion
    }
}
