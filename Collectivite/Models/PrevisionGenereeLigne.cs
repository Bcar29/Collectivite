using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    public enum StatutLignePrevision
    {
        /// <summary>Montant proposé par le calcul, prêt à être appliqué.</summary>
        Proposee = 0,

        /// <summary>Aucune donnée historique exploitable : saisie manuelle requise.</summary>
        SansProposition = 1,

        /// <summary>Montant reporté dans le budget cible.</summary>
        Appliquee = 2,

        /// <summary>
        /// Non reporté : la ligne du budget cible contenait déjà un montant saisi manuellement
        /// (règle : on ne remplace jamais automatiquement une saisie manuelle).
        /// </summary>
        ConserveeSaisieManuelle = 3,

        /// <summary>Décochée par l'utilisateur : volontairement non reportée.</summary>
        NonRetenue = 4
    }

    /// <summary>Signaux attachés à une ligne générée (cumulables).</summary>
    [Flags]
    public enum AlertePrevision
    {
        Aucune = 0,
        SansHistorique = 1,
        HistoriqueInsuffisant = 2,
        EstimationSaisonniere = 4,
        EstimationProportionnelle = 8,
        EstimationPeuFiable = 16,
        RealisationAtypique = 32,
        TauxRealisationAtypique = 64,
        LigneIntermittente = 128,
        IncoherenceRealisation = 256,
        AucuneRealisationADate = 512
    }

    /// <summary>
    /// Proposition de prévision pour une ligne budgétaire (nomenclature feuille) de l'exercice
    /// cible. Le libellé de la nomenclature est copié pour que la trace reste lisible même si la
    /// nomenclature est renommée plus tard.
    /// </summary>
    [Table("PrevisionGenereeLignes")]
    public class PrevisionGenereeLigne
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey(nameof(Generation))]
        public int PrevisionGenerationId { get; set; }
        public PrevisionGeneration Generation { get; set; } = null!;

        [ForeignKey(nameof(Nommenclature))]
        public int NommenclatureId { get; set; }
        public Nommenclature Nommenclature { get; set; } = null!;

        [MaxLength(20)]
        public string CodeNomenclature { get; set; } = string.Empty;

        [MaxLength(200)]
        public string IntituleNomenclature { get; set; } = string.Empty;

        public NatureType Nature { get; set; }
        public SectionType Section { get; set; }

        /// <summary>Résultat de la moyenne pondérée ; null si aucun exercice n'est exploitable.</summary>
        public decimal? MontantPropose { get; set; }

        /// <summary>
        /// Montant après équilibrage automatique de la section (proposé × coefficient) ; null si la
        /// ligne n'a pas été ajustée.
        /// </summary>
        public decimal? MontantAjuste { get; set; }

        /// <summary>Coefficient d'équilibrage appliqué à la ligne (ressources de la section ÷ dépenses ajustables).</summary>
        public decimal? CoefficientEquilibrage { get; set; }

        /// <summary>Exclut la ligne de l'équilibrage automatique (ex. dépense incompressible).</summary>
        public bool EstVerrouillee { get; set; }

        /// <summary>Montant corrigé par l'utilisateur ; null = on retient le montant ajusté, sinon proposé.</summary>
        public decimal? MontantRetenu { get; set; }

        /// <summary>Montant déjà présent dans le budget cible au moment du calcul.</summary>
        public decimal MontantExistant { get; set; }

        /// <summary>Inclure la ligne lors de l'application au budget.</summary>
        public bool EstSelectionnee { get; set; } = true;

        /// <summary>
        /// Choix explicite de l'utilisateur de remplacer un montant saisi manuellement dans le
        /// budget cible. Jamais activé par défaut.
        /// </summary>
        public bool ForcerRemplacement { get; set; }

        public StatutLignePrevision Statut { get; set; } = StatutLignePrevision.Proposee;

        public AlertePrevision AlertesFlags { get; set; } = AlertePrevision.Aucune;

        /// <summary>Messages d'alerte lisibles, un par ligne.</summary>
        [Column(TypeName = "text")]
        public string? Alertes { get; set; }

        /// <summary>Montant effectivement écrit dans le budget cible lors de l'application.</summary>
        public decimal? MontantApplique { get; set; }

        /// <summary>Ligne du budget cible alimentée lors de l'application.</summary>
        public int? BudgetLineId { get; set; }

        public ICollection<PrevisionGenereeDetail> Details { get; set; } = new List<PrevisionGenereeDetail>();

        /// <summary>Montant de référence avant correction manuelle : ajusté s'il y a eu équilibrage, sinon proposé.</summary>
        [NotMapped]
        public decimal? MontantReference => MontantAjuste ?? MontantPropose;

        /// <summary>Montant qui sera reporté : la correction utilisateur, sinon le montant de référence.</summary>
        [NotMapped]
        public decimal? MontantFinal => MontantRetenu ?? MontantReference;

        [NotMapped]
        public bool EstModifiee => MontantRetenu.HasValue && MontantRetenu != MontantReference;

        /// <summary>
        /// Le montant déjà présent dans le budget cible provient d'une génération précédente non
        /// retouchée : il peut donc être remplacé. Renseigné par le service au chargement (non stocké).
        /// </summary>
        [NotMapped]
        public bool ExistantRemplacable { get; set; }
    }
}
