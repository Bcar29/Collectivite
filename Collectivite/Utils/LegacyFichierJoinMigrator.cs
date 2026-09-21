using Collectivite.Models;
using Collectivite.Services;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.IO;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Utils
{
    /// <summary>
    /// Migration ponctuelle des anciennes pièces jointes stockées en BLOB (byte[]) directement
    /// sur les entités métier (Facture.FichierJoin, Mandat.FichierJoin, Engagement.FichierJoin,
    /// Mouvement.FichierJoint, BudgetPrimitif.FichierValidation) vers le système générique
    /// PieceJointe (fichier sur disque + ligne PiecesJointes), afin de ne plus dupliquer la
    /// logique de stockage par modèle.
    ///
    /// Idempotente : chaque colonne BLOB migrée est remise à null, donc une exécution
    /// suivante ne retrouve plus rien à traiter. Exécutée automatiquement au démarrage (voir
    /// App.xaml.cs) sans dépendre de ConfigurationEntite.PiecesJointesActives : il s'agit d'un
    /// déplacement de données déjà existantes, pas d'un nouvel ajout soumis aux règles
    /// (activation, extension, taille, quota) qui, elles, ne s'appliquent qu'aux ajouts futurs
    /// via PieceJointeService.
    ///
    /// Les colonnes byte[] elles-mêmes ne sont volontairement PAS supprimées ici : la
    /// suppression de colonne (DropColumn) est un changement de schéma destructif, à faire
    /// séparément une fois la donnée migrée vérifiée en production.
    /// </summary>
    public static class LegacyFichierJoinMigrator
    {
        /// <summary>
        /// Même résolution que <see cref="PieceJointeService"/> : dossier partagé (réseau)
        /// configuré via l'écran "Configuration serveur" si présent, sinon repli local. Les
        /// fichiers migrés doivent atterrir au même endroit que ceux ajoutés ensuite via
        /// PieceJointeService, sans quoi ils resteraient introuvables depuis les autres postes.
        /// </summary>
        private static string GetBasePath()
        {
            var dossierPartage = Collectivite.Security.RegistryManager.GetSharedFilesPath();
            return !string.IsNullOrWhiteSpace(dossierPartage)
                ? Path.Combine(dossierPartage, "PiecesJointes")
                : Path.Combine(
                    Environment.GetFolderPath(Environment.SpecialFolder.MyDocuments),
                    "Collectivite", "PiecesJointes");
        }

        public static async Task MigrateAsync(AppDbContext db)
        {
            await MigrerAsync(db, db.Factures.Where(f => f.FichierJoin != null && f.FichierJoin.Length > 0),
                EntityTypes.Facture, f => f.Id, f => f.FichierJoin, (f, v) => f.FichierJoin = v,
                f => $"Facture_{f.NumeroFacture}.bin");

            await MigrerAsync(db, db.Mandats.Where(m => m.FichierJoin != null && m.FichierJoin.Length > 0),
                EntityTypes.Mandat, m => m.Id, m => m.FichierJoin, (m, v) => m.FichierJoin = v,
                m => $"Mandat_{m.NumeroMandat}.bin");

            await MigrerAsync(db, db.Engagements.Where(e => e.FichierJoin != null && e.FichierJoin.Length > 0),
                EntityTypes.Engagement, e => e.Id, e => e.FichierJoin, (e, v) => e.FichierJoin = v,
                e => $"Engagement_{e.Id}.bin");

            await MigrerAsync(db, db.Mouvements.Where(m => m.FichierJoint != null && m.FichierJoint.Length > 0),
                EntityTypes.Mouvement, m => m.id, m => m.FichierJoint, (m, v) => m.FichierJoint = v,
                m => m.FileName ?? $"Mouvement_{m.id}.bin");

            await MigrerAsync(db, db.BudgetsPrimitifs.Where(b => b.FichierValidation != null && b.FichierValidation.Length > 0),
                EntityTypes.BudgetPrimitif, b => b.Id, b => b.FichierValidation, (b, v) => b.FichierValidation = v,
                b => $"BudgetPrimitif_{b.Id}.bin");
        }

        private static async Task MigrerAsync<T>(
            AppDbContext db,
            IQueryable<T> source,
            string entityType,
            Func<T, int> getId,
            Func<T, byte[]?> getBytes,
            Action<T, byte[]?> setBytes,
            Func<T, string> nommer) where T : class
        {
            List<T> elements;
            try
            {
                elements = await source.ToListAsync();
            }
            catch (Exception)
            {
                // Table PiecesJointes/colonne pas encore présente (migration EF non appliquée) :
                // on n'empêche pas le démarrage de l'application pour autant.
                return;
            }

            if (elements.Count == 0)
                return;

            foreach (var element in elements)
            {
                var bytes = getBytes(element);
                if (bytes == null || bytes.Length == 0)
                    continue;

                var entityId = getId(element);
                var dossierCible = Path.Combine(GetBasePath(), entityType, entityId.ToString());
                Directory.CreateDirectory(dossierCible);

                var nomFichier = Sanitize(nommer(element));
                var cheminDestination = Path.Combine(dossierCible, $"{Guid.NewGuid():N}_{nomFichier}");

                await File.WriteAllBytesAsync(cheminDestination, bytes);

                db.PiecesJointes.Add(new PieceJointe
                {
                    EntityType = entityType,
                    EntityId = entityId,
                    NomFichierOriginal = nomFichier,
                    CheminFichier = cheminDestination,
                    Extension = Path.GetExtension(nomFichier),
                    TailleOctets = bytes.LongLength,
                    Description = "Fichier migré automatiquement depuis l'ancien stockage en base de données.",
                    DateAjout = DateTime.Now,
                    AjoutePar = "Migration automatique"
                });

                setBytes(element, null);
            }

            await db.SaveChangesAsync();
        }

        private static string Sanitize(string nomFichier)
        {
            foreach (var caractereInvalide in Path.GetInvalidFileNameChars())
                nomFichier = nomFichier.Replace(caractereInvalide, '_');

            return nomFichier;
        }
    }
}
