using Collectivite.Models;
using Collectivite.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace Collectivite.Utils
{
    /// <summary>
    /// Sélectionne le template d'édition adapté au type de donnée d'un champ dynamique
    /// (Texte, Nombre, Date, Booléen, Liste). Les templates sont déclarés comme ressources
    /// dans Views/Controls/DynamicFieldsControl.xaml. C'est ce sélecteur qui permet au
    /// contrôle de rester générique quel que soit le nombre/type de champs configurés.
    /// </summary>
    public class ChampDynamiqueTemplateSelector : DataTemplateSelector
    {
        public DataTemplate? TexteTemplate { get; set; }
        public DataTemplate? NombreTemplate { get; set; }
        public DataTemplate? DateTemplate { get; set; }
        public DataTemplate? BooleenTemplate { get; set; }
        public DataTemplate? ListeTemplate { get; set; }

        public override DataTemplate? SelectTemplate(object item, DependencyObject container)
        {
            if (item is not ChampDynamiqueItemViewModel champ)
                return base.SelectTemplate(item, container);

            return champ.TypeDonnee switch
            {
                TypeChampDynamique.Nombre => NombreTemplate,
                TypeChampDynamique.Date => DateTemplate,
                TypeChampDynamique.Booleen => BooleenTemplate,
                TypeChampDynamique.Liste => ListeTemplate,
                _ => TexteTemplate
            };
        }
    }
}
