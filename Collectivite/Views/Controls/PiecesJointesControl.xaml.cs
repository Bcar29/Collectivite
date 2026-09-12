using Collectivite.ViewModels;
using System.Windows;
using System.Windows.Controls;

namespace Collectivite.Views.Controls
{
    /// <summary>
    /// Contrôle générique affichant les pièces jointes d'un enregistrement. Se dépose tel quel
    /// dans n'importe quelle page (EntityType + EntityId), sans logique supplémentaire côté
    /// ViewModel de la page hôte : il se masque lui-même si le modèle n'a pas les pièces
    /// jointes activées dans sa configuration.
    /// </summary>
    public partial class PiecesJointesControl : UserControl
    {
        public static readonly DependencyProperty EntityTypeProperty =
            DependencyProperty.Register(nameof(EntityType), typeof(string), typeof(PiecesJointesControl),
                new PropertyMetadata(null, OnIdentityChanged));

        public static readonly DependencyProperty EntityIdProperty =
            DependencyProperty.Register(nameof(EntityId), typeof(int), typeof(PiecesJointesControl),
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

        public PiecesJointesControl()
        {
            InitializeComponent();
        }

        private static void OnIdentityChanged(DependencyObject d, DependencyPropertyChangedEventArgs e)
        {
            if (d is PiecesJointesControl control)
                control.Rebuild();
        }

        private void Rebuild()
        {
            if (string.IsNullOrWhiteSpace(EntityType) || EntityId <= 0)
                return;

            DataContext = new PiecesJointesViewModel(EntityType!, EntityId);
        }
    }
}
