using Collectivite.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    /// <summary>
    /// Génération automatique des prévisions d'un exercice à partir des exercices précédents :
    /// chargement de l'historique, calcul (délégué à <see cref="PrevisionCalculator"/>),
    /// enregistrement de la trace et report dans le budget cible.
    /// </summary>
    public class PrevisionBudgetaireService
    {
        public const string PermissionGenerer = "Prevision.Generate";
        public const string PermissionAppliquer = "Prevision.Apply";

        public static readonly decimal[] PoidsParDefaut = { 40m, 30m, 20m, 10m };

        private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

        private readonly AuditService _auditService = AuditService.Instance;

        private static AppDbContext CreateContext() => new AppDbContext();

        private static string UtilisateurCourant => SessionManager.CurrentUser?.Username ?? "Utilisateur inconnu";

        // ═══════════════════════════════════════════════════════════
        // LECTURE
        // ═══════════════════════════════════════════════════════════

        /// <summary>Exercices dont le budget peut encore recevoir des prévisions (budget non validé).</summary>
        public async Task<List<Exercice>> GetExercicesCiblesAsync()
        {
            using var context = CreateContext();
            return await context.Exercices
                .AsNoTracking()
                .Include(e => e.BudgetPrimitif)
                .Where(e => e.BudgetPrimitif != null && e.BudgetPrimitif.Status != BudgetPrimitif.Statusbudget.VALIDATED)
                .OrderByDescending(e => e.DateDebut)
                .ToListAsync();
        }

        public async Task<List<PrevisionGeneration>> GetGenerationsAsync(int exerciceCibleId)
        {
            using var context = CreateContext();
            return await context.PrevisionGenerations
                .AsNoTracking()
                .Where(g => g.ExerciceCibleId == exerciceCibleId)
                .OrderByDescending(g => g.DateCreation)
                .ToListAsync();
        }

        public async Task<PrevisionGeneration?> GetGenerationAsync(int generationId)
        {
            using var context = CreateContext();
            var generation = await context.PrevisionGenerations
                .AsNoTracking()
                .Include(g => g.ExerciceCible)
                .Include(g => g.Lignes)
                    .ThenInclude(l => l.Details)
                .AsSplitQuery()
                .FirstOrDefaultAsync(g => g.Id == generationId);

            if (generation != null && generation.Statut == StatutGenerationPrevision.Brouillon)
            {
                var derniers = await ChargerDerniersAppliquesAsync(context, generation.ExerciceCibleId);
                foreach (var ligne in generation.Lignes)
                    ligne.ExistantRemplacable = derniers.TryGetValue(ligne.NommenclatureId, out var p) && p == ligne.MontantExistant;
            }

            return generation;
        }

        /// <summary>
        /// Dernier montant reporté dans le budget de l'exercice cible par une génération appliquée,
        /// par nomenclature. Un montant existant égal à cette valeur n'a pas été retouché depuis :
        /// il peut être remplacé sans écraser une saisie manuelle.
        /// </summary>
        private static async Task<Dictionary<int, decimal>> ChargerDerniersAppliquesAsync(AppDbContext context, int exerciceCibleId)
        {
            var appliques = await context.PrevisionGenereeLignes
                .AsNoTracking()
                .Where(l => l.Generation.ExerciceCibleId == exerciceCibleId
                            && l.Generation.Statut == StatutGenerationPrevision.Appliquee
                            && l.Statut == StatutLignePrevision.Appliquee
                            && l.MontantApplique != null)
                .Select(l => new { l.NommenclatureId, l.MontantApplique, l.Generation.DateApplication })
                .ToListAsync();

            return appliques
                .GroupBy(x => x.NommenclatureId)
                .ToDictionary(g => g.Key, g => g.OrderByDescending(x => x.DateApplication).First().MontantApplique!.Value);
        }

        /// <summary>Poids de la dernière génération pour cet exercice, sinon 40/30/20/10.</summary>
        public async Task<decimal[]> GetPoidsSuggeresAsync(int exerciceCibleId)
        {
            using var context = CreateContext();
            var derniere = await context.PrevisionGenerations
                .AsNoTracking()
                .Where(g => g.ExerciceCibleId == exerciceCibleId)
                .OrderByDescending(g => g.DateCreation)
                .FirstOrDefaultAsync();

            return derniere == null
                ? (decimal[])PoidsParDefaut.Clone()
                : new[] { derniere.PoidsN1, derniere.PoidsN2, derniere.PoidsN3, derniere.PoidsN4 };
        }

        // ═══════════════════════════════════════════════════════════
        // CALCUL (non enregistré)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Calcule une nouvelle génération pour l'exercice cible. Rien n'est enregistré : le
        /// résultat est présenté à l'utilisateur, qui peut l'ajuster avant d'enregistrer ou
        /// d'appliquer.
        /// </summary>
        public async Task<PrevisionGeneration> CalculerAsync(int exerciceCibleId, decimal[] poids, DateOnly dateReference)
        {
            if (!SessionManager.HasPermission(PermissionGenerer))
                throw new UnauthorizedAccessException("Permission Prevision.Generate requise pour générer les prévisions.");

            if (poids.Length != PrevisionCalculator.NombreExercicesHistoriques || poids.Any(p => p < 0) || poids.Sum() <= 0)
                throw new ArgumentException("Les poids doivent être au nombre de 4, positifs ou nuls, et non tous nuls.");

            using var context = CreateContext();

            var cible = await context.Exercices
                .AsNoTracking()
                .Include(e => e.BudgetPrimitif)
                .FirstOrDefaultAsync(e => e.Id == exerciceCibleId)
                ?? throw new InvalidOperationException("Exercice cible introuvable.");

            if (cible.BudgetPrimitif == null)
                throw new InvalidOperationException($"L'exercice {cible.Libelle} n'a pas de budget primitif.");
            if (cible.BudgetPrimitif.Status == BudgetPrimitif.Statusbudget.VALIDATED)
                throw new InvalidOperationException($"Le budget de {cible.Libelle} est déjà validé : il ne peut plus recevoir de prévisions.");

            // 1. Exercices sources : rang = écart d'années avec l'exercice cible (une année manquante
            //    laisse son emplacement vide au lieu de décaler les poids des suivantes).
            var anterieurs = await context.Exercices
                .AsNoTracking()
                .Include(e => e.BudgetPrimitif)
                .Where(e => e.DateDebut < cible.DateDebut)
                .ToListAsync();

            var sources = ConstruireSources(cible, anterieurs, dateReference);
            var budgetsSources = sources
                .Where(s => s.Etat != EtatExerciceSource.Indisponible)
                .ToDictionary(s => anterieurs.First(e => e.Id == s.ExerciceId).BudgetPrimitif!.Id, s => s.Rang);
            var idsBudgetsSources = budgetsSources.Keys.ToList();

            // 2. Nomenclatures : seules les feuilles reçoivent une prévision ; 110 / 662 sont
            //    déduites automatiquement des recettes de fonctionnement.
            var nomenclatures = await context.Nommenclatures.AsNoTracking().ToListAsync();
            var idsParents = nomenclatures.Where(n => n.ParentId.HasValue).Select(n => n.ParentId!.Value).ToHashSet();
            var feuilles = nomenclatures
                .Where(n => !idsParents.Contains(n.Id) && !BudgetLineService.EstLignePrelevement(n))
                .ToDictionary(n => n.Id);

            // 3. Lignes des budgets sources (avec remaniements pour le montant définitif).
            var lignesSources = await context.BudgetLines
                .AsNoTracking()
                .Include(b => b.Remaniements)
                .Where(b => idsBudgetsSources.Contains(b.BudgetPrimitifId))
                .ToListAsync();

            // 4. Encaissements (recettes) et paiements (dépenses) datés, pour la saisonnalité et
            //    le contrôle de cohérence avec le cumul de la ligne.
            var mouvementsRecettes = await context.Mouvements
                .AsNoTracking()
                .Where(m => m.idOrdreRecette != null && idsBudgetsSources.Contains(m.OrdreRecette!.BudgetLine.BudgetPrimitifId))
                .Select(m => new
                {
                    m.OrdreRecette!.BudgetLine.BudgetPrimitifId,
                    m.OrdreRecette.BudgetLine.NommenclatureId,
                    m.Date,
                    m.Montant
                })
                .ToListAsync();

            var mouvementsDepenses = await context.Mouvements
                .AsNoTracking()
                .Where(m => m.idMandat != null && idsBudgetsSources.Contains(m.Mandat!.Engagement.BudgetLine.BudgetPrimitifId))
                .Select(m => new
                {
                    m.Mandat!.Engagement.BudgetLine.BudgetPrimitifId,
                    m.Mandat.Engagement.BudgetLine.NommenclatureId,
                    m.Date,
                    m.Montant
                })
                .ToListAsync();

            var mouvementsParLigne = mouvementsRecettes
                .Concat(mouvementsDepenses)
                .GroupBy(m => (m.BudgetPrimitifId, m.NommenclatureId))
                .ToDictionary(
                    g => g.Key,
                    g => (IReadOnlyList<MouvementDate>)g.Select(m => new MouvementDate(m.Date, m.Montant)).ToList());

            // 5. Montants déjà présents dans le budget cible.
            var existants = await context.BudgetLines
                .AsNoTracking()
                .Where(b => b.BudgetPrimitifId == cible.BudgetPrimitif.Id)
                .GroupBy(b => b.NommenclatureId)
                .Select(g => new { NommenclatureId = g.Key, Montant = g.Sum(b => b.MontantPrevu) })
                .ToDictionaryAsync(x => x.NommenclatureId, x => x.Montant);

            // 6. Une ligne est proposée si elle a un historique exploitable ou existe déjà dans le
            //    budget cible (nouvelle ligne à signaler). Les feuilles jamais utilisées sont ignorées.
            var donneesParNomenclature = new Dictionary<int, Dictionary<int, DonneesLigneExercice>>();
            foreach (var bl in lignesSources.Where(b => feuilles.ContainsKey(b.NommenclatureId)))
            {
                var rang = budgetsSources[bl.BudgetPrimitifId];
                if (!donneesParNomenclature.TryGetValue(bl.NommenclatureId, out var parRang))
                    donneesParNomenclature[bl.NommenclatureId] = parRang = new Dictionary<int, DonneesLigneExercice>();

                parRang[rang] = new DonneesLigneExercice
                {
                    MontantDefinitif = bl.MontantDefinitif,
                    MontantPrevuInitial = bl.MontantPrevu,
                    MontantRealise = bl.MontantEntreSortie,
                    Mouvements = mouvementsParLigne.TryGetValue((bl.BudgetPrimitifId, bl.NommenclatureId), out var mvts)
                        ? mvts
                        : Array.Empty<MouvementDate>()
                };
            }

            var idsLignes = donneesParNomenclature.Keys
                .Concat(existants.Keys.Where(feuilles.ContainsKey))
                .Distinct();

            var generation = new PrevisionGeneration
            {
                ExerciceCibleId = cible.Id,
                ExerciceCible = cible,
                DateReference = dateReference,
                PoidsN1 = poids[0],
                PoidsN2 = poids[1],
                PoidsN3 = poids[2],
                PoidsN4 = poids[3],
                ResumeExercices = ResumerSources(sources),
                Avertissements = DetecterHistoriqueNonVentilable(lignesSources, nomenclatures, idsParents, anterieurs, budgetsSources),
                Statut = StatutGenerationPrevision.Brouillon,
                CreePar = UtilisateurCourant,
                DateCreation = DateTime.Now
            };

            var derniersAppliques = await ChargerDerniersAppliquesAsync(context, cible.Id);

            foreach (var id in idsLignes)
            {
                var n = feuilles[id];
                var ligne = PrevisionCalculator.CalculerLigne(
                    new LigneACalculer
                    {
                        NommenclatureId = n.Id,
                        Code = n.CodeNomenclature,
                        Intitule = n.Intitule ?? string.Empty,
                        Nature = n.Nature,
                        Section = n.Section,
                        MontantExistant = existants.TryGetValue(n.Id, out var existant) ? existant : 0m,
                        DonneesParRang = donneesParNomenclature.TryGetValue(n.Id, out var parRang)
                            ? parRang
                            : new Dictionary<int, DonneesLigneExercice>()
                    },
                    sources,
                    generation.GetPoids);

                ligne.ExistantRemplacable = derniersAppliques.TryGetValue(n.Id, out var precedent) && precedent == ligne.MontantExistant;
                generation.Lignes.Add(ligne);
            }

            generation.Lignes = generation.Lignes
                .OrderBy(l => l.Nature).ThenBy(l => l.Section).ThenBy(l => l.CodeNomenclature, StringComparer.Ordinal)
                .ToList();

            return generation;
        }

        private static List<ExerciceSource> ConstruireSources(Exercice cible, List<Exercice> anterieurs, DateOnly dateReference)
        {
            var sources = new List<ExerciceSource>();
            var anneeCible = cible.DateDebut.Year;

            for (var rang = 1; rang <= PrevisionCalculator.NombreExercicesHistoriques; rang++)
            {
                var annee = anneeCible - rang;
                var ex = anterieurs
                    .Where(e => e.DateDebut.Year == annee)
                    .OrderByDescending(e => e.DateDebut)
                    .FirstOrDefault();

                if (ex == null)
                {
                    sources.Add(Indisponible(rang, annee, null, $"Aucun exercice {annee} enregistré"));
                    continue;
                }

                if (ex.BudgetPrimitif == null || ex.BudgetPrimitif.Status != BudgetPrimitif.Statusbudget.VALIDATED)
                {
                    sources.Add(Indisponible(rang, annee, ex, "Budget primitif non validé (aucune exécution exploitable)"));
                    continue;
                }

                if (dateReference < ex.DateDebut)
                {
                    sources.Add(Indisponible(rang, annee, ex, "Exercice pas encore commencé"));
                    continue;
                }

                var termine = ex.EstCloture || dateReference > ex.DateFin;
                var fraction = termine ? 1m : PrevisionCalculator.CalculerFractionEcoulee(ex.DateDebut, ex.DateFin, dateReference);

                if (!termine && fraction < PrevisionCalculator.FractionEcouleeMinimale)
                {
                    sources.Add(Indisponible(rang, annee, ex,
                        $"Exercice en cours trop peu avancé pour une estimation fiable ({fraction.ToString("P1", Fr)} écoulé)"));
                    continue;
                }

                sources.Add(new ExerciceSource
                {
                    Rang = rang,
                    Annee = annee,
                    ExerciceId = ex.Id,
                    Libelle = ex.Libelle,
                    Etat = termine ? EtatExerciceSource.Termine : EtatExerciceSource.EnCours,
                    DateDebut = ex.DateDebut,
                    DateFin = ex.DateFin,
                    DateReference = dateReference,
                    FractionEcoulee = fraction
                });
            }

            return sources;

            static ExerciceSource Indisponible(int rang, int annee, Exercice? ex, string motif) => new()
            {
                Rang = rang,
                Annee = annee,
                ExerciceId = ex?.Id,
                Libelle = ex?.Libelle,
                Etat = EtatExerciceSource.Indisponible,
                MotifIndisponibilite = motif
            };
        }

        private static string ResumerSources(IEnumerable<ExerciceSource> sources)
        {
            var sb = new StringBuilder();
            foreach (var s in sources.OrderBy(s => s.Rang))
            {
                var etat = s.Etat switch
                {
                    EtatExerciceSource.Termine => "terminé, réalisation constatée",
                    EtatExerciceSource.EnCours => $"en cours ({s.FractionEcoulee.ToString("P1", Fr)} écoulé), réalisation estimée",
                    _ => $"indisponible — {s.MotifIndisponibilite}"
                };
                sb.AppendLine($"N-{s.Rang} ({s.Nom}) : {etat}");
            }
            return sb.ToString().TrimEnd();
        }

        /// <summary>
        /// Repère les montants historiques portés par une nomenclature devenue parente depuis
        /// (ses sous-niveaux n'existaient pas encore) : ils ne peuvent pas être ventilés
        /// automatiquement entre les nouveaux sous-niveaux.
        /// </summary>
        private static string? DetecterHistoriqueNonVentilable(
            List<BudgetLine> lignesSources,
            List<Nommenclature> nomenclatures,
            HashSet<int> idsParents,
            List<Exercice> anterieurs,
            Dictionary<int, int> budgetsSources)
        {
            var parId = nomenclatures.ToDictionary(n => n.Id);
            var enfants = nomenclatures.Where(n => n.ParentId.HasValue)
                .GroupBy(n => n.ParentId!.Value)
                .ToDictionary(g => g.Key, g => g.Select(n => n.Id).ToHashSet());

            var messages = new List<string>();
            foreach (var parBudget in lignesSources.GroupBy(b => b.BudgetPrimitifId))
            {
                var presentes = parBudget.Select(b => b.NommenclatureId).ToHashSet();
                var exercice = anterieurs.FirstOrDefault(e => e.BudgetPrimitif?.Id == parBudget.Key);

                foreach (var bl in parBudget.Where(b => idsParents.Contains(b.NommenclatureId)))
                {
                    if (bl.MontantDefinitif == 0 && bl.MontantEntreSortie == 0) continue;
                    if (enfants[bl.NommenclatureId].Any(presentes.Contains)) continue;

                    messages.Add($"{exercice?.Libelle} — {parId[bl.NommenclatureId].DisplayLabel} : " +
                                 "montants portés avant la création de ses sous-niveaux, non ventilables automatiquement.");
                }
            }

            return messages.Count > 0 ? string.Join("\n", messages) : null;
        }

        // ═══════════════════════════════════════════════════════════
        // ENREGISTREMENT (brouillon)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Enregistre une génération : création si nouvelle, sinon mise à jour des seuls éléments
        /// modifiables par l'utilisateur (montants retenus, sélection, exclusions d'exercices).
        /// </summary>
        public async Task<(bool Success, string Message, PrevisionGeneration? Generation)> EnregistrerAsync(PrevisionGeneration generation)
        {
            if (!SessionManager.HasPermission(PermissionGenerer))
                return (false, "Permission Prevision.Generate requise pour enregistrer une génération.", null);

            try
            {
                using var context = CreateContext();
                var enregistree = await EnregistrerDansContexteAsync(context, generation);
                await context.SaveChangesAsync();

                if (generation.Id == 0)
                {
                    await _auditService.LogAsync(
                        "Génération des prévisions",
                        $"Génération #{enregistree.Id} enregistrée pour l'exercice cible #{generation.ExerciceCibleId} " +
                        $"({generation.Lignes.Count} lignes, poids {generation.PoidsN1}/{generation.PoidsN2}/{generation.PoidsN3}/{generation.PoidsN4})",
                        UtilisateurCourant);
                }

                return (true, "Génération enregistrée.", await GetGenerationAsync(enregistree.Id));
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de l'enregistrement : {ex.Message}", null);
            }
        }

        /// <summary>
        /// Prépare l'insertion / la mise à jour dans le contexte fourni et renvoie l'entité suivie
        /// (lignes incluses) ; son Id est disponible après SaveChanges.
        /// </summary>
        private static async Task<PrevisionGeneration> EnregistrerDansContexteAsync(AppDbContext context, PrevisionGeneration generation)
        {
            if (generation.Id == 0)
            {
                var nouvelle = CopierPourInsertion(generation);
                context.PrevisionGenerations.Add(nouvelle);
                return nouvelle;
            }

            var existante = await context.PrevisionGenerations
                .Include(g => g.Lignes)
                    .ThenInclude(l => l.Details)
                .AsSplitQuery()
                .FirstOrDefaultAsync(g => g.Id == generation.Id)
                ?? throw new InvalidOperationException("Génération introuvable.");

            if (existante.Statut == StatutGenerationPrevision.Appliquee)
                throw new InvalidOperationException("Cette génération a déjà été appliquée : elle est conservée telle quelle pour la traçabilité.");

            var lignesModifiees = generation.Lignes.ToDictionary(l => l.Id);
            foreach (var ligne in existante.Lignes)
            {
                if (!lignesModifiees.TryGetValue(ligne.Id, out var source)) continue;

                ligne.MontantRetenu = source.MontantRetenu;
                ligne.EstSelectionnee = source.EstSelectionnee;
                ligne.ForcerRemplacement = source.ForcerRemplacement;
                ligne.MontantPropose = source.MontantPropose;
                ligne.MontantAjuste = source.MontantAjuste;
                ligne.CoefficientEquilibrage = source.CoefficientEquilibrage;
                ligne.EstVerrouillee = source.EstVerrouillee;
                ligne.Statut = source.Statut;

                var detailsModifies = source.Details.ToDictionary(d => d.Id);
                foreach (var detail in ligne.Details)
                {
                    if (!detailsModifies.TryGetValue(detail.Id, out var d)) continue;
                    detail.EstExcluParUtilisateur = d.EstExcluParUtilisateur;
                    detail.PoidsNormalise = d.PoidsNormalise;
                    detail.Contribution = d.Contribution;
                }
            }

            existante.ResumeEquilibrage = generation.ResumeEquilibrage;
            existante.EquilibreePar = generation.EquilibreePar;
            existante.DateEquilibrage = generation.DateEquilibrage;
            existante.ModifiePar = UtilisateurCourant;
            existante.DateModification = DateTime.Now;
            return existante;
        }

        /// <summary>Copie détachée (sans navigations chargées) pour éviter qu'EF ne tente de réinsérer l'exercice.</summary>
        private static PrevisionGeneration CopierPourInsertion(PrevisionGeneration g) => new()
        {
            ExerciceCibleId = g.ExerciceCibleId,
            DateReference = g.DateReference,
            PoidsN1 = g.PoidsN1,
            PoidsN2 = g.PoidsN2,
            PoidsN3 = g.PoidsN3,
            PoidsN4 = g.PoidsN4,
            ResumeExercices = g.ResumeExercices,
            Avertissements = g.Avertissements,
            ResumeEquilibrage = g.ResumeEquilibrage,
            EquilibreePar = g.EquilibreePar,
            DateEquilibrage = g.DateEquilibrage,
            Statut = StatutGenerationPrevision.Brouillon,
            CreePar = g.CreePar,
            DateCreation = g.DateCreation,
            Lignes = g.Lignes.Select(l => new PrevisionGenereeLigne
            {
                NommenclatureId = l.NommenclatureId,
                CodeNomenclature = l.CodeNomenclature,
                IntituleNomenclature = l.IntituleNomenclature,
                Nature = l.Nature,
                Section = l.Section,
                MontantPropose = l.MontantPropose,
                MontantAjuste = l.MontantAjuste,
                CoefficientEquilibrage = l.CoefficientEquilibrage,
                EstVerrouillee = l.EstVerrouillee,
                MontantRetenu = l.MontantRetenu,
                MontantExistant = l.MontantExistant,
                EstSelectionnee = l.EstSelectionnee,
                ForcerRemplacement = l.ForcerRemplacement,
                Statut = l.Statut,
                AlertesFlags = l.AlertesFlags,
                Alertes = l.Alertes,
                Details = l.Details.Select(d => new PrevisionGenereeDetail
                {
                    Rang = d.Rang,
                    Annee = d.Annee,
                    ExerciceId = d.ExerciceId,
                    LibelleExercice = d.LibelleExercice,
                    EstDisponible = d.EstDisponible,
                    MotifIndisponibilite = d.MotifIndisponibilite,
                    EstExcluParUtilisateur = d.EstExcluParUtilisateur,
                    MontantPrevision = d.MontantPrevision,
                    MontantPrevuInitial = d.MontantPrevuInitial,
                    MontantRealiseConstate = d.MontantRealiseConstate,
                    MontantRealiseRetenu = d.MontantRealiseRetenu,
                    Methode = d.Methode,
                    CoefficientEstimation = d.CoefficientEstimation,
                    ValeurIntermediaire = d.ValeurIntermediaire,
                    PoidsNominal = d.PoidsNominal,
                    PoidsNormalise = d.PoidsNormalise,
                    Contribution = d.Contribution,
                    Commentaire = d.Commentaire
                }).ToList()
            }).ToList()
        };

        // ═══════════════════════════════════════════════════════════
        // APPLICATION AU BUDGET CIBLE
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Reporte les montants retenus dans le budget cible, en une transaction. Une ligne du
        /// budget cible n'est écrite que si elle est vide (absente ou à 0), ou si elle contient
        /// encore exactement le montant appliqué par une génération précédente (donc non retouché
        /// depuis), ou si l'utilisateur a explicitement coché « Remplacer ». Sinon la saisie
        /// manuelle est conservée et la ligne est marquée comme telle.
        /// </summary>
        public async Task<(bool Success, string Message, PrevisionGeneration? Generation)> AppliquerAsync(PrevisionGeneration generation)
        {
            if (!SessionManager.HasPermission(PermissionAppliquer))
                return (false, "Permission Prevision.Apply requise pour appliquer les prévisions au budget.", null);

            try
            {
                using var context = CreateContext();
                var strategy = context.Database.CreateExecutionStrategy();

                var bilan = await strategy.ExecuteAsync(async () =>
                {
                    // Re-créé à chaque tentative : une nouvelle tentative repart d'un état propre.
                    context.ChangeTracker.Clear();
                    await using var transaction = await context.Database.BeginTransactionAsync();

                    // La génération est enregistrée dans la même transaction : si l'application
                    // échoue, ni la trace ni le budget ne sont modifiés.
                    var trace = await EnregistrerDansContexteAsync(context, generation);
                    await context.SaveChangesAsync();

                    var exerciceCible = await context.Exercices
                        .AsNoTracking()
                        .FirstAsync(e => e.Id == trace.ExerciceCibleId);

                    var budget = await context.BudgetsPrimitifs
                        .AsNoTracking()
                        .FirstOrDefaultAsync(b => b.ExerciceId == trace.ExerciceCibleId)
                        ?? throw new InvalidOperationException("Le budget primitif de l'exercice cible est introuvable.");

                    var actuels = await context.BudgetLines
                        .AsNoTracking()
                        .Where(b => b.BudgetPrimitifId == budget.Id)
                        .GroupBy(b => b.NommenclatureId)
                        .Select(g => new { NommenclatureId = g.Key, Montant = g.Sum(b => b.MontantPrevu) })
                        .ToDictionaryAsync(x => x.NommenclatureId, x => x.Montant);

                    // Dernier montant appliqué par une génération antérieure, par nomenclature.
                    var dernierApplique = await ChargerDerniersAppliquesAsync(context, trace.ExerciceCibleId);

                    var aEcrire = new Dictionary<int, decimal>();
                    int nbConservees = 0, nbNonRetenues = 0, nbSansProposition = 0;

                    foreach (var ligne in trace.Lignes)
                    {
                        var montant = ligne.MontantFinal;

                        if (!montant.HasValue)
                        {
                            ligne.Statut = StatutLignePrevision.SansProposition;
                            nbSansProposition++;
                            continue;
                        }

                        if (!ligne.EstSelectionnee)
                        {
                            ligne.Statut = StatutLignePrevision.NonRetenue;
                            nbNonRetenues++;
                            continue;
                        }

                        var actuel = actuels.TryGetValue(ligne.NommenclatureId, out var a) ? a : 0m;
                        ligne.MontantExistant = actuel;

                        var libre = actuel == 0m
                                    || actuel == montant.Value
                                    || (dernierApplique.TryGetValue(ligne.NommenclatureId, out var precedent) && precedent == actuel);

                        if (!libre && !ligne.ForcerRemplacement)
                        {
                            ligne.Statut = StatutLignePrevision.ConserveeSaisieManuelle;
                            nbConservees++;
                            continue;
                        }

                        aEcrire[ligne.NommenclatureId] = PrevisionCalculator.Arrondir(montant.Value);
                    }

                    var ecrites = await BudgetLineService.AppliquerMontantsPrevusAsync(context, budget.Id, aEcrire);
                    await context.SaveChangesAsync();

                    foreach (var ligne in trace.Lignes.Where(l => aEcrire.ContainsKey(l.NommenclatureId)))
                    {
                        ligne.Statut = StatutLignePrevision.Appliquee;
                        ligne.MontantApplique = aEcrire[ligne.NommenclatureId];
                        ligne.BudgetLineId = ecrites[ligne.NommenclatureId].Id;
                    }

                    trace.Statut = StatutGenerationPrevision.Appliquee;
                    trace.AppliqueePar = UtilisateurCourant;
                    trace.DateApplication = DateTime.Now;

                    await context.SaveChangesAsync();
                    await transaction.CommitAsync();

                    return (Id: trace.Id, Ecrites: aEcrire.Count, Conservees: nbConservees,
                            NonRetenues: nbNonRetenues, SansProposition: nbSansProposition,
                            Exercice: exerciceCible.Libelle);
                });

                await _auditService.LogAsync(
                    "Application des prévisions générées",
                    $"Génération #{bilan.Id} appliquée au budget {bilan.Exercice} : {bilan.Ecrites} ligne(s) écrite(s), " +
                    $"{bilan.Conservees} saisie(s) manuelle(s) conservée(s), {bilan.NonRetenues} non retenue(s), " +
                    $"{bilan.SansProposition} sans proposition.",
                    UtilisateurCourant);

                var message =
                    $"Prévisions appliquées au budget {bilan.Exercice}.\n\n" +
                    $"• {bilan.Ecrites} ligne(s) écrite(s)\n" +
                    $"• {bilan.Conservees} saisie(s) manuelle(s) conservée(s)\n" +
                    $"• {bilan.NonRetenues} ligne(s) non retenue(s)\n" +
                    $"• {bilan.SansProposition} ligne(s) sans proposition (saisie manuelle requise)";

                return (true, message, await GetGenerationAsync(bilan.Id));
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de l'application : {ex.Message}", null);
            }
        }
    }
}
