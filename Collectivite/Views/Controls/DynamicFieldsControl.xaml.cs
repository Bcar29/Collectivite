using Collectivite.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace Collectivite.Views.Controls
{
    /// <summary>
    /// Contrôle générique affichant les champs dynamiques d'un enregistrement. Se dépose tel
    /// quel dans n'importe quelle page (EntityType + EntityId), sans logique supplémentaire
    /// côté ViewModel de la page hôte : il se masque lui-même si le modèle n'a pas les champs
    /// dynamiques activés dans sa configuration.
    /// </summary>
    public partial class DynamicFieldsControl : UserControl
    {
        public static readonly DependencyProperty EntityTypeProperty =
            DependencyProperty.Register(nameof(EntityType), typeof(string), typeof(DynamicFieldsControl),
                new PropertyMetadata(null, OnIdentityChanged));

        public static readonly DependencyProperty EntityIdProperty =
            DependencyProperty.Register(nameof(EntityId), typeof(int), typeof(DynamicFieldsControl),
                new PropertyMetadata(0, OnIdentityChanged));

        public string? EntityType
        {
            get => (string?)GetValue(EntityTypeProperty);
            set => SetValue(EntityTypeProperty, value);
        }

        public int EntityId
        {
            get => (int)GetValue(EntityIdProperty);
            set => SetValue(EntityIdProperty, value);
        }

        /// <summary>Le ViewModel généré, exposé pour permettre à la page hôte de déclencher
        /// l'enregistrement des valeurs (ex: lors de la sauvegarde globale du formulaire parent).</summary>
        public DynamicFieldsViewModel? ViewModel => DataContext as DynamicFieldsViewModel;

        public DynamicFieldsControl()
        {
            InitializeComponent();
        }

        private static void OnIdentityChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is DynamicFieldsControl control)
                control.Rebuild();
        }

        private void Rebuild()
        {
            if (string.IsNullOrWhiteSpace(EntityType) || EntityId <= 0)
                return;

            DataContext = new DynamicFieldsViewModel(EntityType!, EntityId);
        }
    }
}
