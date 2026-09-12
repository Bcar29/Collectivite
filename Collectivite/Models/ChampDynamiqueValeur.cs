using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    /// <summary>
    /// Valeur d'un champ dynamique pour un enregistrement précis (EntityType + EntityId).
    /// Colonnes typées (plutôt qu'une colonne texte unique) pour rester requêtable/indexable
    /// en base ; la colonne réellement utilisée est déterminée par ChampDynamiqueDefinition.TypeDonnee.
    /// </summary>
    [Table("ChampsDynamiquesValeurs")]
    public class ChampDynamiqueValeur
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [ForeignKey(nameof(Definition))]
        public int ChampDynamiqueDefinitionId { get; set; }
        public ChampDynamiqueDefinition Definition { get; set; } = null!;

        /// <summary>Dénormalisé depuis Definition.EntityType pour permettre des requêtes directes.</summary>
        [Required]
        [MaxLength(100)]
        public string EntityType { get; set; } = null!;

        [Required]
        public int EntityId { get; set; }

        public string? ValeurTexte { get; set; }

        public decimal? ValeurNombre { get; set; }

        public DateTime? ValeurDate { get; set; }

        public bool? ValeurBooleenne { get; set; }
    }
}
