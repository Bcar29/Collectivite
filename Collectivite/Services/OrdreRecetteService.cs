using Collectivite.Models;
using Collectivite.Utils;
using Microsoft.EntityFrameworkCore;
using Org.BouncyCastle.Asn1;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    public class OrdreRecetteService
    {
        private AppDbContext CreateContext()
        {
            return new AppDbContext();
        }

        #region Récupération

        /// <summary>
        /// Récupère tous les ordres de recette avec leurs relations
        /// </summary>
        public async Task<(List<OrdreRecette> Items, int TotalCount)> GetAllOrdresRecetteAsync(int pageNumber = 1, int pageSize = 20)
        {
            if (!SessionManager.HasPermission("OrdreRecette.View"))
                throw new UnauthorizedAccessException("Permission OrdreRecette.View requise pour consulter les ordres de recette.");

            using var context = CreateContext();
            var exerciceService = ExerciceService.Instance;

            if (exerciceService.CurrentExercice == null)
            {
                throw new InvalidOperationException("Aucun exercice n'est sélectionné.");
            }

            var query = context.OrdreRecettes
                .Where(o => o.ExerciceId == exerciceService.CurrentExercice.Id)
                .AsNoTracking();

            var totalCount = await query.CountAsync();

            var items = await query
                .Include(o => o.BudgetLine)
                .ThenInclude(bl => bl.Nommenclature)
                .Include(o => o.Exercice)
                .Include(o => o.Commune)
                .Include(o => o.Tiers)
                .OrderByDescending(o => o.DateOrdre)
                .ThenByDescending(o => o.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        /// <summary>
        /// Récupère un ordre de recette par son ID
        /// </summary>
        public async Task<OrdreRecette?> GetOrdreRecetteByIdAsync(int id)
        {
            if (!SessionManager.HasPermission("OrdreRecette.View"))
                throw new UnauthorizedAccessException("Permission OrdreRecette.View requise pour consulter cet ordre de recette.");

            using var context = CreateContext();

            return await context.OrdreRecettes
                .Include(o => o.BudgetLine)
                    .ThenInclude(bl => bl.Nommenclature)
                .Include(o => o.Exercice)
                .Include(o => o.Commune)
                .Include(o => o.Tiers)
                .AsNoTracking()
                .FirstOrDefaultAsync(o => o.Id == id);
        }

        /// <summary>
        /// Recherche avec filtres multiples
        /// </summary>
        public async Task<(List<OrdreRecette> Items, int TotalCount)> SearchOrdresRecetteAsync(
            string? numeroOrdre = null,
            int? exerciceId = null,
            int? communeId = null,
            int? tiersId = null,
            DateTime? dateDebut = null,
            DateTime? dateFin = null,
            decimal? montantMin = null,
            decimal? montantMax = null,
            int pageNumber = 1,
            int pageSize = 20)
        {
            if (!SessionManager.HasPermission("OrdreRecette.View"))
                throw new UnauthorizedAccessException("Permission OrdreRecette.View requise pour consulter les ordres de recette.");

            using var context = CreateContext();

            var query = context.OrdreRecettes
                .AsNoTracking()
                .AsQueryable();

            // Filtre par numéro d'ordre
            if (!string.IsNullOrWhiteSpace(numeroOrdre))
            {
                query = query.Where(o => o.NumeroOrdre.Contains(numeroOrdre));
            }

            // Filtre par exercice : si aucun exercice n'est explicitement choisi, on borne
            // par défaut à l'exercice courant pour éviter de remonter tout l'historique.
            if (exerciceId.HasValue && exerciceId.Value > 0)
            {
                query = query.Where(o => o.ExerciceId == exerciceId.Value);
            }
            else
            {
                var currentExerciceId = ExerciceService.Instance.CurrentExercice?.Id;
                if (currentExerciceId.HasValue)
                {
                    query = query.Where(o => o.ExerciceId == currentExerciceId.Value);
                }
            }

            // Filtre par commune
            if (communeId.HasValue && communeId.Value > 0)
            {
                query = query.Where(o => o.CommuneId == communeId.Value);
            }

            // Filtre par tiers
            if (tiersId.HasValue && tiersId.Value > 0)
            {
                query = query.Where(o => o.TiersId == tiersId.Value);
            }

            // Filtre par période
            if (dateDebut.HasValue)
            {
                query = query.Where(o => o.DateOrdre >= dateDebut.Value);
            }

            if (dateFin.HasValue)
            {
                query = query.Where(o => o.DateOrdre <= dateFin.Value);
            }

            // Filtre par montant
            if (montantMin.HasValue && montantMin.Value > 0)
            {
                query = query.Where(o => o.MontantOrdre >= montantMin.Value);
            }

            if (montantMax.HasValue && montantMax.Value > 0)
            {
                query = query.Where(o => o.MontantOrdre <= montantMax.Value);
            }

            var totalCount = await query.CountAsync();

            var items = await query
                .Include(o => o.BudgetLine)
                    .ThenInclude(bl => bl.Nommenclature)
                .Include(o => o.Exercice)
                .Include(o => o.Commune)
                .Include(o => o.Tiers)
                .OrderByDescending(o => o.DateOrdre)
                .ThenByDescending(o => o.Id)
                .Skip((pageNumber - 1) * pageSize)
                .Take(pageSize)
                .ToListAsync();

            return (items, totalCount);
        }

        /// <summary>
        /// Récupère les ordres par exercice
        /// </summary>
        public async Task<List<OrdreRecette>> GetOrdresRecetteByExerciceAsync(int exerciceId)
        {
            if (!SessionManager.HasPermission("OrdreRecette.View"))
                throw new UnauthorizedAccessException("Permission OrdreRecette.View requise pour consulter les ordres de recette.");

            using var context = CreateContext();

            return await context.OrdreRecettes
                .Include(o => o.BudgetLine)
                .ThenInclude(bl => bl.Nommenclature)
                .Include(o => o.Commune)
                .Include(o => o.Tiers)
                .Where(o => o.ExerciceId == exerciceId)
                .AsNoTracking()
                .OrderByDescending(o => o.DateOrdre)
                .ToListAsync();
        }

        /// <summary>
        /// Récupère les ordres par commune
        /// </summary>
        public async Task<List<OrdreRecette>> GetOrdresRecetteByCommuneAsync(int communeId)
        {
            if (!SessionManager.HasPermission("OrdreRecette.View"))
                throw new UnauthorizedAccessException("Permission OrdreRecette.View requise pour consulter les ordres de recette.");

            using var context = CreateContext();

            return await context.OrdreRecettes
                .Include(o => o.BudgetLine)
                .ThenInclude(bl => bl.Nommenclature)
                .Include(o => o.Exercice)
                .Include(o => o.Tiers)
                .Where(o => o.CommuneId == communeId)
                .AsNoTracking()
                .OrderByDescending(o => o.DateOrdre)
                .ToListAsync();
        }

        /// <summary>
        /// Récupère les lignes budgétaires sans enfants
        /// </summary>
        public async Task<List<BudgetLine>> GetBudgetLinesSansEnfantsAsync()
        {
            if (!SessionManager.HasPermission("OrdreRecette.View"))
                throw new UnauthorizedAccessException("Permission OrdreRecette.View requise pour consulter les lignes budgétaires.");

            using var context = CreateContext();
            var exerciceService = ExerciceService.Instance;

            if (exerciceService.CurrentExercice == null)
            {
                throw new InvalidOperationException("Aucun exercice n'est sélectionné.");
            }

            // ⛔ Si l'exercice courant est clôturé, on ne renvoie aucune ligne budgétaire
            if (exerciceService.CurrentExercice.EstCloture)
            {
                return new List<BudgetLine>();
            }

            var allLines = await context.BudgetLines
                .Where(bl => bl.BudgetPrimitif.ExerciceId == exerciceService.CurrentExercice.Id
                             && bl.BudgetPrimitif.Status == BudgetPrimitif.Statusbudget.VALIDATED
                             && bl.Nommenclature.Nature == NatureType.Recette)
                .Include(bl => bl.Nommenclature)
                //.Include(bl => bl.Remaniements)
                .AsNoTracking()
                .ToListAsync();

            var allNommenclatures = await context.Nommenclatures
                .Include(n => n.Enfants)
                .AsNoTracking()
                .ToListAsync();

            var nommenclaturesSansEnfants = allNommenclatures
                .Where(n => n.Enfants == null || !n.Enfants.Any())
                .Select(n => n.Id)
                .ToHashSet();

            return allLines
                .Where(bl => nommenclaturesSansEnfants.Contains(bl.NommenclatureId))
                .OrderBy(bl => bl.Nommenclature.Chapitre)
                .ThenBy(bl => bl.Nommenclature.Article)
                .ToList();
        }

        #endregion

        #region Création

        /// <summary>
        /// Crée un nouvel ordre de recette
        /// </summary>
        public async Task<(bool Success, string Message, OrdreRecette? OrdreRecette)> CreateOrdreRecetteAsync(
            OrdreRecette ordreRecette)
        {
            using AppDbContext context = CreateContext();

            if (!SessionManager.HasPermission("OrdreRecette.Create"))
                return (false, "Permission OrdreRecette.Create requise pour créer un ordre de recette.", null);
            //using var context = CreateContext();
            try
            {
                // --- VALIDATION ---
                if (ordreRecette.BudgetLineId <= 0)
                    return (false, "La ligne budgétaire est obligatoire.", null);
                if (ordreRecette.ExerciceId <= 0)
                    return (false, "L'exercice est obligatoire.", null);
                if (ordreRecette.CommuneId <= 0)
                    return (false, "La commune est obligatoire.", null);
                if (string.IsNullOrWhiteSpace(ordreRecette.Comptable))
                    return (false, "Le nom du comptable est obligatoire.", null);
                if (ordreRecette.MontantOrdre <= 0)
                    return (false, "Le montant doit être supérieur à zéro.", null);


                // Vérifier que la ligne budgétaire existe et récupérer sa nomenclature

                var budgetLine = await context.BudgetLines
                    .Where(bl => bl.Id == ordreRecette.BudgetLineId)
                    .Select(bl => new { bl.Id, bl.Nommenclature.CodeNomenclature })
                    .FirstOrDefaultAsync();

                if (budgetLine == null)
                    return (false, "La ligne budgétaire spécifiée n'existe pas.", null);

                if (string.IsNullOrWhiteSpace(budgetLine.CodeNomenclature))
                    return (false, "La ligne budgétaire ne possède pas de nomenclature.", null);

                // Vérifier si la nomenclature existe dans la table CompteComptable
                var compteComptableExists = await context.CompteComptables
                    .FirstOrDefaultAsync(cc => cc.NumeroCompte == budgetLine.CodeNomenclature);

                if (compteComptableExists == null || compteComptableExists.ContrePartieId == null)
                    return (false, $"Veuillez configurer '{budgetLine.CodeNomenclature}' dans le plan comptable.", null);

                if (string.IsNullOrWhiteSpace(ordreRecette.MontantOrdreLettre))
                    return (false, "Le montant en lettres est obligatoire.", null);


                // --- Vérifier que l’exercice n'est pas clôturé ---
                var exercice = await context.Exercices.FindAsync(ordreRecette.ExerciceId);
                if (exercice != null && exercice.EstCloture)
                    return (false, "Impossible d'ajouter un ordre sur un exercice clôturé.", null);

                // --- Création ---
                // Le numéro d'ordre est toujours généré par le serveur (jamais repris tel quel du
                // formulaire) : ceci garantit un registre unique et cohérent, partagé avec le
                // droit au comptant. Quelques tentatives en cas de collision de numéro entre deux
                // créations concurrentes (protégé par l'index unique en base).
                var newOrdre = new OrdreRecette
                {
                    BudgetLineId = ordreRecette.BudgetLineId,
                    ExerciceId = ordreRecette.ExerciceId,
                    CommuneId = ordreRecette.CommuneId,
                    Comptable = ordreRecette.Comptable.Trim(),
                    TiersId = ordreRecette.TiersId,
                    Motifs = ordreRecette.Motifs?.Trim(),
                    MontantOrdre = ordreRecette.MontantOrdre,
                    MontantOrdreLettre = ordreRecette.MontantOrdreLettre.Trim(),
                    DateOrdre = ordreRecette.DateOrdre,
                    Origine = OrdreRecette.OrigineOrdre.DroitConstate
                };

                var annee = exercice?.GetAnnee() ?? DateTime.Now.Year;

                const int maxTentatives = 5;
                for (int tentative = 1; tentative <= maxTentatives; tentative++)
                {
                    newOrdre.NumeroOrdre = await GenererProchainNumeroOrdreAsync(context, annee);

                    try
                    {
                        context.OrdreRecettes.Add(newOrdre);
                        await context.SaveChangesAsync();
                        break;
                    }
                    catch (DbUpdateException) when (tentative < maxTentatives)
                    {
                        context.Entry(newOrdre).State = EntityState.Detached;
                    }
                }

                // --- Recharger avec ses relations ---
                var savedOrdre = await GetOrdreRecetteByIdAsync(newOrdre.Id);

                return (true, "Ordre de recette créé avec succès.", savedOrdre);
            }
            catch (DbUpdateException dbEx)
            {
                var inner = dbEx.InnerException?.Message ?? dbEx.Message;
                return (false, $"Erreur de base de données : {inner}", null);
            }
            catch (Exception ex)
            {
                return (false, $"Erreur : {ex.Message}", null);
            }
        }

        /// <summary>
        /// Génère le prochain numéro d'ordre de recette pour l'exercice courant (aperçu affiché
        /// dans le formulaire de création). Le numéro réellement persisté est toujours regénéré
        /// au moment de l'enregistrement via <see cref="GenererProchainNumeroOrdreAsync"/>.
        /// </summary>
        public async Task<string> GenerateNextNumeroAsync()
        {
            using var context = CreateContext();
            var year = ExerciceService.Instance.CurrentExercice?.GetAnnee() ?? DateTime.Now.Year;
            return await GenererProchainNumeroOrdreAsync(context, year);
        }

        /// <summary>
        /// Génère le prochain numéro d'ordre de recette (format unique : OR-{année}-{séquence sur
        /// 4 chiffres}), en se basant sur le plus grand numéro déjà attribué pour cette année,
        /// toutes origines confondues (droit constaté ET droit au comptant partagent le même
        /// registre séquentiel — c'est ce qui garantit la cohérence entre les deux procédures).
        /// </summary>
        public static async Task<string> GenererProchainNumeroOrdreAsync(AppDbContext context, int annee)
        {
            var prefix = $"OR-{annee}-";

            var numerosExistants = await context.OrdreRecettes
                .Where(o => o.NumeroOrdre.StartsWith(prefix))
                .Select(o => o.NumeroOrdre)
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


        public static  async Task RecalculateRealisation(AppDbContext context, int childNomenclatureId, int budgetPrimitifId)
        {
            
            // Charger toute la hiérarchie une seule fois
            var allNodes = await context.Nommenclatures.ToListAsync();

            // Charger toutes les lignes budget pour éviter les requêtes répétées
            var allBudgetLines = await context.BudgetLines
                .Where(b => b.BudgetPrimitifId == budgetPrimitifId)
                .ToListAsync();

            // Trouver le point de départ
            var child = allNodes.FirstOrDefault(n => n.Id == childNomenclatureId);
            if (child == null) return;

            var parentId = child.ParentId;

            while (parentId.HasValue)
            {
                // Récupérer les enfants directs du parent
                var childrenIds = allNodes
                    .Where(n => n.ParentId == parentId.Value)
                    .Select(n => n.Id)
                    .ToList();

                // SOMME des montants réalisés des enfants
                var sommeEnfants = allBudgetLines
                    .Where(b => childrenIds.Contains(b.NommenclatureId))
                    .Sum(b => b.MontantRealise);

                // Trouver la ligne budget du parent
                var parentLine = allBudgetLines
                    .FirstOrDefault(b => b.NommenclatureId == parentId.Value);

                if (parentLine != null)
                    parentLine.MontantRealise = sommeEnfants;

                // Monter au parent suivant
                parentId = allNodes
                    .FirstOrDefault(n => n.Id == parentId.Value)?
                    .ParentId;
            }

            await context.SaveChangesAsync();
        }
        public static  async Task RecalculateEntreSortie(AppDbContext context, int childNomenclatureId, int budgetPrimitifId)
        {
            
            // Charger toute la hiérarchie une seule fois
            var allNodes = await context.Nommenclatures.ToListAsync();

            // Charger toutes les lignes budget pour éviter les requêtes répétées
            var allBudgetLines = await context.BudgetLines
                .Where(b => b.BudgetPrimitifId == budgetPrimitifId)
                .ToListAsync();

            // Trouver le point de départ
            var child = allNodes.FirstOrDefault(n => n.Id == childNomenclatureId);
            if (child == null) return;

            var parentId = child.ParentId;

            while (parentId.HasValue)
            {
                // Récupérer les enfants directs du parent
                var childrenIds = allNodes
                    .Where(n => n.ParentId == parentId.Value)
                    .Select(n => n.Id)
                    .ToList();

                // SOMME des montants entres sorties des enfants
                var sommeEnfants = allBudgetLines
                    .Where(b => childrenIds.Contains(b.NommenclatureId))
                    .Sum(b => b.MontantEntreSortie);

                // Trouver la ligne budget du parent
                var parentLine = allBudgetLines
                    .FirstOrDefault(b => b.NommenclatureId == parentId.Value);

                if (parentLine != null)
                    parentLine.MontantEntreSortie = sommeEnfants;

                // Monter au parent suivant
                parentId = allNodes
                    .FirstOrDefault(n => n.Id == parentId.Value)?
                    .ParentId;
            }

            await context.SaveChangesAsync();
        }

        /// <summary>
        /// Applique le prélèvement de 60% sur le MontantEntreSortie des lignes de prélèvement
        /// (662 en dépense fonctionnement, 110 en recette investissement) lorsqu'un encaissement
        /// est réalisé sur une ligne de recette de fonctionnement. Le montant à prendre en compte
        /// est le montant réellement encaissé, pas le montant total de l'ordre.
        /// </summary>
        public static async Task AppliquerPrelevementEntreSortieAsync(AppDbContext context, BudgetLine budgetLine, decimal montantEncaisse)
        {
            if (budgetLine.Nommenclature == null)
                await context.Entry(budgetLine).Reference(b => b.Nommenclature).LoadAsync();

            if (budgetLine.Nommenclature?.Nature != NatureType.Recette || budgetLine.Nommenclature?.Section != SectionType.Fonctionnement)
                return;

            var n110 = await context.BudgetLines
                .FirstOrDefaultAsync(n => n.Nommenclature.Article == "110" && n.BudgetPrimitifId == budgetLine.BudgetPrimitifId);

            var n662 = await context.BudgetLines
                .FirstOrDefaultAsync(n => n.Nommenclature.Article == "662" && n.BudgetPrimitifId == budgetLine.BudgetPrimitifId);

            if (n110 != null)
            {
                n110.MontantEntreSortie += montantEncaisse * 0.6m;
                await RecalculateEntreSortie(context, n110.NommenclatureId, n110.BudgetPrimitifId);
            }

            if (n662 != null)
            {
                n662.MontantEntreSortie += montantEncaisse * 0.6m;
                await RecalculateEntreSortie(context, n662.NommenclatureId, n662.BudgetPrimitifId);
            }
        }


        #endregion

        #region Modification

        /// <summary>
        /// Met à jour un ordre de recette
        /// </summary>
        public async Task<(bool Success, string Message)> UpdateOrdreRecetteAsync(OrdreRecette ordreRecette)
        {
            using var context = CreateContext();

            if (!SessionManager.HasPermission("OrdreRecette.Edit"))
                return (false, "Permission OrdreRecette.Edit requise pour modifier un ordre de recette.");

            try
            {
                var existingOrdre = await context.OrdreRecettes.FindAsync(ordreRecette.Id);

                if (existingOrdre == null)
                    return (false, "Ordre de recette introuvable.");

                // Vérifier l'unicité du numéro (sauf pour l'ordre actuel)
                var duplicateNumero = await context.OrdreRecettes
                    .AnyAsync(o => o.NumeroOrdre == ordreRecette.NumeroOrdre && o.Id != ordreRecette.Id);

                if (duplicateNumero)
                    return (false, $"Le numéro d'ordre '{ordreRecette.NumeroOrdre}' existe déjà.");

                // Vérifier que l'exercice n'est pas clôturé
                var exercice = await context.Exercices.FindAsync(ordreRecette.ExerciceId);
                if (exercice != null && exercice.EstCloture)
                    return (false, "Impossible de modifier un ordre sur un exercice clôturé.");

                // Mettre à jour
                existingOrdre.NumeroOrdre = ordreRecette.NumeroOrdre.Trim();
                existingOrdre.BudgetLineId = ordreRecette.BudgetLineId;
                existingOrdre.ExerciceId = ordreRecette.ExerciceId;
                existingOrdre.CommuneId = ordreRecette.CommuneId;
                existingOrdre.Comptable = ordreRecette.Comptable?.Trim() ?? "";
                existingOrdre.TiersId = ordreRecette.TiersId;
                existingOrdre.Motifs = ordreRecette.Motifs?.Trim();
                existingOrdre.MontantOrdre = ordreRecette.MontantOrdre;
                existingOrdre.MontantOrdreLettre = ordreRecette.MontantOrdreLettre.Trim();
                existingOrdre.DateOrdre = ordreRecette.DateOrdre;

                await context.SaveChangesAsync();

                return (true, "✅ Ordre de recette modifié avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur : {ex.Message}");
            }
        }

        #endregion

        #region Suppression

        /// <summary>
        /// Supprime un ordre de recette
        /// </summary>
        public async Task<(bool Success, string Message)> DeleteOrdreRecetteAsync(int id)
        {
            using var context = CreateContext();

            if (!SessionManager.HasPermission("OrdreRecette.Delete"))
                return (false, "Permission OrdreRecette.Delete requise pour supprimer un ordre de recette.");

            try
            {
                var ordreRecette = await context.OrdreRecettes
                    .Include(o => o.EcritureComptables)
                    .FirstOrDefaultAsync(o => o.Id == id);

                if (ordreRecette == null)
                    return (false, "Ordre de recette introuvable.");

                // Vérifier s'il y a des écritures comptables liées
                if (ordreRecette.EcritureComptables != null && ordreRecette.EcritureComptables.Any())
                {
                    return (false,
                        "Impossible de supprimer cet ordre car il est lié à des écritures comptables.");
                }

                // Vérifier que l'exercice n'est pas clôturé
                var exercice = await context.Exercices.FindAsync(ordreRecette.ExerciceId);
                if (exercice != null && exercice.EstCloture)
                    return (false, "Impossible de supprimer un ordre sur un exercice clôturé.");

                context.OrdreRecettes.Remove(ordreRecette);
                await context.SaveChangesAsync();

                return (true, "✅ Ordre de recette supprimé avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur : {ex.Message}");
            }
        }

        #endregion

        #region Statistiques

        /// <summary>
        /// Obtient le total des montants par exercice
        /// </summary>
        public async Task<Dictionary<int, decimal>> GetTotalParExerciceAsync()
        {
            using var context = CreateContext();

            return await context.OrdreRecettes
                .GroupBy(o => o.ExerciceId)
                .Select(g => new { ExerciceId = g.Key, Total = g.Sum(o => o.MontantOrdre) })
                .ToDictionaryAsync(x => x.ExerciceId, x => x.Total);
        }

        /// <summary>
        /// Obtient le total des montants par commune
        /// </summary>
        public async Task<Dictionary<int, decimal>> GetTotalParCommuneAsync(int exerciceId)
        {
            using var context = CreateContext();

            return await context.OrdreRecettes
                .Where(o => o.ExerciceId == exerciceId)
                .GroupBy(o => o.CommuneId)
                .Select(g => new { CommuneId = g.Key, Total = g.Sum(o => o.MontantOrdre) })
                .ToDictionaryAsync(x => x.CommuneId, x => x.Total);
        }

        #endregion
    }
}