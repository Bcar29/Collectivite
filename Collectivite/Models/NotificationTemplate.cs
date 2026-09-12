using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;

namespace Collectivite.Models
{
    public enum TypeNotification { Info, Succes, Alerte, Erreur }

    /// <summary>
    /// Modèle configurable d'une notification in-app : le texte (avec placeholders "{Xxx}"
    /// remplacés au moment de la création) et le public visé (tous les utilisateurs disposant
    /// de la permission <see cref="PermissionDestinataire"/>). Seedé par défaut au démarrage
    /// (voir Utils/SeedNotificationTemplates.cs) et éditable ensuite par un administrateur
    /// sans redéploiement.
    /// </summary>
    [Table("NotificationTemplates")]
    public class NotificationTemplate
    {
        [Key]
        public int Id { get; set; }

        [Required, MaxLength(100)]
        public string Code { get; set; } = null!;

        [Required, MaxLength(150)]
        public string Libelle { get; set; } = null!;

        [Required, MaxLength(200)]
        public string Titre { get; set; } = null!;

        [Required, MaxLength(1000)]
        public string Corps { get; set; } = null!;

        [Required, MaxLength(100)]
        public string EntityType { get; set; } = null!;

        [Required, MaxLength(100)]
        public string PermissionDestinataire { get; set; } = null!;

        [Required]
        public TypeNotification Type { get; set; } = TypeNotification.Info;

        public bool IsActive { get; set; } = true;
    }
}
