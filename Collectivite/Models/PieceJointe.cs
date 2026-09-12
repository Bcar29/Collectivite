using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    /// <summary>
    /// Pièce jointe générique attachée à un enregistrement (EntityType + EntityId), typiquement
    /// une pièce justificative (facture scannée, bon signé, quittance...). Remplace les colonnes
    /// byte[] auparavant dupliquées sur Facture/Mandat/Engagement/Mouvement/BudgetPrimitif.
    /// Le fichier est stocké sur disque (voir PieceJointeService), pas en BLOB.
    /// </summary>
    [Table("PiecesJointes")]
    public class PieceJointe
    {
        [Key]
        public int Id { get; set; }

        [Required]
        [MaxLength(100)]
        public string EntityType { get; set; } = null!;

        [Required]
        public int EntityId { get; set; }

        [Required]
        [MaxLength(255)]
        public string NomFichierOriginal { get; set; } = null!;

        /// <summary>Chemin complet du fichier sur le disque.</summary>
        [Required]
        [MaxLength(500)]
        public string CheminFichier { get; set; } = null!;

        [MaxLength(10)]
        public string? Extension { get; set; }

        public long TailleOctets { get; set; }

        [MaxLength(300)]
        public string? Description { get; set; }

        public DateTime DateAjout { get; set; } = DateTime.Now;

        [MaxLength(100)]
        public string? AjoutePar { get; set; }

        [NotMapped]
        public string TailleFormatee
        {
            get
            {
                if (TailleOctets < 1024)
                    return $"{TailleOctets} octets";
                if (TailleOctets < 1024 * 1024)
                    return $"{TailleOctets / 1024.0:F2} Ko";
                return $"{TailleOctets / (1024.0 * 1024.0):F2} Mo";
            }
        }
    }
}
