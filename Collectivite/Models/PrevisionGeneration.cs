using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    public enum StatutGenerationPrevision
    {
        /// <summary>Calcul enregistré, encore modifiable, rien n'a été écrit dans le budget cible.</summary>
        Brouillon = 0,

        /// <summary>Montants retenus reportés dans le budget cible : la génération devient figée (trace).</summary>
        Appliquee = 1
    }

    /// <summary>
    /// Une génération automatique des prévisions d'un exercice cible à partir des exercices
    /// précédents. Conserve les paramètres exacts du calcul (poids, date de référence, état des
    /// exercices sources) afin que chaque montant proposé reste justifiable a posteriori, même si
    /// les données historiques évoluent ensuite.
    /// </summary>
    [Table("PrevisionGenerations")]
    public class PrevisionGeneration
    {
        [Key]
        public int Id { get; set; }

        [ForeignKey(nameof(ExerciceCible))]
        public int ExerciceCibleId { get; set; }
        public Exercice ExerciceCible { get; set; } = null!;

        /// <summary>
        /// Date à laquelle l'avancement de l'exercice en cours a été mesuré (sert à estimer sa
        /// réalisation annuelle).
        /// </summary>
        public DateOnly DateReference { get; set; }

        // Poids nominaux tels que saisis (ex. 40/30/20/10). Ils n'ont pas à totaliser 100 : ils
        // sont normalisés ligne par ligne sur les seuls exercices disponibles.
        public decimal PoidsN1 { get; set; }
        public decimal PoidsN2 { get; set; }
        public decimal PoidsN3 { get; set; }
        public decimal PoidsN4 { get; set; }

        /// <summary>
        /// Résumé lisible de l'état de chaque exercice source au moment du calcul (terminé, en
        /// cours estimé, indisponible et pourquoi).
        /// </summary>
        [Column(TypeName = "text")]
        public string? ResumeExercices { get; set; }

        /// <summary>Avertissements globaux (ex. historique non ventilable sur une nomenclature devenue parente).</summary>
        [Column(TypeName = "text")]
        public string? Avertissements { get; set; }

        /// <summary>
        /// Détail du dernier équilibrage automatique (ressources, dépenses fixes, coefficient par
        /// section) ; null si aucun équilibrage n'a été effectué.
        /// </summary>
        [Column(TypeName = "text")]
        public string? ResumeEquilibrage { get; set; }

        [MaxLength(100)]
        public string? EquilibreePar { get; set; }
        public DateTime? DateEquilibrage { get; set; }

        public StatutGenerationPrevision Statut { get; set; } = StatutGenerationPrevision.Brouillon;

        [MaxLength(100)]
        public string CreePar { get; set; } = string.Empty;
        public DateTime DateCreation { get; set; } = DateTime.Now;

        [MaxLength(100)]
        public string? ModifiePar { get; set; }
        public DateTime? DateModification { get; set; }

        [MaxLength(100)]
        public string? AppliqueePar { get; set; }
        public DateTime? DateApplication { get; set; }

        public ICollection<PrevisionGenereeLigne> Lignes { get; set; } = new List<PrevisionGenereeLigne>();

        public decimal GetPoids(int rang) => rang switch
        {
            1 => PoidsN1,
            2 => PoidsN2,
            3 => PoidsN3,
            4 => PoidsN4,
            _ => 0m
        };

        [NotMapped]
        public string StatutLibelle => Statut == StatutGenerationPrevision.Appliquee ? "Appliquée" : "Brouillon";

        [NotMapped]
        public string DisplayLabel =>
            $"{DateCreation:dd/MM/yyyy HH:mm} — {CreePar} — {StatutLibelle}";
    }
}
