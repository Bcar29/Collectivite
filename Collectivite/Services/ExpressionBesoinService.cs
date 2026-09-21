using Collectivite.Models;
using Collectivite.Services;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    public class ExpressionBesoinService
    {
        private readonly AuditService _auditService = new AuditService();

        private AppDbContext CreateContext()
        {
            return new AppDbContext();
        }

        // Récupérer toutes les expressions de besoin
        public async Task<List<ExpressionBesoin>> GetAllExpressionBesoinsAsync()
        {
            using var context = CreateContext();
            var exerciceService = ExerciceService.Instance;

            if (exerciceService.CurrentExercice == null)
                return new List<ExpressionBesoin>();

            return await context.ExpressionBesoins
                .Where(e => e.ExerciceId == exerciceService.CurrentExercice.Id)
                .Include(e => e.Exercice)
                .Include(e => e.Details)
                    .ThenInclude(d => d.Nommenclature)
                .OrderByDescending(e => e.DateCreation)
                .ToListAsync();
        }

        // Récupérer une expression de besoin par ID
        public async Task<ExpressionBesoin?> GetExpressionBesoinByIdAsync(int id)
        {
            using var context = CreateContext();

            return await context.ExpressionBesoins
                .Include(e => e.Exercice)
                .Include(e => e.Details)
                    .ThenInclude(d => d.Nommenclature)
                .FirstOrDefaultAsync(e => e.Id == id);
        }

        // Récupérer les nomenclatures de type dépense (feuilles uniquement)
        public async Task<List<Nommenclature>> GetNommenclaturesAsync()
        {
            using var context = CreateContext();

            return await context.Nommenclatures
                .Where(n => n.Nature == NatureType.Depense &&
                            (n.Enfants == null || !n.Enfants.Any()))
                .ToListAsync();
        }

        /// <summary>
        /// Génère le prochain numéro d'expression de besoin (aperçu affiché dans le formulaire de
        /// création). Le numéro réellement persisté est toujours regénéré au moment de
        /// l'enregistrement via <see cref="GenererProchainNumeroExpressionBesoinAsync"/>.
        /// </summary>
        public async Task<string> GenerateNextNumeroAsync()
        {
            using var context = CreateContext();
            var year = ExerciceService.Instance.CurrentExercice?.GetAnnee() ?? DateTime.Now.Year;
            return await GenererProchainNumeroExpressionBesoinAsync(context, year);
        }

        /// <summary>
        /// Génère le prochain numéro d'expression de besoin (format EB-{année}-{séquence sur 4
        /// chiffres}), en se basant sur le plus grand numéro déjà attribué pour cette année.
        /// </summary>
        public static async Task<string> GenererProchainNumeroExpressionBesoinAsync(AppDbContext context, int annee)
        {
            var prefix = $"EB-{annee}-";

            var numerosExistants = await context.ExpressionBesoins
                .Where(e => e.Numero.StartsWith(prefix))
                .Select(e => e.Numero)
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

        // ═════════════════════════════════════════════
        // CREATE
        // ═════════════════════════════════════════════
        public async Task<(bool success, string message, ExpressionBesoin? expressionBesoin)>
            CreateExpressionBesoinAsync(ExpressionBesoin expressionBesoin, List<DetailExpressionBesoin> details)
        {
            using var context = CreateContext();

            try
            {
                if (details == null || details.Count == 0)
                    return (false, "Veuillez ajouter au moins un détail.", null);

                // Le numéro est toujours généré par le serveur (jamais repris tel quel du
                // formulaire) : quelques tentatives en cas de collision entre deux créations
                // concurrentes, protégé par l'index unique en base sur Numero.
                var exercice = expressionBesoin.ExerciceId > 0
                    ? await context.Exercices.FindAsync(expressionBesoin.ExerciceId)
                    : ExerciceService.Instance.CurrentExercice;
                var annee = exercice?.GetAnnee() ?? DateTime.Now.Year;

                const int maxTentatives = 5;
                for (int tentative = 1; tentative <= maxTentatives; tentative++)
                {
                    expressionBesoin.Numero = await GenererProchainNumeroExpressionBesoinAsync(context, annee);

                    try
                    {
                        context.ExpressionBesoins.Add(expressionBesoin);
                        await context.SaveChangesAsync();
                        break;
                    }
                    catch (DbUpdateException) when (tentative < maxTentatives)
                    {
                        context.Entry(expressionBesoin).State = EntityState.Detached;
                    }
                }

                foreach (var detail in details)
                {
                    detail.ExpressionBesoinId = expressionBesoin.Id;
                    context.DetailExpressionBesoins.Add(detail);
                }

                await context.SaveChangesAsync();

                // 🔍 AUDIT
                await _auditService.LogAsync(
                    "Création Expression de Besoin",
                    $"Création EB N° {expressionBesoin.Numero}",
                    SessionManager.CurrentUser?.Username ?? "SYSTEM"
                );

                return (true, "Expression de besoin créée avec succès.", expressionBesoin);
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de la création : {ex.Message}", null);
            }
        }

        // ═════════════════════════════════════════════
        // UPDATE
        // ═════════════════════════════════════════════
        public async Task<(bool success, string message, ExpressionBesoin? expression)>
            UpdateExpressionBesoinAsync(ExpressionBesoin expressionBesoin, List<DetailExpressionBesoin> details)
        {
            using var context = CreateContext();

            try
            {
                var existing = await context.ExpressionBesoins
                    .Include(e => e.Details)
                    .FirstOrDefaultAsync(e => e.Id == expressionBesoin.Id);

                if (existing == null)
                    return (false, "Expression de besoin introuvable.", null);

                existing.Numero = expressionBesoin.Numero;
                existing.DateCreation = expressionBesoin.DateCreation;
                existing.ExerciceId = expressionBesoin.ExerciceId;

                context.DetailExpressionBesoins.RemoveRange(existing.Details);

                foreach (var detail in details)
                {
                    detail.ExpressionBesoinId = existing.Id;
                    context.DetailExpressionBesoins.Add(detail);
                }

                await context.SaveChangesAsync();

                // 🔍 AUDIT
                await _auditService.LogAsync(
                    "Modification Expression de Besoin",
                    $"Modification EB N° {existing.Numero}",
                    SessionManager.CurrentUser?.Username ?? "SYSTEM"
                );

                return (true, "Expression de besoin modifiée avec succès.", existing);
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de la modification : {ex.Message}", null);
            }
        }

        // ═════════════════════════════════════════════
        // DELETE
        // ═════════════════════════════════════════════
        public async Task<(bool success, string message)> DeleteExpressionBesoinAsync(int id)
        {
            using var context = CreateContext();

            try
            {
                var expression = await context.ExpressionBesoins
                    .Include(e => e.Details)
                    .FirstOrDefaultAsync(e => e.Id == id);

                if (expression == null)
                    return (false, "Expression de besoin introuvable.");

                context.DetailExpressionBesoins.RemoveRange(expression.Details);
                context.ExpressionBesoins.Remove(expression);

                await context.SaveChangesAsync();

                // 🔍 AUDIT
                await _auditService.LogAsync(
                    "Suppression Expression de Besoin",
                    $"Suppression EB N° {expression.Numero}",
                    SessionManager.CurrentUser?.Username ?? "SYSTEM"
                );

                return (true, "Expression de besoin supprimée avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de la suppression : {ex.Message}");
            }
        }
    }
}
