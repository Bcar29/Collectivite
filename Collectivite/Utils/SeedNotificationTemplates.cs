using Collectivite.Models;
using Collectivite.Services;
using System.Linq;

namespace Collectivite.Utils
{
    /// <summary>
    /// Modèles de notification in-app seedés par défaut au démarrage (idempotent, vérifié par
    /// Code). Un administrateur peut ensuite modifier le texte, le destinataire (permission
    /// requise) ou désactiver chaque modèle sans redéploiement — voir NotificationService et la
    /// permission "Notification.Manage".
    ///
    /// Pilote : cycle de vie du Mandat (créé → validé → payé), qui correspond au circuit
    /// SG/SFL (créent) → Maire (valide) → Receveur (paie) déjà en place dans SeedRolesPermissions.
    /// </summary>
    public static class SeedNotificationTemplates
    {
        private static readonly NotificationTemplate[] DefaultTemplates =
        {
            new NotificationTemplate
            {
                Code = "Mandat.Cree",
                Libelle = "Mandat créé",
                Titre = "Nouveau mandat à valider",
                Corps = "Le mandat {NumeroMandat} d'un montant net de {MontantNet} GNF a été créé et attend votre validation.",
                EntityType = EntityTypes.Mandat,
                PermissionDestinataire = "Valider.validate",
                Type = TypeNotification.Info,
                IsActive = true
            },
            new NotificationTemplate
            {
                Code = "Mandat.Valide",
                Libelle = "Mandat validé",
                Titre = "Mandat validé, prêt à payer",
                Corps = "Le mandat {NumeroMandat} a été validé et peut désormais être payé.",
                EntityType = EntityTypes.Mandat,
                PermissionDestinataire = "GestionComptable.Access",
                Type = TypeNotification.Succes,
                IsActive = true
            },
            new NotificationTemplate
            {
                Code = "Mandat.Paye",
                Libelle = "Mandat payé",
                Titre = "Mandat payé",
                Corps = "Le mandat {NumeroMandat} a été intégralement payé.",
                EntityType = EntityTypes.Mandat,
                PermissionDestinataire = "Mandat.Create",
                Type = TypeNotification.Succes,
                IsActive = true
            },
        };

        public static void Seed(AppDbContext db)
        {
            foreach (var template in DefaultTemplates)
            {
                if (!db.NotificationTemplates.Any(t => t.Code == template.Code))
                {
                    db.NotificationTemplates.Add(new NotificationTemplate
                    {
                        Code = template.Code,
                        Libelle = template.Libelle,
                        Titre = template.Titre,
                        Corps = template.Corps,
                        EntityType = template.EntityType,
                        PermissionDestinataire = template.PermissionDestinataire,
                        Type = template.Type,
                        IsActive = template.IsActive
                    });
                }
            }

            db.SaveChanges();
        }
    }
}
