using Collectivite.Models;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Text;

namespace Collectivite.Services
{
    public enum EtatExerciceSource
    {
        Termine,
        EnCours,
        Indisponible
    }

    /// <summary>Un emplacement N-k de l'historique, tel qu'évalué à la date de référence.</summary>
    public sealed class ExerciceSource
    {
        public int Rang { get; init; }
        public int Annee { get; init; }
        public int? ExerciceId { get; init; }
        public string? Libelle { get; init; }
        public EtatExerciceSource Etat { get; init; }
        public string? MotifIndisponibilite { get; init; }
        public DateOnly DateDebut { get; init; }
        public DateOnly DateFin { get; init; }
        public DateOnly DateReference { get; init; }

        /// <summary>Part de l'exercice écoulée à la date de référence (0..1), pour un exercice en cours.</summary>
        public decimal FractionEcoulee { get; init; }

        public string Nom => string.IsNullOrWhiteSpace(Libelle) ? Annee.ToString(CultureInfo.InvariantCulture) : Libelle!;
    }

    public readonly record struct MouvementDate(DateOnly Date, decimal Montant);

    /// <summary>Données d'une ligne budgétaire pour un exercice source donné.</summary>
    public sealed class DonneesLigneExercice
    {
        public decimal MontantDefinitif { get; init; }
        public decimal MontantPrevuInitial { get; init; }

        /// <summary>MontantEntreSortie : encaissé (recettes) ou payé (dépenses).</summary>
        public decimal MontantRealise { get; init; }

        /// <summary>Encaissements / paiements datés rattachés à la ligne (sert à la saisonnalité et au contrôle de cohérence).</summary>
        public IReadOnlyList<MouvementDate> Mouvements { get; init; } = Array.Empty<MouvementDate>();
    }

    /// <summary>Une ligne de l'exercice cible à calculer, avec son historique par rang.</summary>
    public sealed class LigneACalculer
    {
        public int NommenclatureId { get; init; }
        public string Code { get; init; } = string.Empty;
        public string Intitule { get; init; } = string.Empty;
        public NatureType Nature { get; init; }
        public SectionType Section { get; init; }
        public decimal MontantExistant { get; init; }

        /// <summary>Clé = rang (1..4). Rang absent = la ligne n'existe pas dans le budget de cet exercice.</summary>
        public IReadOnlyDictionary<int, DonneesLigneExercice> DonneesParRang { get; init; } =
            new Dictionary<int, DonneesLigneExercice>();
    }

    /// <summary>
    /// Calcul des prévisions proposées. Volontairement sans accès base de données : toutes les
    /// entrées sont fournies explicitement, ce qui rend chaque résultat reproductible et
    /// vérifiable à la main à partir de la trace enregistrée.
    ///
    /// Règle : Prévision proposée = Σ(Vᵢ × wᵢ) / Σ(wᵢ) sur les exercices retenus,
    /// avec Vᵢ = (Prévision définitive + Réalisation) / 2.
    /// </summary>
    public static class PrevisionCalculator
    {
        public const int NombreExercicesHistoriques = 4;

        /// <summary>En deçà, l'exercice en cours est trop peu avancé pour extrapoler une réalisation annuelle.</summary>
        public const decimal FractionEcouleeMinimale = 0.10m;

        /// <summary>Nombre d'exercices terminés requis pour établir un profil saisonnier.</summary>
        public const int ExercicesMinimumSaisonnalite = 2;

        /// <summary>En deçà, diviser par la part saisonnière amplifierait trop le réalisé à date.</summary>
        public const decimal PartSaisonniereMinimale = 0.15m;

        public const decimal RatioAtypiqueHaut = 2.0m;
        public const decimal RatioAtypiqueBas = 0.5m;
        public const decimal TauxRealisationBas = 0.30m;
        public const decimal TauxRealisationHaut = 1.50m;
        public const decimal ToleranceIncoherence = 0.01m;

        private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");

        public static decimal Arrondir(decimal montant) => Math.Round(montant, 2, MidpointRounding.AwayFromZero);

        /// <summary>Part de l'exercice écoulée à la date de référence, bornes incluses.</summary>
        public static decimal CalculerFractionEcoulee(DateOnly debut, DateOnly fin, DateOnly reference)
        {
            var total = fin.DayNumber - debut.DayNumber + 1;
            if (total <= 0) return 1m;
            var ecoule = reference.DayNumber - debut.DayNumber + 1;
            if (ecoule <= 0) return 0m;
            if (ecoule >= total) return 1m;
            return (decimal)ecoule / total;
        }

        // ═══════════════════════════════════════════════════════════
        // CALCUL D'UNE LIGNE
        // ═══════════════════════════════════════════════════════════

        public static PrevisionGenereeLigne CalculerLigne(
            LigneACalculer ligne,
            IReadOnlyList<ExerciceSource> sources,
            Func<int, decimal> poidsNominal)
        {
            var resultat = new PrevisionGenereeLigne
            {
                NommenclatureId = ligne.NommenclatureId,
                CodeNomenclature = ligne.Code,
                IntituleNomenclature = ligne.Intitule,
                Nature = ligne.Nature,
                Section = ligne.Section,
                MontantExistant = ligne.MontantExistant
            };

            var alertes = new List<string>();
            var flags = AlertePrevision.Aucune;

            foreach (var source in sources.OrderBy(s => s.Rang))
            {
                var detail = new PrevisionGenereeDetail
                {
                    Rang = source.Rang,
                    Annee = source.Annee,
                    ExerciceId = source.ExerciceId,
                    LibelleExercice = source.Libelle,
                    PoidsNominal = poidsNominal(source.Rang)
                };

                if (source.Etat == EtatExerciceSource.Indisponible)
                {
                    detail.EstDisponible = false;
                    detail.MotifIndisponibilite = source.MotifIndisponibilite;
                }
                else if (!ligne.DonneesParRang.TryGetValue(source.Rang, out var donnees))
                {
                    detail.EstDisponible = false;
                    detail.MotifIndisponibilite = "Ligne absente du budget de cet exercice";
                }
                else
                {
                    detail.EstDisponible = true;
                    detail.MontantPrevision = donnees.MontantDefinitif;
                    detail.MontantPrevuInitial = donnees.MontantPrevuInitial;
                    detail.MontantRealiseConstate = donnees.MontantRealise;

                    if (source.Etat == EtatExerciceSource.Termine)
                    {
                        detail.Methode = MethodeRealisation.Constatee;
                        detail.MontantRealiseRetenu = donnees.MontantRealise;
                        detail.Commentaire = "Exercice terminé : réalisation constatée.";
                    }
                    else
                    {
                        EstimerRealisationEnCours(ligne, source, sources, donnees, detail, alertes, ref flags);
                    }

                    detail.ValeurIntermediaire = Arrondir((detail.MontantPrevision + detail.MontantRealiseRetenu) / 2m);

                    ControlerCoherence(source, donnees, alertes, ref flags);
                }

                resultat.Details.Add(detail);
            }

            SignalerLigneIntermittente(sources, resultat.Details, alertes, ref flags);
            SignalerRealisationsAtypiques(resultat.Details, alertes, ref flags);

            RecalculerProposition(resultat);

            var nbRetenus = resultat.Details.Count(d => d.EstRetenu && d.PoidsNominal > 0);
            if (nbRetenus == 0)
            {
                flags |= AlertePrevision.SansHistorique;
                alertes.Insert(0, "Nouvelle ligne ou aucun exercice exploitable : saisie manuelle requise.");
            }
            else if (nbRetenus == 1)
            {
                flags |= AlertePrevision.HistoriqueInsuffisant;
                alertes.Insert(0, "Un seul exercice exploitable : la proposition repose sur une seule année.");
            }

            resultat.AlertesFlags = flags;
            resultat.Alertes = alertes.Count > 0 ? string.Join("\n", alertes) : null;
            resultat.Statut = resultat.MontantPropose.HasValue
                ? StatutLignePrevision.Proposee
                : StatutLignePrevision.SansProposition;
            resultat.EstSelectionnee = resultat.MontantPropose.HasValue;

            return resultat;
        }

        /// <summary>
        /// Normalise les poids sur les exercices retenus et recalcule la proposition. Appelée au
        /// calcul initial puis à chaque exclusion / réintégration manuelle d'un exercice.
        /// </summary>
        public static void RecalculerProposition(PrevisionGenereeLigne ligne)
        {
            var sommePoids = ligne.Details
                .Where(d => d.EstRetenu && d.PoidsNominal > 0)
                .Sum(d => d.PoidsNominal);

            foreach (var d in ligne.Details)
            {
                if (sommePoids > 0 && d.EstRetenu && d.PoidsNominal > 0)
                {
                    d.PoidsNormalise = d.PoidsNominal / sommePoids;
                    d.Contribution = d.ValeurIntermediaire * d.PoidsNormalise;
                }
                else
                {
                    d.PoidsNormalise = 0m;
                    d.Contribution = 0m;
                }
            }

            ligne.MontantPropose = sommePoids > 0
                ? Arrondir(ligne.Details.Sum(d => d.Contribution))
                : null;

            // Une ligne déjà équilibrée garde son coefficient : le montant ajusté suit la nouvelle
            // proposition, et l'écart éventuel de la section reste visible jusqu'au prochain équilibrage.
            ligne.MontantAjuste = ligne.CoefficientEquilibrage.HasValue && ligne.MontantPropose.HasValue
                ? Arrondir(ligne.MontantPropose.Value * ligne.CoefficientEquilibrage.Value)
                : null;
            if (!ligne.MontantPropose.HasValue)
                ligne.CoefficientEquilibrage = null;

            if (ligne.Statut == StatutLignePrevision.Proposee || ligne.Statut == StatutLignePrevision.SansProposition)
            {
                ligne.Statut = ligne.MontantPropose.HasValue
                    ? StatutLignePrevision.Proposee
                    : StatutLignePrevision.SansProposition;
            }
        }

        // ═══════════════════════════════════════════════════════════
        // EXERCICE EN COURS : ESTIMATION DE LA RÉALISATION ANNUELLE
        // ═══════════════════════════════════════════════════════════

        private static void EstimerRealisationEnCours(
            LigneACalculer ligne,
            ExerciceSource source,
            IReadOnlyList<ExerciceSource> sources,
            DonneesLigneExercice donnees,
            PrevisionGenereeDetail detail,
            List<string> alertes,
            ref AlertePrevision flags)
        {
            var f = source.FractionEcoulee;
            var realiseADate = donnees.MontantRealise;
            var entete = $"Exercice en cours ({f.ToString("P1", Fr)} écoulé au {source.DateReference:dd/MM/yyyy}) : réalisé à date {realiseADate.ToString("N2", Fr)}";

            // Profil saisonnier : sur chaque exercice terminé, part de la réalisation annuelle
            // atteinte au même stade de l'exercice. On compare des parts (pas des montants), ce
            // qui reste valable même si le niveau de la ligne a évolué d'une année sur l'autre.
            var parts = new List<(string Nom, decimal Part)>();
            foreach (var autre in sources.Where(s => s.Etat == EtatExerciceSource.Termine).OrderBy(s => s.Rang))
            {
                if (!ligne.DonneesParRang.TryGetValue(autre.Rang, out var autresDonnees))
                    continue;

                var totalAnnuel = autresDonnees.Mouvements.Sum(m => m.Montant);
                if (totalAnnuel <= 0)
                    continue;

                var duree = autre.DateFin.DayNumber - autre.DateDebut.DayNumber + 1;
                var joursEquivalents = Math.Max(1, (int)Math.Round(f * duree, MidpointRounding.AwayFromZero));
                var dateEquivalente = autre.DateDebut.AddDays(joursEquivalents - 1);
                var aDate = autresDonnees.Mouvements.Where(m => m.Date <= dateEquivalente).Sum(m => m.Montant);

                parts.Add((autre.Nom, aDate / totalAnnuel));
            }

            decimal estimation;

            if (parts.Count >= ExercicesMinimumSaisonnalite && parts.Average(p => p.Part) >= PartSaisonniereMinimale)
            {
                var partMoyenne = parts.Average(p => p.Part);
                estimation = realiseADate / partMoyenne;
                detail.Methode = MethodeRealisation.EstimationSaisonniere;
                detail.CoefficientEstimation = partMoyenne;

                var detailParts = string.Join(", ", parts.Select(p => $"{p.Nom} : {p.Part.ToString("P1", Fr)}"));
                detail.Commentaire =
                    $"{entete} ÷ part habituellement réalisée à cette date {partMoyenne.ToString("P1", Fr)} ({detailParts}) " +
                    $"= {Arrondir(estimation).ToString("N2", Fr)}.";

                flags |= AlertePrevision.EstimationSaisonniere;
                alertes.Add($"{source.Nom} : réalisation annuelle estimée selon la saisonnalité des exercices précédents.");
            }
            else
            {
                estimation = f > 0 ? realiseADate / f : realiseADate;
                detail.Methode = MethodeRealisation.EstimationProportionnelle;
                detail.CoefficientEstimation = f;

                string raison;
                if (parts.Count >= ExercicesMinimumSaisonnalite)
                {
                    var partMoyenne = parts.Average(p => p.Part);
                    raison = $"saisonnalité non retenue : la part habituellement réalisée à cette date est trop faible ({partMoyenne.ToString("P1", Fr)})";
                    flags |= AlertePrevision.EstimationPeuFiable;
                    alertes.Add($"{source.Nom} : estimation peu fiable, la ligne se réalise habituellement tard dans l'exercice.");
                }
                else
                {
                    raison = $"historique insuffisant pour la saisonnalité ({parts.Count} exercice(s) terminé(s) exploitable(s), {ExercicesMinimumSaisonnalite} requis)";
                }

                detail.Commentaire =
                    $"{entete} ÷ fraction écoulée {f.ToString("P1", Fr)} = {Arrondir(estimation).ToString("N2", Fr)} " +
                    $"(annualisation proportionnelle ; {raison}).";

                flags |= AlertePrevision.EstimationProportionnelle;
                alertes.Add($"{source.Nom} : réalisation annuelle estimée par annualisation proportionnelle (estimation).");
            }

            // Une estimation ne peut pas être inférieure à ce qui est déjà réalisé.
            if (estimation < realiseADate)
                estimation = realiseADate;

            detail.MontantRealiseRetenu = Arrondir(estimation);

            if (realiseADate == 0)
            {
                flags |= AlertePrevision.AucuneRealisationADate;
                alertes.Add($"{source.Nom} : aucune réalisation enregistrée à date, la réalisation estimée est nulle.");
            }
        }

        // ═══════════════════════════════════════════════════════════
        // CONTRÔLES ET SIGNALEMENTS (jamais de correction automatique)
        // ═══════════════════════════════════════════════════════════

        /// <summary>
        /// Le montant réalisé de la ligne est un cumul tenu à jour au fil des opérations ; on le
        /// confronte aux encaissements / paiements réellement enregistrés pour repérer un cumul
        /// désynchronisé (ex. opération modifiée ou supprimée sans mise à jour du cumul).
        /// </summary>
        private static void ControlerCoherence(
            ExerciceSource source,
            DonneesLigneExercice donnees,
            List<string> alertes,
            ref AlertePrevision flags)
        {
            var totalMouvements = donnees.Mouvements.Sum(m => m.Montant);
            var ecart = Math.Abs(totalMouvements - donnees.MontantRealise);
            var reference = Math.Max(Math.Abs(totalMouvements), Math.Abs(donnees.MontantRealise));

            if (ecart > 1m && ecart > reference * ToleranceIncoherence)
            {
                flags |= AlertePrevision.IncoherenceRealisation;
                alertes.Add(
                    $"{source.Nom} : réalisation enregistrée sur la ligne ({donnees.MontantRealise.ToString("N2", Fr)}) " +
                    $"différente du total des encaissements/paiements ({totalMouvements.ToString("N2", Fr)}). " +
                    $"Le montant de la ligne est utilisé.");
            }
        }

        private static void SignalerLigneIntermittente(
            IReadOnlyList<ExerciceSource> sources,
            IEnumerable<PrevisionGenereeDetail> details,
            List<string> alertes,
            ref AlertePrevision flags)
        {
            var exploitables = sources.Where(s => s.Etat != EtatExerciceSource.Indisponible).Select(s => s.Rang).ToHashSet();
            var exploitablesDetails = details.Where(d => exploitables.Contains(d.Rang)).ToList();

            var absentes = exploitablesDetails.Where(d => !d.EstDisponible).ToList();
            if (absentes.Count > 0 && absentes.Count < exploitablesDetails.Count)
            {
                flags |= AlertePrevision.LigneIntermittente;
                var annees = string.Join(", ", absentes.Select(d => d.LibelleExercice ?? d.Annee.ToString(CultureInfo.InvariantCulture)));
                alertes.Add($"Ligne intermittente : absente de {annees} (exercice(s) écarté(s) pour cette ligne, poids renormalisés).");
            }
        }

        private static void SignalerRealisationsAtypiques(
            IEnumerable<PrevisionGenereeDetail> details,
            List<string> alertes,
            ref AlertePrevision flags)
        {
            var disponibles = details.Where(d => d.EstDisponible).ToList();

            foreach (var d in disponibles)
            {
                var nom = d.LibelleExercice ?? d.Annee.ToString(CultureInfo.InvariantCulture);
                var suffixe = d.Methode == MethodeRealisation.Constatee ? string.Empty : " (estimée)";

                var autres = disponibles.Where(o => o != d).Select(o => o.MontantRealiseRetenu).ToList();
                if (autres.Count >= 2)
                {
                    var mediane = Mediane(autres);
                    if (mediane > 0)
                    {
                        var ratio = d.MontantRealiseRetenu / mediane;
                        if (ratio > RatioAtypiqueHaut || ratio < RatioAtypiqueBas)
                        {
                            flags |= AlertePrevision.RealisationAtypique;
                            var sens = ratio > RatioAtypiqueHaut ? "élevée" : "faible";
                            alertes.Add(
                                $"{nom} : réalisation{suffixe} exceptionnellement {sens} ({d.MontantRealiseRetenu.ToString("N2", Fr)}), " +
                                $"soit {ratio.ToString("N2", Fr)} × la médiane des autres exercices ({mediane.ToString("N2", Fr)}).");
                        }
                    }
                }

                if (d.MontantPrevision > 0)
                {
                    var taux = d.MontantRealiseRetenu / d.MontantPrevision;
                    if (taux > TauxRealisationHaut || taux < TauxRealisationBas)
                    {
                        flags |= AlertePrevision.TauxRealisationAtypique;
                        alertes.Add($"{nom} : taux de réalisation{suffixe} de {taux.ToString("P0", Fr)}.");
                    }
                }
                else if (d.MontantRealiseRetenu > 0)
                {
                    flags |= AlertePrevision.TauxRealisationAtypique;
                    alertes.Add($"{nom} : réalisation{suffixe} sans prévision.");
                }
            }
        }

        private static decimal Mediane(List<decimal> valeurs)
        {
            var tri = valeurs.OrderBy(v => v).ToList();
            var milieu = tri.Count / 2;
            return tri.Count % 2 == 1 ? tri[milieu] : (tri[milieu - 1] + tri[milieu]) / 2m;
        }

        // ═══════════════════════════════════════════════════════════
        // ÉQUILIBRAGE PAR SECTION
        // ═══════════════════════════════════════════════════════════

        /// <summary>Part des recettes de fonctionnement prélevée vers l'investissement (lignes 110 / 662).</summary>
        public const decimal TauxPrelevement = 0.6m;

        /// <summary>
        /// La ligne sera écrite dans le budget lors de l'application (même règle que
        /// PrevisionBudgetaireService.AppliquerAsync) ; sinon le budget garde son montant existant.
        /// </summary>
        public static bool SeraEcrite(PrevisionGenereeLigne l) =>
            l.EstSelectionnee
            && l.MontantFinal.HasValue
            && (l.MontantExistant == 0m
                || l.ExistantRemplacable
                || l.ForcerRemplacement
                || l.MontantExistant == l.MontantFinal.Value);

        /// <summary>Montant que portera la ligne dans le budget cible après application.</summary>
        public static decimal MontantProjete(PrevisionGenereeLigne l) =>
            SeraEcrite(l) ? l.MontantFinal!.Value : l.MontantExistant;

        /// <summary>
        /// Dépense que l'équilibrage peut faire varier : écrite à l'application, non verrouillée,
        /// non corrigée à la main, avec une proposition strictement positive (base de la proportion).
        /// </summary>
        public static bool EstAjustable(PrevisionGenereeLigne l) =>
            l.Nature == NatureType.Depense
            && !l.EstVerrouillee
            && !l.MontantRetenu.HasValue
            && l.MontantPropose is > 0m
            && SeraEcrite(l);

        public sealed record EquilibreSection(
            SectionType Section,
            decimal Ressources,
            decimal DepensesFixes,
            decimal BaseAjustable,
            decimal? Coefficient,
            decimal DepensesApres,
            int NombreLignesAjustees,
            string? Erreur);

        /// <summary>Ressources et dépenses projetées d'une section, telles que le budget les portera après application.</summary>
        public static (decimal Ressources, decimal Depenses) ProjeterSection(IEnumerable<PrevisionGenereeLigne> lignes, SectionType section)
        {
            var liste = lignes.ToList();
            decimal Somme(NatureType n, SectionType s) => liste.Where(l => l.Nature == n && l.Section == s).Sum(MontantProjete);

            var recettesFonctionnement = Somme(NatureType.Recette, SectionType.Fonctionnement);
            var recettesInvestissement = Somme(NatureType.Recette, SectionType.Investissement);

            // Fonctionnement : 60 % des recettes partent en prélèvement (662), il reste 40 % pour les
            // dépenses. Investissement : recettes propres + prélèvement reçu (110). La part
            // fonctionnement est arrondie au centime et l'investissement prend le complément, pour que
            // le total recettes = total dépenses exigé à l'approbation soit exact.
            var ressourcesFonctionnement = Arrondir(recettesFonctionnement * (1 - TauxPrelevement));
            var ressources = section == SectionType.Fonctionnement
                ? ressourcesFonctionnement
                : recettesFonctionnement + recettesInvestissement - ressourcesFonctionnement;

            return (ressources, Somme(NatureType.Depense, section));
        }

        /// <summary>
        /// Équilibre chaque section en faisant varier proportionnellement les dépenses ajustables
        /// (hausse ou baisse) pour qu'elles égalent exactement les ressources de la section. Les
        /// recettes, les lignes verrouillées, corrigées à la main, décochées ou conservées (saisie
        /// manuelle existante) ne bougent jamais. Repart toujours de la proposition : relancer
        /// l'équilibrage donne le même résultat.
        /// </summary>
        public static IReadOnlyList<EquilibreSection> Equilibrer(PrevisionGeneration generation)
        {
            foreach (var l in generation.Lignes)
            {
                l.MontantAjuste = null;
                l.CoefficientEquilibrage = null;
            }

            var resultats = new List<EquilibreSection>();
            foreach (var section in new[] { SectionType.Fonctionnement, SectionType.Investissement })
            {
                var (ressources, _) = ProjeterSection(generation.Lignes, section);
                var depenses = generation.Lignes.Where(l => l.Nature == NatureType.Depense && l.Section == section).ToList();
                var ajustables = depenses.Where(EstAjustable).ToList();
                var fixes = depenses.Except(ajustables).Sum(MontantProjete);
                var baseAjustable = ajustables.Sum(l => l.MontantPropose!.Value);
                var cible = ressources - fixes;

                string? erreur = null;
                if (baseAjustable == 0m && cible != 0m)
                    erreur = "aucune dépense ajustable (toutes verrouillées, corrigées, décochées ou conservées)";
                else if (cible < 0m)
                    erreur = $"les dépenses fixes ({fixes.ToString("N2", Fr)}) dépassent déjà les ressources ({ressources.ToString("N2", Fr)}) : " +
                             "déverrouillez ou réduisez des dépenses";

                if (erreur != null || baseAjustable == 0m)
                {
                    resultats.Add(new EquilibreSection(section, ressources, fixes, baseAjustable, null, fixes, 0, erreur));
                    continue;
                }

                var coefficient = cible / baseAjustable;
                foreach (var l in ajustables)
                {
                    l.CoefficientEquilibrage = coefficient;
                    l.MontantAjuste = Arrondir(l.MontantPropose!.Value * coefficient);
                }

                // Reliquat d'arrondi au centime porté par la plus grosse ligne : égalité exacte.
                var reliquat = cible - ajustables.Sum(l => l.MontantAjuste!.Value);
                if (reliquat != 0m)
                {
                    var principale = ajustables.OrderByDescending(l => l.MontantAjuste).First();
                    principale.MontantAjuste += reliquat;
                }

                resultats.Add(new EquilibreSection(section, ressources, fixes, baseAjustable, coefficient,
                    fixes + ajustables.Sum(l => l.MontantAjuste!.Value), ajustables.Count, null));
            }

            return resultats;
        }

        public static string ResumerEquilibrage(IEnumerable<EquilibreSection> sections, string utilisateur, DateTime date)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"Équilibrage du {date:dd/MM/yyyy HH:mm} par {utilisateur} (dépenses ajustables variées proportionnellement) :");
            foreach (var s in sections)
            {
                var nom = s.Section == SectionType.Fonctionnement
                    ? "Fonctionnement (ressources = 40 % des recettes de fonctionnement)"
                    : "Investissement (ressources = recettes d'investissement + 60 % des recettes de fonctionnement)";

                sb.Append($"• {nom} : ressources {s.Ressources.ToString("N2", Fr)}, dépenses fixes {s.DepensesFixes.ToString("N2", Fr)}, " +
                          $"dépenses ajustables proposées {s.BaseAjustable.ToString("N2", Fr)}");

                if (s.Erreur != null)
                    sb.AppendLine($" — non équilibrée : {s.Erreur}.");
                else if (s.Coefficient.HasValue)
                    sb.AppendLine($" → coefficient {s.Coefficient.Value.ToString("N6", Fr)} sur {s.NombreLignesAjustees} ligne(s), " +
                                  $"dépenses {s.DepensesApres.ToString("N2", Fr)}.");
                else
                    sb.AppendLine(" — déjà équilibrée.");
            }
            return sb.ToString().TrimEnd();
        }

        // ═══════════════════════════════════════════════════════════
        // EXPLICATION EN CLAIR
        // ═══════════════════════════════════════════════════════════

        /// <summary>Justification complète et lisible d'une proposition, reconstruite depuis la trace.</summary>
        public static string ConstruireExplication(PrevisionGenereeLigne ligne)
        {
            var sb = new StringBuilder();
            sb.AppendLine($"{ligne.CodeNomenclature} – {ligne.IntituleNomenclature}");
            sb.AppendLine("Formule : Prévision proposée = Σ(Vᵢ × wᵢ) / Σwᵢ sur les exercices retenus, " +
                          "avec Vᵢ = (Prévision définitive + Réalisation) / 2.");
            sb.AppendLine();

            var retenus = ligne.Details.Where(d => d.EstRetenu && d.PoidsNominal > 0).OrderBy(d => d.Rang).ToList();
            var sommePoids = retenus.Sum(d => d.PoidsNominal);

            foreach (var d in ligne.Details.OrderBy(d => d.Rang))
            {
                var nom = $"{d.RangLibelle} ({d.LibelleExercice ?? d.Annee.ToString(CultureInfo.InvariantCulture)})";

                if (!d.EstDisponible)
                {
                    sb.AppendLine($"{nom} : écarté — {d.MotifIndisponibilite}.");
                    continue;
                }

                var v = $"V = ({d.MontantPrevision.ToString("N2", Fr)} + {d.MontantRealiseRetenu.ToString("N2", Fr)}) / 2 = {d.ValeurIntermediaire.ToString("N2", Fr)}";

                if (d.EstExcluParUtilisateur)
                {
                    sb.AppendLine($"{nom} : {v} — exclu manuellement.");
                }
                else if (d.PoidsNominal <= 0)
                {
                    sb.AppendLine($"{nom} : {v} — poids nul, non pris en compte.");
                }
                else
                {
                    sb.AppendLine($"{nom} : {v} ; poids {d.PoidsNominal.ToString("N2", Fr)} → {d.PoidsNormalise.ToString("P2", Fr)} ; " +
                                  $"contribution {Arrondir(d.Contribution).ToString("N2", Fr)}");
                }

                if (d.Methode != MethodeRealisation.Constatee && !string.IsNullOrWhiteSpace(d.Commentaire))
                    sb.AppendLine($"    {d.Commentaire}");
            }

            sb.AppendLine();
            if (ligne.MontantPropose.HasValue && retenus.Count > 0)
            {
                var numerateur = string.Join(" + ", retenus.Select(d =>
                    $"{d.ValeurIntermediaire.ToString("N2", Fr)} × {d.PoidsNominal.ToString("N2", Fr)}"));
                sb.AppendLine($"Prévision proposée = ({numerateur}) / {sommePoids.ToString("N2", Fr)} = {ligne.MontantPropose.Value.ToString("N2", Fr)}");
            }
            else
            {
                sb.AppendLine("Aucune proposition : aucun exercice exploitable pour cette ligne.");
            }

            if (ligne.MontantAjuste.HasValue && ligne.CoefficientEquilibrage.HasValue && ligne.MontantPropose.HasValue)
            {
                var section = ligne.Section == SectionType.Fonctionnement ? "fonctionnement" : "investissement";
                sb.AppendLine($"Équilibrage de la section {section} : {ligne.MontantPropose.Value.ToString("N2", Fr)} × " +
                              $"{ligne.CoefficientEquilibrage.Value.ToString("N6", Fr)} = {ligne.MontantAjuste.Value.ToString("N2", Fr)}");
            }
            else if (ligne.EstVerrouillee && ligne.Nature == NatureType.Depense)
            {
                sb.AppendLine("Ligne verrouillée : exclue de l'équilibrage automatique.");
            }

            if (ligne.EstModifiee)
                sb.AppendLine($"Montant retenu par l'utilisateur : {ligne.MontantRetenu!.Value.ToString("N2", Fr)}");

            return sb.ToString().TrimEnd();
        }
    }
}
