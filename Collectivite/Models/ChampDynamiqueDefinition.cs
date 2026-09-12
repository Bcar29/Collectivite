using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    /// <summary>Type de donnée d'un champ dynamique, détermine la colonne utilisée dans ChampDynamiqueValeur.</summary>
    public enum TypeChampDynamique
    {
        [Display(Name = "Texte")]
        Texte,

        [Display(Name = "Nombre")]
        Nombre,

        [Display(Name = "Date")]
        Date,

        [Display(Name = "Case à cocher")]
        Booleen,

        [Display(Name = "Liste de choix")]
        Liste
    }

    /// <summary>
    /// Définit un champ additionnel pour un modèle donné (<see cref="EntityType"/>).
    /// Une définition est indépendante des enregistrements : elle décrit le champ,
    /// pas sa valeur (voir <see cref="ChampDynamiqueValeur"/>).
    /// </summary>
    [Table("ChampsDynamiquesDefinitions")]
    public class ChampDynamiqueDefinition
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string EntityType { get; set; } = null!;

        /// <summary>Clé technique du champ, unique pour un EntityType donné (ex: "NumeroDossier").</summary>
        [Required]
        [MaxLength(100)]
        public string Code { get; set; } = null!;

        /// <summary>Libellé affiché dans le formulaire.</summary>
        [Required]
        [MaxLength(150)]
        public string Libelle { get; set; } = null!;

        [Required]
        public TypeChampDynamique TypeDonnee { get; set; }

        public bool Obligatoire { get; set; }

        [MaxLength(500)]
        public string? ValeurParDefaut { get; set; }

        /// <summary>Options possibles pour TypeDonnee = Liste, sérialisées en JSON (ex: ["Oui","Non"]).</summary>
        [MaxLength(1000)]
        public string? OptionsJson { get; set; }

        /// <summary>Ordre d'affichage dans le formulaire.</summary>
        public int Ordre { get; set; }

        public bool IsActive { get; set; } = true;
    }
}
