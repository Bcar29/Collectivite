using Collectivite.Models;
using Collectivite.Services;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Linq;

namespace Collectivite.Utils
{
    public static class SeedRolesPermissions
    {
        /// <summary>
        /// Permissions de base (existantes) + permissions CRUD dérivées des modèles.
        /// 
        /// ⚠️ Ces permissions servent uniquement de "catalogue" initial.
        /// Le rôle Admin a toutes les permissions, les autres rôles peuvent être configurés via l'interface.
        /// </summary>
        private static readonly Permission[] DefaultPermissions =
        {
            // ───────────── Permissions existantes ─────────────
            new Permission { Name = "Approuver le budget", Code = "Budget.Approve", Description = "Permet d'approuver le budget primitif." },
            new Permission { Name = "Valider le budget", Code = "Budget.Validate", Description = "Permet de valider le budget primitif." },
            new Permission { Name = "Générer les prévisions", Code = "Prevision.Generate", Description = "Permet de calculer, consulter et enregistrer les prévisions générées à partir des exercices précédents." },
            new Permission { Name = "Appliquer les prévisions générées", Code = "Prevision.Apply", Description = "Permet de reporter les prévisions générées dans le budget de l'exercice à préparer." },
            // new Permission { Name = "Gérer les remaniements", Code = "Remaniement.Manage", Description = "Permet d'ajouter/supprimer des remaniements." },
            // new Permission { Name = "Gérer les finances", Code = "Finance.Manage", Description = "Accès aux écrans financiers (mandats, recettes, etc.)." },
            // new Permission { Name = "Enregistrer les courriers", Code = "Courrier.Register", Description = "Permet l'enregistrement des courriers entrants/sortants." },

            // ───────────── Permissions CRUD par modèle ─────────────
            // AuditLog
            new Permission { Name = "Voir les journaux d'audit", Code = "AuditLog.View", Description = "Permet de consulter les journaux d'audit." },
            new Permission { Name = "Supprimer les journaux d'audit", Code = "AuditLog.Delete", Description = "Permet de supprimer des journaux d'audit." },

            // BonCommande
            new Permission { Name = "Créer un bon de commande", Code = "BonCommande.Create", Description = "Permet de créer un bon de commande." },
            new Permission { Name = "Modifier un bon de commande", Code = "BonCommande.Edit", Description = "Permet de modifier un bon de commande." },
            new Permission { Name = "Voir les bons de commande", Code = "BonCommande.View", Description = "Permet de consulter les bons de commande." },
            new Permission { Name = "Supprimer un bon de commande", Code = "BonCommande.Delete", Description = "Permet de supprimer un bon de commande." },

            // BudgetLine
            new Permission { Name = "Créer une ligne budgétaire", Code = "BudgetLine.Create", Description = "Permet de créer une ligne budgétaire." },
            new Permission { Name = "Modifier une ligne budgétaire", Code = "BudgetLine.Edit", Description = "Permet de modifier une ligne budgétaire." },
            new Permission { Name = "Voir les lignes budgétaires", Code = "BudgetLine.View", Description = "Permet de consulter les lignes budgétaires." },
            new Permission { Name = "Supprimer une ligne budgétaire", Code = "BudgetLine.Delete", Description = "Permet de supprimer une ligne budgétaire." },

            // BudgetPrimitif (en plus de Approve / Validate)
            new Permission { Name = "Créer un budget primitif", Code = "BudgetPrimitif.Create", Description = "Permet de créer un budget primitif." },
            new Permission { Name = "Modifier un budget primitif", Code = "BudgetPrimitif.Edit", Description = "Permet de modifier un budget primitif tant qu'il n'est pas validé." },
            new Permission { Name = "Voir les budgets primitifs", Code = "BudgetPrimitif.View", Description = "Permet de consulter les budgets primitifs." },
            new Permission { Name = "Supprimer un budget primitif", Code = "BudgetPrimitif.Delete", Description = "Permet de supprimer un budget primitif." },

            // Commune
            new Permission { Name = "Créer une commune", Code = "Commune.Create", Description = "Permet de créer une commune." },
            new Permission { Name = "Modifier une commune", Code = "Commune.Edit", Description = "Permet de modifier une commune." },
            new Permission { Name = "Voir les communes", Code = "Commune.View", Description = "Permet de consulter les communes." },
            new Permission { Name = "Supprimer une commune", Code = "Commune.Delete", Description = "Permet de supprimer une commune." },

            // CompteBancaire
            new Permission { Name = "Créer un compte bancaire", Code = "CompteBancaire.Create", Description = "Permet de créer un compte bancaire." },
            new Permission { Name = "Modifier un compte bancaire", Code = "CompteBancaire.Edit", Description = "Permet de modifier un compte bancaire." },
            new Permission { Name = "Voir les comptes bancaires", Code = "CompteBancaire.View", Description = "Permet de consulter les comptes bancaires." },
            new Permission { Name = "Supprimer un compte bancaire", Code = "CompteBancaire.Delete", Description = "Permet de supprimer un compte bancaire." },

            // CompteComptable
            new Permission { Name = "Créer un compte comptable", Code = "CompteComptable.Create", Description = "Permet de créer un compte comptable." },
            new Permission { Name = "Modifier un compte comptable", Code = "CompteComptable.Edit", Description = "Permet de modifier un compte comptable." },
            new Permission { Name = "Voir les comptes comptables", Code = "CompteComptable.View", Description = "Permet de consulter les comptes comptables." },
            new Permission { Name = "Supprimer un compte comptable", Code = "CompteComptable.Delete", Description = "Permet de supprimer un compte comptable." },

            // DetailBonCommande
            new Permission { Name = "Créer un détail de bon de commande", Code = "DetailBonCommande.Create", Description = "Permet de créer un détail de bon de commande." },
            new Permission { Name = "Modifier un détail de bon de commande", Code = "DetailBonCommande.Edit", Description = "Permet de modifier un détail de bon de commande." },
            new Permission { Name = "Voir les détails de bons de commande", Code = "DetailBonCommande.View", Description = "Permet de consulter les détails de bons de commande." },
            new Permission { Name = "Supprimer un détail de bon de commande", Code = "DetailBonCommande.Delete", Description = "Permet de supprimer un détail de bon de commande." },

            // DetailCommune
            new Permission { Name = "Créer un détail de commune", Code = "DetailCommune.Create", Description = "Permet de créer un détail de commune." },
            new Permission { Name = "Modifier un détail de commune", Code = "DetailCommune.Edit", Description = "Permet de modifier un détail de commune." },
            new Permission { Name = "Voir les détails de commune", Code = "DetailCommune.View", Description = "Permet de consulter les détails de commune." },
            new Permission { Name = "Supprimer un détail de commune", Code = "DetailCommune.Delete", Description = "Permet de supprimer un détail de commune." },

            // DetailsFacture
            new Permission { Name = "Créer un détail de facture", Code = "DetailsFacture.Create", Description = "Permet de créer un détail de facture." },
            new Permission { Name = "Modifier un détail de facture", Code = "DetailsFacture.Edit", Description = "Permet de modifier un détail de facture." },
            new Permission { Name = "Voir les détails de facture", Code = "DetailsFacture.View", Description = "Permet de consulter les détails de facture." },
            new Permission { Name = "Supprimer un détail de facture", Code = "DetailsFacture.Delete", Description = "Permet de supprimer un détail de facture." },

            // DocumentTiers
            new Permission { Name = "Créer un document de tiers", Code = "DocumentTiers.Create", Description = "Permet de créer un document de tiers." },
            new Permission { Name = "Modifier un document de tiers", Code = "DocumentTiers.Edit", Description = "Permet de modifier un document de tiers." },
            new Permission { Name = "Voir les documents de tiers", Code = "DocumentTiers.View", Description = "Permet de consulter les documents de tiers." },
            new Permission { Name = "Supprimer un document de tiers", Code = "DocumentTiers.Delete", Description = "Permet de supprimer un document de tiers." },

            // ConfigurationEntite (champs dynamiques / pièces jointes activables par modèle)
            new Permission { Name = "Voir les configurations de modèles", Code = "ConfigurationEntite.View", Description = "Permet de consulter la configuration des champs dynamiques et pièces jointes par modèle." },
            new Permission { Name = "Modifier les configurations de modèles", Code = "ConfigurationEntite.Edit", Description = "Permet de modifier la configuration des champs dynamiques et pièces jointes par modèle." },

            // ChampDynamique (définitions des champs additionnels)
            new Permission { Name = "Gérer les champs dynamiques", Code = "ChampDynamique.Manage", Description = "Permet de créer/modifier/supprimer les champs dynamiques d'un modèle." },

            // Notifications in-app (modèles configurables)
            new Permission { Name = "Gérer les modèles de notification", Code = "Notification.Manage", Description = "Permet de configurer les modèles de notifications in-app (texte, destinataires, activation)." },

            // PieceJointe (fichiers génériques attachés à un enregistrement)
            new Permission { Name = "Voir les pièces jointes", Code = "PieceJointe.View", Description = "Permet de consulter et ouvrir les pièces jointes d'un enregistrement." },
            new Permission { Name = "Ajouter une pièce jointe", Code = "PieceJointe.Create", Description = "Permet d'ajouter une pièce jointe à un enregistrement." },
            new Permission { Name = "Supprimer une pièce jointe", Code = "PieceJointe.Delete", Description = "Permet de supprimer une pièce jointe d'un enregistrement." },

            // EcritureComptable
            new Permission { Name = "Créer une écriture comptable", Code = "EcritureComptable.Create", Description = "Permet de créer une écriture comptable." },
            new Permission { Name = "Modifier une écriture comptable", Code = "EcritureComptable.Edit", Description = "Permet de modifier une écriture comptable." },
            new Permission { Name = "Voir les écritures comptables", Code = "EcritureComptable.View", Description = "Permet de consulter les écritures comptables." },
            new Permission { Name = "Supprimer une écriture comptable", Code = "EcritureComptable.Delete", Description = "Permet de supprimer une écriture comptable." },

            // Engagement
            new Permission { Name = "Créer un engagement", Code = "Engagement.Create", Description = "Permet de créer un engagement." },
            new Permission { Name = "Modifier un engagement", Code = "Engagement.Edit", Description = "Permet de modifier un engagement." },
            new Permission { Name = "Voir les engagements", Code = "Engagement.View", Description = "Permet de consulter les engagements." },
            new Permission { Name = "Supprimer un engagement", Code = "Engagement.Delete", Description = "Permet de supprimer un engagement." },

            // Exercice
            new Permission { Name = "Créer un exercice", Code = "Exercice.Create", Description = "Permet de créer un exercice budgétaire." },
            new Permission { Name = "Modifier un exercice", Code = "Exercice.Edit", Description = "Permet de modifier un exercice budgétaire." },
            new Permission { Name = "Voir les exercices", Code = "Exercice.View", Description = "Permet de consulter les exercices budgétaires." },
            new Permission { Name = "Supprimer un exercice", Code = "Exercice.Delete", Description = "Permet de supprimer un exercice budgétaire." },

            // Facture
            new Permission { Name = "Créer une facture", Code = "Facture.Create", Description = "Permet de créer une facture." },
            new Permission { Name = "Modifier une facture", Code = "Facture.Edit", Description = "Permet de modifier une facture." },
            new Permission { Name = "Voir les factures", Code = "Facture.View", Description = "Permet de consulter les factures." },
            new Permission { Name = "Supprimer une facture", Code = "Facture.Delete", Description = "Permet de supprimer une facture." },

            // Mandat
            new Permission { Name = "Créer un mandat", Code = "Mandat.Create", Description = "Permet de créer un mandat." },
            new Permission { Name = "Modifier un mandat", Code = "Mandat.Edit", Description = "Permet de modifier un mandat." },
            new Permission { Name = "Voir les mandats", Code = "Mandat.View", Description = "Permet de consulter les mandats." },
            new Permission { Name = "Supprimer un mandat", Code = "Mandat.Delete", Description = "Permet de supprimer un mandat." },

            // Nommenclature
            new Permission { Name = "Créer une nomenclature", Code = "Nommenclature.Create", Description = "Permet de créer une nomenclature budgétaire." },
            new Permission { Name = "Modifier une nomenclature", Code = "Nommenclature.Edit", Description = "Permet de modifier une nomenclature budgétaire." },
            new Permission { Name = "Voir les nomenclatures", Code = "Nommenclature.View", Description = "Permet de consulter les nomenclatures budgétaires." },
            new Permission { Name = "Supprimer une nomenclature", Code = "Nommenclature.Delete", Description = "Permet de supprimer une nomenclature budgétaire." },

            // OrdreRecette
            new Permission { Name = "Créer un ordre de recette", Code = "OrdreRecette.Create", Description = "Permet de créer un ordre de recette." },
            new Permission { Name = "Modifier un ordre de recette", Code = "OrdreRecette.Edit", Description = "Permet de modifier un ordre de recette." },
            new Permission { Name = "Voir les ordres de recette", Code = "OrdreRecette.View", Description = "Permet de consulter les ordres de recette." },
            new Permission { Name = "Supprimer un ordre de recette", Code = "OrdreRecette.Delete", Description = "Permet de supprimer un ordre de recette." },

            // Permission (gestion des permissions elles-mêmes)
            new Permission { Name = "Créer une permission", Code = "Permission.Create", Description = "Permet de créer une permission." },
            new Permission { Name = "Modifier une permission", Code = "Permission.Edit", Description = "Permet de modifier une permission." },
            new Permission { Name = "Voir les permissions", Code = "Permission.View", Description = "Permet de consulter les permissions." },
            new Permission { Name = "Supprimer une permission", Code = "Permission.Delete", Description = "Permet de supprimer une permission." },

            // Remaniement
            new Permission { Name = "Créer un remaniement", Code = "Remaniement.Create", Description = "Permet de créer un remaniement budgétaire." },
            new Permission { Name = "Modifier un remaniement", Code = "Remaniement.Edit", Description = "Permet de modifier un remaniement budgétaire." },
            new Permission { Name = "Voir les remaniements", Code = "Remaniement.View", Description = "Permet de consulter les remaniements budgétaires." },
            new Permission { Name = "Supprimer un remaniement", Code = "Remaniement.Delete", Description = "Permet de supprimer un remaniement budgétaire." },
            
            // ExpressionBesoin
            new Permission { Name = "Créer une Expression de Besoin", Code = "ExpressionBesoin.Create", Description = "Permet de créer une Expression de Besoin." },
            new Permission { Name = "Modifier une Expression de Besoin", Code = "ExpressionBesoin.Edit", Description = "Permet de modifier une Expression de Besoin." },
            new Permission { Name = "Voir les Expression de Besoin", Code = "ExpressionBesoin.View", Description = "Permet de consulter les  Expressions de Besoin." },
            new Permission { Name = "Supprimer une Expression de Besoin", Code = "ExpressionBesoin.Delete", Description = "Permet de supprimer une Expression de Besoin." },

            // Role
            new Permission { Name = "Créer un rôle", Code = "Role.Create", Description = "Permet de créer un rôle applicatif." },
            new Permission { Name = "Modifier un rôle", Code = "Role.Edit", Description = "Permet de modifier un rôle applicatif." },
            new Permission { Name = "Voir les rôles", Code = "Role.View", Description = "Permet de consulter les rôles applicatifs." },
            new Permission { Name = "Supprimer un rôle", Code = "Role.Delete", Description = "Permet de supprimer un rôle applicatif." },

            // RolePermission (gestion fine des liens rôle/permission)
            new Permission { Name = "Gérer les permissions des rôles", Code = "RolePermission.Manage", Description = "Permet de gérer l'association des permissions aux rôles." },

            // Tiers
            new Permission { Name = "Créer un tiers", Code = "Tiers.Create", Description = "Permet de créer un tiers." },
            new Permission { Name = "Modifier un tiers", Code = "Tiers.Edit", Description = "Permet de modifier un tiers." },
            new Permission { Name = "Voir les tiers", Code = "Tiers.View", Description = "Permet de consulter les tiers." },
            new Permission { Name = "Supprimer un tiers", Code = "Tiers.Delete", Description = "Permet de supprimer un tiers." },

            // User
            new Permission { Name = "Créer un utilisateur", Code = "User.Create", Description = "Permet de créer un utilisateur." },
            new Permission { Name = "Modifier un utilisateur", Code = "User.Edit", Description = "Permet de modifier un utilisateur." },
            new Permission { Name = "Voir les utilisateurs", Code = "User.View", Description = "Permet de consulter les utilisateurs." },
            new Permission { Name = "Supprimer un utilisateur", Code = "User.Delete", Description = "Permet de supprimer un utilisateur." },

            // Gestion budgétaire et budget préparatoire
            new Permission { Name = "Voir la synthèse", Code = "Synthese.View", Description = "Permet de consulter la synthèse." },
            //new Permission { Name = "Voir les lignes budgétaires", Code = "BudgetLine.View", Description = "Permet de consulter les lignes budgétaires." },
            new Permission { Name = "Voir les lignes comptes administratifs", Code = "CompteAdministratif.View", Description = "Permet de consulter les comptes administratifs." },




            // Administration
            new Permission { Name = "Accès à l'administration", Code = "Administration.Access", Description = "Permet d'accéder à la section d'administration (Rôles, Permissions, Utilisateurs)." },

            // Gestion comptable
            new Permission { Name = "Accès à la gestion comptable", Code = "GestionComptable.Access", Description = "Permet d'accéder à la section de gestion comptable (Comptes de gestion, Livre journal, Grand livre, Balance)." },

            // gestion des sous-onglets de gestion comptables
            new Permission { Name = "Voir le livre journal", Code = "LivreJournal.View", Description = "Permet de consulter le Livre Journal." },
            new Permission { Name = "Voir le grand livre", Code = "GrandLivre.View", Description = "Permet de consulter le Grand Livre." },
            new Permission { Name = "Voir les droits constatés", Code = "DroitConstate.View", Description = "Permet de consulter les droits constatés." },
            new Permission { Name = "Voir les droits au comptant", Code = "DroitAuComptant.View", Description = "Permet de consulter les droits au comptant." },
            new Permission { Name = "Voir les balances mensuelles", Code = "BalanceMensuelle.View", Description = "Permet de consulter les balances mensuelles." },
            new Permission { Name = "Voir les balances annuelles", Code = "BalanceAnnuelle.View", Description = "Permet de consulter les balances annuelles." },
            //new Permission { Name = "Voir les exercices", Code = "Exercice.View", Description = "Permet de consulter les exercices." },
            //new Permission { Name = "Voir les expressions de besoins", Code = "ExpressionBesoin.View", Description = "Permet de consulter les expressions de besoin." },
            // Validation des donnees
            new Permission { Name = "Accès à l'onglet de validation", Code = "Validation.Access", Description = "Permet d'acceder aux données saisies avant validation." },
            new Permission { Name = "bouton valider", Code = "Valider.validate", Description = "Permet de valider les données saisies avant clôture." },
            new Permission { Name = "Rejeter la validation", Code = "Validation.rejet", Description = "Permet de rejeter les données saisies avant clôture." }


        };

        // ───────────── Groupes de permissions par fonctionnalité (pour assignation aux rôles) ─────────────
        private static readonly string[] GestionBudgetaire = new[]
        {
            "Budget.Approve", "Budget.Validate",
            "BudgetLine.Create", "BudgetLine.Edit", "BudgetLine.View", "BudgetLine.Delete",
            "BudgetPrimitif.Create", "BudgetPrimitif.Edit", "BudgetPrimitif.View", "BudgetPrimitif.Delete",
            "Remaniement.Create", "Remaniement.Edit", "Remaniement.View", "Remaniement.Delete",
            "Synthese.View", "CompteAdministratif.View",
            "Prevision.Generate", "Prevision.Apply"
        };

        private static readonly string[] EcrituresComptables = new[]
        {
            "EcritureComptable.Create", "EcritureComptable.Edit", "EcritureComptable.View", "EcritureComptable.Delete"
        };

        private static readonly string[] GestionComptableComplete = new[]
        {
            "EcritureComptable.Create", "EcritureComptable.Edit", "EcritureComptable.View", "EcritureComptable.Delete",
            "GestionComptable.Access",
            "LivreJournal.View", "GrandLivre.View", "DroitConstate.View", "DroitAuComptant.View",
            "BalanceMensuelle.View", "BalanceAnnuelle.View",
            "CompteComptable.Create", "CompteComptable.Edit", "CompteComptable.View", "CompteComptable.Delete"
        };

        private static readonly string[] SaisiePieces = new[]
        {
            "ExpressionBesoin.Create", "ExpressionBesoin.Edit", "ExpressionBesoin.View", "ExpressionBesoin.Delete",
            "BonCommande.Create", "BonCommande.Edit", "BonCommande.View", "BonCommande.Delete",
            "DetailBonCommande.Create", "DetailBonCommande.Edit", "DetailBonCommande.View", "DetailBonCommande.Delete",
            "Facture.Create", "Facture.Edit", "Facture.View", "Facture.Delete",
            "DetailsFacture.Create", "DetailsFacture.Edit", "DetailsFacture.View", "DetailsFacture.Delete",
            "Mandat.Create", "Mandat.Edit", "Mandat.View", "Mandat.Delete",
            "OrdreRecette.Create", "OrdreRecette.Edit", "OrdreRecette.View", "OrdreRecette.Delete"
        };

        private static readonly string[] ValidationPieces = new[]
        {
            "Validation.Access", "Valider.validate", "Validation.rejet"
        };

        private static readonly string[] ValiderBudget = new[]
        {
            "Budget.Approve", "Budget.Validate"
        };

        private static readonly string[] Parametrage = new[]
        {
            "Commune.Create", "Commune.Edit", "Commune.View", "Commune.Delete",
            "DetailCommune.Create", "DetailCommune.Edit", "DetailCommune.View", "DetailCommune.Delete",
            "Exercice.Create", "Exercice.Edit", "Exercice.View", "Exercice.Delete",
            "Nommenclature.Create", "Nommenclature.Edit", "Nommenclature.View", "Nommenclature.Delete",
            "CompteComptable.Create", "CompteComptable.Edit", "CompteComptable.View", "CompteComptable.Delete",
            "ConfigurationEntite.View", "ConfigurationEntite.Edit", "ChampDynamique.Manage",
            "Notification.Manage"
        };

        // Champs dynamiques et pièces jointes : transverses, ajoutés partout où un modèle
        // configurable peut être édité (saisie de pièces, gestion des tiers, dettes/créances).
        private static readonly string[] ChampsEtPiecesJointes = new[]
        {
            "PieceJointe.View", "PieceJointe.Create", "PieceJointe.Delete"
        };

        private static readonly string[] GestionTiers = new[]
        {
            "Tiers.Create", "Tiers.Edit", "Tiers.View", "Tiers.Delete",
            "DocumentTiers.Create", "DocumentTiers.Edit", "DocumentTiers.View", "DocumentTiers.Delete"
        };

        private static readonly string[] DettesCreances = new[]
        {
            "Engagement.Create", "Engagement.Edit", "Engagement.View", "Engagement.Delete"
        };

        private static readonly string[] CompteBancaire = new[]
        {
            "CompteBancaire.Create", "CompteBancaire.Edit", "CompteBancaire.View", "CompteBancaire.Delete"
        };

        // Rôles SG et SFL : mêmes permissions (gestion budgétaire, écritures comptables, saisie pièces, paramétrage, tiers, recensement, dettes et créances, compte bancaire)
        private static readonly string[] PermissionsSgSfl = GestionBudgetaire
            .Concat(EcrituresComptables)
            .Concat(SaisiePieces)
            .Concat(Parametrage)
            .Concat(GestionTiers)
            .Concat(DettesCreances)
            .Concat(CompteBancaire)
            .Concat(ChampsEtPiecesJointes)
            .Distinct()
            .ToArray();

        // Receveur : gestion comptable complète, paramétrage, gestion des tiers, dettes et créances, compte bancaire
        private static readonly string[] PermissionsReceveur = GestionComptableComplete
            .Concat(Parametrage)
            .Concat(GestionTiers)
            .Concat(DettesCreances)
            .Concat(CompteBancaire)
            .Concat(ChampsEtPiecesJointes)
            .Distinct()
            .ToArray();

        // Maire : uniquement Paramétrage, validation des pièces saisies, et valider le budget (pas d'autres permissions)
        private static readonly string[] PermissionsMaire = Parametrage
            .Concat(ValidationPieces)
            .Concat(ValiderBudget)
            .Distinct()
            .ToArray();

        private static readonly Dictionary<string, string[]> RolePermissions = new()
        {
            { "SG", PermissionsSgSfl },
            { "SFL", PermissionsSgSfl },
            { "Receveur", PermissionsReceveur },
            { "Maire", PermissionsMaire }
            // Admin : traité séparément ci-dessous (toutes les permissions, module Sécurité exclusif)
        };

        // ───────────── Configurations par défaut des modèles (champs dynamiques / pièces jointes) ─────────────
        // Une ligne par modèle configurable connu (voir Models.EntityTypes). Tout est désactivé par défaut,
        // sauf Facture qui sert d'implémentation de référence. Un administrateur peut ensuite activer/désactiver
        // chaque modèle et ajuster ses limites depuis l'écran de configuration, sans intervention en base.
        private static readonly ConfigurationEntite[] DefaultConfigurationsEntites =
        {
            new ConfigurationEntite { EntityType = EntityTypes.Facture, Libelle = "Facture", ChampsDynamiquesActifs = true, PiecesJointesActives = true, NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
            new ConfigurationEntite { EntityType = EntityTypes.Mandat, Libelle = "Mandat", NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
            new ConfigurationEntite { EntityType = EntityTypes.Engagement, Libelle = "Engagement", NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
            new ConfigurationEntite { EntityType = EntityTypes.OrdreRecette, Libelle = "Ordre de recette", NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
            new ConfigurationEntite { EntityType = EntityTypes.BonCommande, Libelle = "Bon de commande", NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
            new ConfigurationEntite { EntityType = EntityTypes.ExpressionBesoin, Libelle = "Expression de besoin", NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
            new ConfigurationEntite { EntityType = EntityTypes.Tiers, Libelle = "Tiers", NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
            new ConfigurationEntite { EntityType = EntityTypes.BudgetPrimitif, Libelle = "Budget primitif", NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
            new ConfigurationEntite { EntityType = EntityTypes.Mouvement, Libelle = "Mouvement", NombreMaxFichiers = 5, TailleMaxFichierMo = 5 },
        };

        public static void Seed(AppDbContext db)
        {
            //db.Database.Migrate();

            // ═══════════════════════════════════════════════════════════
            // 1. PERMISSIONS
            // ═══════════════════════════════════════════════════════════
            foreach (var permission in DefaultPermissions)
            {
                if (!db.Permissions.Any(p => p.Code == permission.Code))
                {
                    db.Permissions.Add(new Permission
                    {
                        Name = permission.Name,
                        Code = permission.Code,
                        Description = permission.Description
                    });
                }
            }

            db.SaveChanges();

            // ═══════════════════════════════════════════════════════════
            // 1bis. CONFIGURATIONS DES MODÈLES (champs dynamiques / pièces jointes)
            // ═══════════════════════════════════════════════════════════
            foreach (var configuration in DefaultConfigurationsEntites)
            {
                if (!db.ConfigurationsEntites.Any(c => c.EntityType == configuration.EntityType))
                {
                    db.ConfigurationsEntites.Add(new ConfigurationEntite
                    {
                        EntityType = configuration.EntityType,
                        Libelle = configuration.Libelle,
                        ChampsDynamiquesActifs = configuration.ChampsDynamiquesActifs,
                        PiecesJointesActives = configuration.PiecesJointesActives,
                        NombreMaxFichiers = configuration.NombreMaxFichiers,
                        TailleMaxFichierMo = configuration.TailleMaxFichierMo,
                        ExtensionsAutorisees = configuration.ExtensionsAutorisees,
                        IsActive = true
                    });
                }
            }

            db.SaveChanges();

            // ═══════════════════════════════════════════════════════════
            // 2. RÔLES + ASSIGNMENTS
            // ═══════════════════════════════════════════════════════════
            // ⚠️ IMPORTANT : on ne supprime plus les RolePermissions existantes.
            // L'objectif est de fournir un "rôle par défaut" la première fois :
            // - si le rôle n'existe pas, on le crée
            // - si le rôle existe, on ajoute uniquement les permissions manquantes
            //   sans toucher aux permissions déjà configurées via l'interface.
            foreach (var roleEntry in RolePermissions)
            {
                var roleName = roleEntry.Key;
                var role = db.Roles
                    .Include(r => r.RolePermissions)
                    .FirstOrDefault(r => r.Name == roleName);

                if (role == null)
                {
                    role = new Role
                    {
                        Name = roleName,
                        Description = $"Rôle par défaut : {roleName}",
                        IsActive = true
                    };
                    db.Roles.Add(role);
                    db.SaveChanges();

                    role = db.Roles
                        .Include(r => r.RolePermissions)
                        .First(r => r.Name == roleName);
                }

                var permissionCodes = roleEntry.Value ?? Array.Empty<string>();
                var permissionIds = db.Permissions
                    .Where(p => permissionCodes.Contains(p.Code))
                    .Select(p => p.Id)
                    .ToList();

                var existingPermissionIds = role.RolePermissions
                    .Select(rp => rp.PermissionId)
                    .ToHashSet();

                foreach (var pid in permissionIds)
                {
                    if (!existingPermissionIds.Contains(pid))
                    {
                        db.RolePermissions.Add(new RolePermission
                        {
                            RoleId = role.Id,
                            PermissionId = pid
                        });
                    }
                }

                db.SaveChanges();

                // Seul Admin doit avoir toutes les permissions. Pour tous les autres rôles (SG, SFL, Receveur, Maire),
                // on retire toute permission qui n'est pas dans leur liste prévue.
                var allowedCodesForRole = roleEntry.Value ?? Array.Empty<string>();
                var allowedIds = db.Permissions
                    .Where(p => allowedCodesForRole.Contains(p.Code))
                    .Select(p => p.Id)
                    .ToHashSet();
                var toRemove = role.RolePermissions
                    .Where(rp => !allowedIds.Contains(rp.PermissionId))
                    .ToList();
                foreach (var rp in toRemove)
                {
                    db.RolePermissions.Remove(rp);
                }
                db.SaveChanges();
            }

            // ════════════════════════════════════════════════════════════
            // 3. ADMIN = SUPER-ADMIN : lui attribuer TOUTES les permissions existantes
            // sans retirer celles déjà présentes (ajout uniquement des manquantes).
            // ════════════════════════════════════════════════════════════
            var admin = db.Roles
                .Include(r => r.RolePermissions)
                .FirstOrDefault(r => r.Name == "Admin");

            if (admin == null)
            {
                // Créer le rôle Admin s'il n'existe pas
                admin = new Role
                {
                    Name = "Admin",
                    Description = "Rôle administrateur avec contrôle total de l'application",
                    IsActive = true
                };
                db.Roles.Add(admin);
                db.SaveChanges();

                // Recharger pour avoir les RolePermissions
                admin = db.Roles
                    .Include(r => r.RolePermissions)
                    .First(r => r.Name == "Admin");
            }

            // Attribuer toutes les permissions au rôle Admin
            var allPermissionIds = db.Permissions.Select(p => p.Id).ToList();
            var existingIds = admin.RolePermissions
                .Select(rp => rp.PermissionId)
                .ToHashSet();

            foreach (var pid in allPermissionIds)
            {
                if (!existingIds.Contains(pid))
                {
                    db.RolePermissions.Add(new RolePermission
                    {
                        RoleId = admin.Id,
                        PermissionId = pid
                    });
                }
            }

            db.SaveChanges();

            // ═══════════════════════════════════════════════════════════
            // 4. CRÉATION DE L'UTILISATEUR SUPER-ADMIN
            // ═══════════════════════════════════════════════════════════
            SeedSuperAdmin(db);
        }

        /// <summary>
        /// Crée un utilisateur super-admin par défaut avec le rôle "Admin".
        /// Cet utilisateur n'est créé qu'une seule fois (vérification par username).
        /// </summary>
        private static void SeedSuperAdmin(AppDbContext db)
        {
            const string SUPER_ADMIN_USERNAME = "admin";
            const string SUPER_ADMIN_PASSWORD = "Admin@2025";
            const string SUPER_ADMIN_EMAIL = "admin@collectivite.local";

            // Vérifier si l'utilisateur admin existe déjà
            if (db.Users.Any(u => u.Username == SUPER_ADMIN_USERNAME))
            {
                return; // L'admin existe déjà, on ne fait rien
            }

            // Récupérer le rôle Admin
            var adminRole = db.Roles.FirstOrDefault(r => r.Name == "Admin");
            if (adminRole == null)
            {
                System.Console.WriteLine("⚠️  ATTENTION : Le rôle 'Admin' n'existe pas. Impossible de créer le super-admin.");
                return; // Pas de rôle Admin, impossible de créer l'admin
            }

            // Récupérer la première commune (ou null si aucune)
            var premiereCommune = db.Communes.FirstOrDefault();

            // Hacher le mot de passe avec BCrypt
            var passwordHasher = new PasswordHasher();
            var passwordHash = passwordHasher.HashPassword(SUPER_ADMIN_PASSWORD);

            // Créer l'utilisateur super-admin
            var superAdmin = new User
            {
                Username = SUPER_ADMIN_USERNAME,
                Email = SUPER_ADMIN_EMAIL,
                Tel = "+224 000 00 00 00",
                PasswordHash = passwordHash,
                RoleId = adminRole.Id,
                //CommuneId = premiereCommune?.Id ?? 0
            };

            db.Users.Add(superAdmin);
            db.SaveChanges();

            // Affichage dans la console pour information
            System.Console.WriteLine("═══════════════════════════════════════════════════════");
            System.Console.WriteLine("✅ UTILISATEUR SUPER-ADMIN CRÉÉ AVEC SUCCÈS !");
            System.Console.WriteLine("═══════════════════════════════════════════════════════");
            System.Console.WriteLine($"   Username: {SUPER_ADMIN_USERNAME}");
            System.Console.WriteLine($"   Password: {SUPER_ADMIN_PASSWORD}");
            System.Console.WriteLine($"   Email:    {SUPER_ADMIN_EMAIL}");
            System.Console.WriteLine($"   Rôle:     Admin (contrôle total de l'application)");
            System.Console.WriteLine("═══════════════════════════════════════════════════════");
            System.Console.WriteLine("⚠️  IMPORTANT: Changez ce mot de passe dès la première connexion !");
            System.Console.WriteLine("═══════════════════════════════════════════════════════");
        }
   
    }
}