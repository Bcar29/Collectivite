using Collectivite.Models;
using Collectivite.Utils;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    /// <summary>
    /// Service générique de gestion des pièces jointes, utilisé de façon identique par tous
    /// les modèles configurés (Facture, Mandat, Tiers, ...). Les fichiers sont stockés sur
    /// disque (même approche que DocumentTiersService), pas en BLOB en base.
    ///
    /// Toutes les règles (activation, extensions, taille max, nombre max) viennent de
    /// ConfigurationEntite et sont appliquées ici uniquement : aucun modèle appelant n'a à
    /// réimplémenter ces contrôles.
    /// </summary>
    public class PieceJointeService
    {
        private readonly string _basePath;
        private readonly ConfigurationEntiteService _configService = new();

        /// <summary>Plafond absolu, jamais dépassable même si une configuration incohérente était enregistrée en base.</summary>
        private const int PlafondAbsoluFichiers = 5;

        public PieceJointeService()
        {
            // Dossier partagé (réseau) configuré via l'écran "Configuration serveur", pour que les
            // fichiers restent accessibles depuis n'importe quel poste connecté à la même base
            // centrale. Repli sur un dossier local si non configuré (usage mono-poste).
            var dossierPartage = Security.RegistryManager.GetSharedFilesPath();
            _basePath = !string.IsNullOrWhiteSpace(dossierPartage)
                ? Path.Combine(dossierPartage, "PiecesJointes")
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Collectivite", "PiecesJointes");

            if (!Directory.Exists(_basePath))
                Directory.CreateDirectory(_basePath);
        }

        private AppDbContext CreateContext() => new AppDbContext();

        public async Task<List<PieceJointe>> GetPiecesJointesAsync(string entityType, int entityId)
        {
            if (!SessionManager.HasPermission("PieceJointe.View"))
                throw new UnauthorizedAccessException("Permission PieceJointe.View requise pour consulter les pièces jointes.");

            using var context = CreateContext();
            return await context.PiecesJointes
                .Where(p => p.EntityType == entityType && p.EntityId == entityId)
                .AsNoTracking()
                .OrderByDescending(p => p.DateAjout)
                .ToListAsync();
        }

        public async Task<(bool Success, string Message, PieceJointe? PieceJointe)> AjouterAsync(
            string entityType, int entityId, string cheminFichierSource, string? description = null)
        {
            if (!SessionManager.HasPermission("PieceJointe.Create"))
                return (false, "Permission PieceJointe.Create requise pour ajouter une pièce jointe.", null);

            var config = await _configService.GetByEntityTypeAsync(entityType);
            if (config == null || !config.PiecesJointesActives)
                return (false, "Les pièces jointes ne sont pas activées pour ce modèle.", null);

            if (!File.Exists(cheminFichierSource))
                return (false, "Le fichier sélectionné n'existe pas.", null);

            var extension = Path.GetExtension(cheminFichierSource).ToLowerInvariant();
            var extensionsAutorisees = (config.ExtensionsAutorisees ?? string.Empty)
                .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                .Select(e => e.ToLowerInvariant())
                .ToList();

            if (extensionsAutorisees.Count > 0 && !extensionsAutorisees.Contains(extension))
                return (false, $"Extension non autorisée. Extensions acceptées : {string.Join(", ", extensionsAutorisees)}", null);

            var fileInfo = new FileInfo(cheminFichierSource);
            var tailleMaxOctets = (long)(config.TailleMaxFichierMo * 1024 * 1024);
            if (fileInfo.Length > tailleMaxOctets)
                return (false, $"Le fichier dépasse la taille maximale autorisée ({config.TailleMaxFichierMo} Mo).", null);

            var limiteFichiers = Math.Min(config.NombreMaxFichiers, PlafondAbsoluFichiers);

            using var context = CreateContext();

            try
            {
                var nombreActuel = await context.PiecesJointes
                    .CountAsync(p => p.EntityType == entityType && p.EntityId == entityId);

                if (nombreActuel >= limiteFichiers)
                    return (false, $"Nombre maximal de fichiers atteint ({limiteFichiers}).", null);

                var dossierCible = Path.Combine(_basePath, entityType, entityId.ToString());
                if (!Directory.Exists(dossierCible))
                    Directory.CreateDirectory(dossierCible);

                var nomFichierUnique = $"{Guid.NewGuid():N}_{Path.GetFileName(cheminFichierSource)}";
                var cheminDestination = Path.Combine(dossierCible, nomFichierUnique);
                File.Copy(cheminFichierSource, cheminDestination, overwrite: false);

                var pieceJointe = new PieceJointe
                {
                    EntityType = entityType,
                    EntityId = entityId,
                    NomFichierOriginal = Path.GetFileName(cheminFichierSource),
                    CheminFichier = cheminDestination,
                    Extension = extension,
                    TailleOctets = fileInfo.Length,
                    Description = description,
                    DateAjout = DateTime.Now,
                    AjoutePar = SessionManager.CurrentUser?.Username
                };

                context.PiecesJointes.Add(pieceJointe);
                await context.SaveChangesAsync();

                return (true, "Fichier ajouté avec succès.", pieceJointe);
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de l'ajout du fichier : {ex.Message}", null);
            }
        }

        public async Task<(bool Success, string Message)> SupprimerAsync(int pieceJointeId)
        {
            if (!SessionManager.HasPermission("PieceJointe.Delete"))
                return (false, "Permission PieceJointe.Delete requise pour supprimer une pièce jointe.");

            using var context = CreateContext();

            try
            {
                var pieceJointe = await context.PiecesJointes.FindAsync(pieceJointeId);
                if (pieceJointe == null)
                    return (false, "Fichier introuvable.");

                if (File.Exists(pieceJointe.CheminFichier))
                {
                    try
                    {
                        File.Delete(pieceJointe.CheminFichier);
                    }
                    catch (Exception ex)
                    {
                        Debug.WriteLine($"Erreur suppression fichier physique : {ex.Message}");
                    }
                }

                context.PiecesJointes.Remove(pieceJointe);
                await context.SaveChangesAsync();

                return (true, "Fichier supprimé avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de la suppression : {ex.Message}");
            }
        }

        /// <summary>Ouvre le fichier avec l'application par défaut du système (le fichier est presque toujours une pièce justificative : PDF, image, Office...).</summary>
        public (bool Success, string Message) Ouvrir(PieceJointe pieceJointe)
        {
            try
            {
                if (!SessionManager.HasPermission("PieceJointe.View"))
                    return (false, "Permission PieceJointe.View requise pour ouvrir une pièce jointe.");

                if (!File.Exists(pieceJointe.CheminFichier))
                    return (false, "Le fichier n'existe plus sur le disque.");

                Process.Start(new ProcessStartInfo(pieceJointe.CheminFichier) { UseShellExecute = true });
                return (true, "Fichier ouvert.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de l'ouverture : {ex.Message}");
            }
        }
    }
}
