using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    /// <summary>
    /// Configuration par modèle : détermine si un modèle (identifié par <see cref="EntityType"/>,
    /// voir <see cref="Models.EntityTypes"/>) supporte les champs dynamiques et/ou les pièces
    /// jointes, ainsi que les limites applicables. C'est la seule table qu'un administrateur
    /// fonctionnel a besoin d'éditer pour activer la fonctionnalité sur un modèle donné.
    /// </summary>
    [Table("ConfigurationsEntites")]
    public class ConfigurationEntite
    {
        [Key]
        public int Id { get; set; }

        /// <summary>Code technique unique du modèle (ex: "Facture"). Voir <see cref="Models.EntityTypes"/>.</summary>
        [Required]
        [MaxLength(100)]
        public string EntityType { get; set; } = null!;

        /// <summary>Libellé affiché à l'écran de configuration (ex: "Facture").</summary>
        [Required]
        [MaxLength(150)]
        public string Libelle { get; set; } = null!;

        public bool ChampsDynamiquesActifs { get; set; }

        public bool PiecesJointesActives { get; set; }

        /// <summary>Nombre maximal de fichiers attachables. Plafond absolu = 5, imposé par le service.</summary>
        [Range(0, 5)]
        public int NombreMaxFichiers { get; set; } = 5;

        /// <summary>Taille maximale d'un fichier, en méga-octets.</summary>
        [Range(0.1, 100)]
        public decimal TailleMaxFichierMo { get; set; } = 5;

        /// <summary>Extensions autorisées, séparées par des virgules (ex: ".pdf,.jpg,.png").</summary>
        [MaxLength(300)]
        public string ExtensionsAutorisees { get; set; } = ".pdf,.jpg,.jpeg,.png,.docx";

        public bool IsActive { get; set; } = true;
    }
}
