using Collectivite.Models;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    /// <summary>
    /// Centre de notifications in-app, générique (ne connaît aucun modèle métier précis) :
    /// crée des notifications à partir de NotificationTemplate seedés/configurables, résout les
    /// placeholders, détermine les destinataires par permission, et gère la lecture.
    ///
    /// Nommé "NotificationCenterService" (et non "NotificationService") pour ne pas entrer en
    /// collision avec le NotificationService existant, qui gère les toasts Snackbar éphémères
    /// (ShowSuccess/ShowWarning/ShowError) — un système différent et complémentaire.
    /// </summary>
    public class NotificationCenterService
    {
        private AppDbContext CreateContext() => new AppDbContext();

        #region Création (appelée depuis les services métier)

        /// <summary>
        /// Crée une notification pour chaque utilisateur disposant de la permission requise par
        /// le template actif <paramref name="code"/>. Ne fait rien (silencieusement) si le
        /// template est introuvable, désactivé, ou si personne n'a la permission requise —
        /// ceci ne doit jamais faire échouer l'opération métier qui déclenche l'appel.
        /// </summary>
        public async Task CreerDepuisTemplateAsync(string code, string entityType, int entityId, Dictionary<string, string> variables)
        {
            using var context = CreateContext();

            var template = await context.NotificationTemplates
                .FirstOrDefaultAsync(t => t.Code == code && t.IsActive);

            if (template == null) return;

            var titre = ResoudrePlaceholders(template.Titre, variables);
            var corps = ResoudrePlaceholders(template.Corps, variables);

            var destinataireIds = await context.Users
                .Where(u => u.Role != null && u.Role.RolePermissions.Any(rp => rp.Permission.Code == template.PermissionDestinataire))
                .Select(u => u.Id)
                .ToListAsync();

            if (destinataireIds.Count == 0) return;

            var maintenant = DateTime.Now;
            var notifications = destinataireIds.Select(userId => new Notification
            {
                UtilisateurId = userId,
                Titre = titre,
                Corps = corps,
                EntityType = entityType,
                EntityId = entityId,
                Type = template.Type,
                DateCreation = maintenant
            });

            context.Notifications.AddRange(notifications);
            await context.SaveChangesAsync();
        }

        private static string ResoudrePlaceholders(string texte, Dictionary<string, string> variables)
        {
            foreach (var (cle, valeur) in variables)
                texte = texte.Replace("{" + cle + "}", valeur);
            return texte;
        }

        #endregion

        #region Consultation / lecture (utilisateur courant)

        public async Task<List<Notification>> GetMesNotificationsAsync(int max = 30)
        {
            var userId = SessionManager.CurrentUser?.Id;
            if (userId == null) return new List<Notification>();

            using var context = CreateContext();
            return await context.Notifications
                .Where(n => n.UtilisateurId == userId)
                .OrderByDescending(n => n.DateCreation)
                .Take(max)
                .AsNoTracking()
                .ToListAsync();
        }

        public async Task<int> GetNombreNonLuesAsync()
        {
            var userId = SessionManager.CurrentUser?.Id;
            if (userId == null) return 0;

            using var context = CreateContext();
            return await context.Notifications
                .CountAsync(n => n.UtilisateurId == userId && n.DateLecture == null);
        }

        public async Task MarquerCommeLuAsync(int notificationId)
        {
            using var context = CreateContext();
            var notification = await context.Notifications.FindAsync(notificationId);

            if (notification != null && notification.DateLecture == null)
            {
                notification.DateLecture = DateTime.Now;
                await context.SaveChangesAsync();
            }
        }

        public async Task MarquerToutesCommeLuesAsync()
        {
            var userId = SessionManager.CurrentUser?.Id;
            if (userId == null) return;

            using var context = CreateContext();
            var nonLues = await context.Notifications
                .Where(n => n.UtilisateurId == userId && n.DateLecture == null)
                .ToListAsync();

            if (nonLues.Count == 0) return;

            var maintenant = DateTime.Now;
            foreach (var n in nonLues) n.DateLecture = maintenant;

            await context.SaveChangesAsync();
        }

        #endregion

        #region Administration des modèles (Notification.Manage)

        public async Task<List<NotificationTemplate>> GetTemplatesAsync()
        {
            if (!SessionManager.HasPermission("Notification.Manage"))
                throw new UnauthorizedAccessException("Permission Notification.Manage requise pour consulter les modèles de notification.");

            using var context = CreateContext();
            return await context.NotificationTemplates
                .AsNoTracking()
                .OrderBy(t => t.Code)
                .ToListAsync();
        }

        public async Task<(bool Success, string Message)> UpdateTemplateAsync(NotificationTemplate template)
        {
            if (!SessionManager.HasPermission("Notification.Manage"))
                return (false, "Permission Notification.Manage requise pour modifier un modèle de notification.");

            using var context = CreateContext();
            var existing = await context.NotificationTemplates.FindAsync(template.Id);

            if (existing == null)
                return (false, "Modèle de notification introuvable.");

            existing.Titre = template.Titre;
            existing.Corps = template.Corps;
            existing.PermissionDestinataire = template.PermissionDestinataire;
            existing.Type = template.Type;
            existing.IsActive = template.IsActive;

            await context.SaveChangesAsync();

            return (true, "Modèle de notification mis à jour.");
        }

        #endregion
    }
}
