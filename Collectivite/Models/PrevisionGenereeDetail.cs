using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    public enum MethodeRealisation
    {
        /// <summary>Exercice terminé : réalisation réellement constatée.</summary>
        Constatee = 0,

        /// <summary>Exercice en cours : réalisé à date ÷ part habituellement réalisée à cette date.</summary>
        EstimationSaisonniere = 1,

        /// <summary>Exercice en cours : réalisé à date ÷ fraction de l'exercice écoulée.</summary>
        EstimationProportionnelle = 2
    }

    /// <summary>
    /// Contribution d'un exercice historique (N-1 … N-4) à la prévision d'une ligne. Chaque ligne
    /// en a exactement quatre, y compris les exercices indisponibles, pour que la justification
    /// montre aussi ce qui a été écarté et pourquoi.
    /// </summary>
    [Table("PrevisionGenereeDetails")]
    public class PrevisionGenereeDetail
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey(nameof(Ligne))]
        public int PrevisionGenereeLigneId { get; set; }
        public PrevisionGenereeLigne Ligne { get; set; } = null!;

        /// <summary>1 = N-1, 2 = N-2, 3 = N-3, 4 = N-4.</summary>
        public int Rang { get; set; }

        public int Annee { get; set; }

        /// <summary>Exercice source ; null si aucun exercice n'existe pour cette année.</summary>
        public int? ExerciceId { get; set; }

        [MaxLength(100)]
        public string? LibelleExercice { get; set; }

        public bool EstDisponible { get; set; }

        [MaxLength(300)]
        public string? MotifIndisponibilite { get; set; }

        /// <summary>Exclusion manuelle d'un exercice pour cette ligne (ex. année exceptionnelle).</summary>
        public bool EstExcluParUtilisateur { get; set; }

        /// <summary>Prévision de référence : montant définitif (prévu initial + remaniements).</summary>
        public decimal MontantPrevision { get; set; }

        /// <summary>Prévu initial, conservé pour information.</summary>
        public decimal MontantPrevuInitial { get; set; }

        /// <summary>Encaissé (recettes) ou payé (dépenses) enregistré sur la ligne à la date de référence.</summary>
        public decimal MontantRealiseConstate { get; set; }

        /// <summary>Réalisation utilisée dans le calcul (égale au constaté, ou estimation annuelle).</summary>
        public decimal MontantRealiseRetenu { get; set; }

        public MethodeRealisation Methode { get; set; } = MethodeRealisation.Constatee;

        /// <summary>
        /// Diviseur appliqué pour l'estimation : part saisonnière moyenne, ou fraction écoulée de
        /// l'exercice. Null pour une réalisation constatée.
        /// </summary>
        public decimal? CoefficientEstimation { get; set; }

        /// <summary>(Prévision + Réalisation retenue) / 2.</summary>
        public decimal ValeurIntermediaire { get; set; }

        public decimal PoidsNominal { get; set; }

        /// <summary>Poids après normalisation sur les exercices retenus pour cette ligne (0 si écarté).</summary>
        public decimal PoidsNormalise { get; set; }

        /// <summary>ValeurIntermediaire × PoidsNormalise.</summary>
        public decimal Contribution { get; set; }

        /// <summary>Explication en clair (méthode d'estimation, données utilisées).</summary>
        [Column(TypeName = "text")]
        public string? Commentaire { get; set; }

        [NotMapped]
        public bool EstRetenu => EstDisponible && !EstExcluParUtilisateur;

        [NotMapped]
        public string RangLibelle => $"N-{Rang}";

        [NotMapped]
        public string MethodeLibelle => Methode switch
        {
            MethodeRealisation.EstimationSaisonniere => "Estimée (saisonnalité)",
            MethodeRealisation.EstimationProportionnelle => "Estimée (proportionnelle)",
            _ => "Constatée"
        };
    }
}
