using Collectivite.Models;
using Collectivite.Utils;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    /// <summary>
    /// Gère la configuration par modèle (ConfigurationEntite) : c'est elle qui détermine
    /// si un modèle donné supporte les champs dynamiques et/ou les pièces jointes, et avec
    /// quelles limites. Consommée par ChampDynamiqueService et PieceJointeService pour
    /// appliquer les règles sans dupliquer de logique par modèle.
    /// </summary>
    public class ConfigurationEntiteService
    {
        private AppDbContext CreateContext() => new AppDbContext();

        public async Task<List<ConfigurationEntite>> GetAllAsync()
        {
            if (!SessionManager.HasPermission("ConfigurationEntite.View"))
                throw new UnauthorizedAccessException("Permission ConfigurationEntite.View requise pour consulter les configurations.");

            using var context = CreateContext();
            return await context.ConfigurationsEntites
                .AsNoTracking()
                .OrderBy(c => c.Libelle)
                .ToListAsync();
        }

        /// <summary>
        /// Lecture interne utilisée par les autres services pour vérifier les règles
        /// applicables à un modèle. Volontairement sans contrôle de permission : elle ne
        /// renvoie que des métadonnées de configuration, jamais des données métier.
        /// </summary>
        public async Task<ConfigurationEntite?> GetByEntityTypeAsync(string entityType)
        {
            using var context = CreateContext();
            return await context.ConfigurationsEntites
                .AsNoTracking()
                .FirstOrDefaultAsync(c => c.EntityType == entityType && c.IsActive);
        }

        public async Task<(bool Success, string Message)> UpdateAsync(ConfigurationEntite configuration)
        {
            if (!SessionManager.HasPermission("ConfigurationEntite.Edit"))
                return (false, "Permission ConfigurationEntite.Edit requise pour modifier une configuration.");

            using var context = CreateContext();

            try
            {
                var existing = await context.ConfigurationsEntites.FindAsync(configuration.Id);
                if (existing == null)
                    return (false, "Configuration introuvable.");

                existing.ChampsDynamiquesActifs = configuration.ChampsDynamiquesActifs;
                existing.PiecesJointesActives = configuration.PiecesJointesActives;
                // Plafond absolu = 5, jamais contournable même par une valeur incohérente venant de l'appelant.
                existing.NombreMaxFichiers = Math.Clamp(configuration.NombreMaxFichiers, 0, 5);
                existing.TailleMaxFichierMo = configuration.TailleMaxFichierMo;
                existing.ExtensionsAutorisees = configuration.ExtensionsAutorisees;
                existing.IsActive = configuration.IsActive;

                await context.SaveChangesAsync();
                return (true, "Configuration mise à jour avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de la mise à jour : {ex.Message}");
            }
        }
    }
}
