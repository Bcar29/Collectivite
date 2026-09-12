using Collectivite.Models;
using Collectivite.Utils;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    /// <summary>
    /// Service générique de gestion des champs dynamiques, utilisé de façon identique par
    /// tous les modèles configurés (Facture, Mandat, Tiers, ...). Aucune logique spécifique
    /// à un modèle : tout le comportement dépend de EntityType + ConfigurationEntite.
    ///
    /// L'écriture d'une valeur (EnregistrerValeursAsync) ne porte pas de permission propre :
    /// elle fait partie de l'édition de l'enregistrement parent, dont la permission (ex:
    /// "Facture.Edit") doit déjà avoir été vérifiée par l'appelant. Seule la gestion des
    /// définitions de champs (CreerDefinitionAsync/SupprimerDefinitionAsync), réservée à un
    /// écran d'administration, est protégée par sa propre permission.
    /// </summary>
    public class ChampDynamiqueService
    {
        private readonly ConfigurationEntiteService _configService = new();

        private AppDbContext CreateContext() => new AppDbContext();

        public async Task<List<ChampDynamiqueDefinition>> GetDefinitionsAsync(string entityType)
        {
            using var context = CreateContext();
            return await context.ChampsDynamiquesDefinitions
                .Where(d => d.EntityType == entityType && d.IsActive)
                .AsNoTracking()
                .OrderBy(d => d.Ordre)
                .ToListAsync();
        }

        public async Task<Dictionary<string, object?>> GetValeursAsync(string entityType, int entityId)
        {
            using var context = CreateContext();

            var valeurs = await context.ChampsDynamiquesValeurs
                .Include(v => v.Definition)
                .Where(v => v.EntityType == entityType && v.EntityId == entityId)
                .AsNoTracking()
                .ToListAsync();

            return valeurs.ToDictionary(v => v.Definition.Code, ExtraireValeur);
        }

        public async Task<(bool Success, string Message)> EnregistrerValeursAsync(
            string entityType, int entityId, Dictionary<string, object?> valeurs)
        {
            var config = await _configService.GetByEntityTypeAsync(entityType);
            if (config == null || !config.ChampsDynamiquesActifs)
                return (false, "Les champs dynamiques ne sont pas activés pour ce modèle.");

            using var context = CreateContext();

            try
            {
                var definitions = await context.ChampsDynamiquesDefinitions
                    .Where(d => d.EntityType == entityType && d.IsActive)
                    .ToListAsync();

                foreach (var definition in definitions)
                {
                    valeurs.TryGetValue(definition.Code, out var valeurBrute);

                    if (definition.Obligatoire && EstVide(valeurBrute))
                        return (false, $"Le champ « {definition.Libelle} » est obligatoire.");

                    if (!EstVide(valeurBrute) && !TryConvertir(definition.TypeDonnee, valeurBrute, out var _, out var erreur))
                        return (false, $"Le champ « {definition.Libelle} » : {erreur}");

                    var entite = await context.ChampsDynamiquesValeurs
                        .FirstOrDefaultAsync(v => v.ChampDynamiqueDefinitionId == definition.Id && v.EntityId == entityId);

                    if (entite == null)
                    {
                        entite = new ChampDynamiqueValeur
                        {
                            ChampDynamiqueDefinitionId = definition.Id,
                            EntityType = entityType,
                            EntityId = entityId
                        };
                        context.ChampsDynamiquesValeurs.Add(entite);
                    }

                    AffecterValeur(entite, definition.TypeDonnee, valeurBrute);
                }

                await context.SaveChangesAsync();
                return (true, "Champs dynamiques enregistrés avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de l'enregistrement des champs dynamiques : {ex.Message}");
            }
        }

        #region Administration des définitions

        public async Task<(bool Success, string Message)> CreerDefinitionAsync(ChampDynamiqueDefinition definition)
        {
            if (!SessionManager.HasPermission("ChampDynamique.Manage"))
                return (false, "Permission ChampDynamique.Manage requise pour créer un champ dynamique.");

            using var context = CreateContext();

            try
            {
                var codeExiste = await context.ChampsDynamiquesDefinitions
                    .AnyAsync(d => d.EntityType == definition.EntityType && d.Code == definition.Code);
                if (codeExiste)
                    return (false, $"Un champ avec le code « {definition.Code} » existe déjà pour ce modèle.");

                context.ChampsDynamiquesDefinitions.Add(definition);
                await context.SaveChangesAsync();
                return (true, "Champ dynamique créé avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de la création : {ex.Message}");
            }
        }

        public async Task<(bool Success, string Message)> SupprimerDefinitionAsync(int definitionId)
        {
            if (!SessionManager.HasPermission("ChampDynamique.Manage"))
                return (false, "Permission ChampDynamique.Manage requise pour supprimer un champ dynamique.");

            using var context = CreateContext();

            try
            {
                var definition = await context.ChampsDynamiquesDefinitions.FindAsync(definitionId);
                if (definition == null)
                    return (false, "Champ dynamique introuvable.");

                context.ChampsDynamiquesDefinitions.Remove(definition);
                await context.SaveChangesAsync();
                return (true, "Champ dynamique supprimé avec succès.");
            }
            catch (Exception ex)
            {
                return (false, $"Erreur lors de la suppression : {ex.Message}");
            }
        }

        #endregion

        #region Conversion / validation par type

        private static object? ExtraireValeur(ChampDynamiqueValeur v) => v.Definition.TypeDonnee switch
        {
            TypeChampDynamique.Nombre => v.ValeurNombre,
            TypeChampDynamique.Date => v.ValeurDate,
            TypeChampDynamique.Booleen => v.ValeurBooleenne,
            _ => v.ValeurTexte
        };

        private static bool EstVide(object? valeur) =>
            valeur == null || (valeur is string s && string.IsNullOrWhiteSpace(s));

        private static bool TryConvertir(TypeChampDynamique type, object? valeur, out object? resultat, out string erreur)
        {
            resultat = null;
            erreur = string.Empty;

            switch (type)
            {
                case TypeChampDynamique.Nombre:
                    if (valeur is decimal or double or int or long) { resultat = Convert.ToDecimal(valeur); return true; }
                    if (decimal.TryParse(valeur?.ToString(), NumberStyles.Any, CultureInfo.CurrentCulture, out var dCur)) { resultat = dCur; return true; }
                    if (decimal.TryParse(valeur?.ToString(), NumberStyles.Any, CultureInfo.InvariantCulture, out var dInv)) { resultat = dInv; return true; }
                    erreur = "valeur numérique invalide.";
                    return false;

                case TypeChampDynamique.Date:
                    if (valeur is DateTime dt) { resultat = dt; return true; }
                    if (DateTime.TryParse(valeur?.ToString(), CultureInfo.CurrentCulture, DateTimeStyles.None, out var dateVal)) { resultat = dateVal; return true; }
                    erreur = "date invalide.";
                    return false;

                case TypeChampDynamique.Booleen:
                    if (valeur is bool b) { resultat = b; return true; }
                    if (bool.TryParse(valeur?.ToString(), out var boolVal)) { resultat = boolVal; return true; }
                    erreur = "valeur booléenne invalide.";
                    return false;

                default:
                    resultat = valeur?.ToString();
                    return true;
            }
        }

        private static void AffecterValeur(ChampDynamiqueValeur entite, TypeChampDynamique type, object? valeurBrute)
        {
            entite.ValeurTexte = null;
            entite.ValeurNombre = null;
            entite.ValeurDate = null;
            entite.ValeurBooleenne = null;

            if (EstVide(valeurBrute))
                return;

            TryConvertir(type, valeurBrute, out var valeur, out _);

            switch (type)
            {
                case TypeChampDynamique.Nombre:
                    entite.ValeurNombre = (decimal?)valeur;
                    break;
                case TypeChampDynamique.Date:
                    entite.ValeurDate = (DateTime?)valeur;
                    break;
                case TypeChampDynamique.Booleen:
                    entite.ValeurBooleenne = (bool?)valeur;
                    break;
                default:
                    entite.ValeurTexte = (string?)valeur;
                    break;
            }
        }

        #endregion
    }
}
