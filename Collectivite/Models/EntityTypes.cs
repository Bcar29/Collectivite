namespace Collectivite.Models
{
    /// <summary>
    /// Codes stables identifiant les modèles pouvant être configurés pour les champs
    /// dynamiques et/ou les pièces jointes. Sert de clé de liaison logique avec
    /// <see cref="ConfigurationEntite"/>, <see cref="ChampDynamiqueValeur"/> et
    /// <see cref="PieceJointe"/> (pas de FK "dure" en base vers les entités métier,
    /// pour ne pas coupler les tables génériques à un type C# précis).
    /// </summary>
    public static class EntityTypes
    {
        public const string Facture = "Facture";
        public const string Mandat = "Mandat";
        public const string Engagement = "Engagement";
        public const string OrdreRecette = "OrdreRecette";
        public const string BonCommande = "BonCommande";
        public const string ExpressionBesoin = "ExpressionBesoin";
        public const string Tiers = "Tiers";
        public const string BudgetPrimitif = "BudgetPrimitif";
        public const string Mouvement = "Mouvement";
    }
}
