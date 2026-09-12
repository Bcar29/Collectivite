using Microsoft.EntityFrameworkCore.Design;

namespace Collectivite.Services
{
    /// <summary>
    /// Factory utilisée par les outils `dotnet ef` (migrations add / database update). Un
    /// IDesignTimeDbContextFactory présent dans le projet est toujours prioritaire sur toute
    /// autre résolution : sans lui, `dotnet ef` ne sait pas construire AppDbContext car son
    /// constructeur par défaut ne suffit pas à lui seul à déclencher OnConfiguring au bon moment
    /// pour les outils de conception.
    ///
    /// Elle délègue entièrement à AppDbContext() : `dotnet ef` réutilise donc exactement la
    /// même résolution de connexion que l'application elle-même (registre Windows chiffré en
    /// priorité via RegistryManager/CryptoHelper, appsettings.json en repli pour le dev). Il
    /// suffit d'avoir déjà configuré la connexion via l'écran "Configuration du serveur" de
    /// l'application (même session Windows) pour que les commandes `dotnet ef` fonctionnent —
    /// aucun identifiant à dupliquer ou à mettre en clair dans le projet.
    /// </summary>
    public class AppDbContextDesignTimeFactory : IDesignTimeDbContextFactory<AppDbContext>
    {
        public AppDbContext CreateDbContext(string[] args) => new AppDbContext();
    }
}
