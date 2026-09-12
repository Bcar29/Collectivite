using System;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    /// <summary>
    /// Une notification in-app, déjà résolue (placeholders remplacés) au moment de sa création
    /// à partir d'un NotificationTemplate — reste donc fidèle même si le modèle est modifié après
    /// coup. EntityType/EntityId réutilisent le pattern générique existant (voir EntityTypes) pour
    /// permettre un clic → navigation vers la fiche source.
    /// </summary>
    [Table("Notifications")]
    public class Notification
    {
        [Key]
        public int Id { get; set; }

        [Required]
        public int UtilisateurId { get; set; }
        public User Utilisateur { get; set; } = null!;

        [Required, MaxLength(200)]
        public string Titre { get; set; } = null!;

        [Required, MaxLength(1000)]
        public string Corps { get; set; } = null!;

        [Required, MaxLength(100)]
        public string EntityType { get; set; } = null!;

        public int EntityId { get; set; }

        [Required]
        public TypeNotification Type { get; set; } = TypeNotification.Info;

        public DateTime DateCreation { get; set; } = DateTime.Now;

        public DateTime? DateLecture { get; set; }

        [NotMapped]
        public bool EstLue => DateLecture.HasValue;
    }
}
