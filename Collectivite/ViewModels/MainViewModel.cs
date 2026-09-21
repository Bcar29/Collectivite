using Collectivite.Models;
using Collectivite.Services;
using Collectivite.Utils;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;
using System.Windows.Threading;
using System.Linq;

namespace Collectivite.ViewModels
{
    public class MainViewModel : ViewModelBase
    {
        private readonly AuthService _authService;
        private readonly ExerciceService _exerciceService;
        private readonly NavigationService _navigationService;
        private readonly RelayCommand _openProfileCommand;
        private readonly RelayCommand _openLoginCommand;
        private string _currentPageTitle = "TABLEAU DE BORD";
        private string _exerciceText = "";
        private string _communeName = string.Empty;
        private bool _isMenuOpen;
        private bool _isMenuCollapsed;
        private string _userIdentifier = "Utilisateur";
        private string _userEmail = "Email non défini";
        private string _userPhone = "Téléphone non défini";
        private string _userRole = "Rôle non défini";
        private bool _isDisposed;
        private readonly NotificationCenterService _notificationCenterService = new();
        private DispatcherTimer? _notificationTimer;
        private int _nombreNotificationsNonLues;

        public MainViewModel(AuthService authService)
        {
            _authService = authService;
            _exerciceService = ExerciceService.Instance;
            _navigationService = NavigationService.Instance;

            // Initialiser les commandes
            LogoutCommand = new RelayCommand(_ => Logout());
            _openProfileCommand = new RelayCommand(_ => ShowProfile(), _ => _authService.CurrentUser != null);
            _openLoginCommand = new RelayCommand(_ => OpenLogin());
            SelectExerciceCommand = new RelayCommand(param => SelectExercice(param));
            OpenProfileCommand = _openProfileCommand;
            OpenLoginCommand = _openLoginCommand;
            OpenMenuCommand = new RelayCommand(_ => IsMenuOpen = true);
            CloseMenuCommand = new RelayCommand(_ => IsMenuOpen = false);
            ToggleMenuCommand = new RelayCommand(_ => IsMenuCollapsed = !IsMenuCollapsed);

            // Notifications in-app
            OuvrirNotificationCommand = new RelayCommand<Notification>(async n => await OuvrirNotificationAsync(n));
            MarquerToutesLuesCommand = new RelayCommand(async _ => await MarquerToutesLuesAsync());

            // S'abonner aux changements d'exercice
            _exerciceService.ExerciceChanged += OnExerciceChanged;

            // S'abonner aux changements de la liste des exercices
            GlobalEvents.ExercicesListChanged += OnExercicesListChanged;

            // Charger les exercices de manière asynchrone
            _ = LoadExercicesAsync();

            // Initialiser les données utilisateur
            InitializeUserData();

            // Notifications : liste + compteur non lues chargés immédiatement, puis rafraîchis
            // périodiquement (l'app est multi-utilisateurs sur une base partagée, sans backend
            // temps réel — un polling léger suffit pour ce volume). Le même timer rafraîchit aussi
            // l'état de clôture de l'exercice courant et les permissions de l'utilisateur : sans
            // ça, un poste déjà ouvert garderait un état périmé si un autre poste clôture
            // l'exercice ou change le rôle de cet utilisateur, jusqu'à redémarrage/reconnexion.
            _ = RafraichirNotificationsAsync();
            _notificationTimer = new DispatcherTimer { Interval = TimeSpan.FromSeconds(30) };
            _notificationTimer.Tick += async (_, _) =>
            {
                await RafraichirNotificationsAsync();
                await RafraichirEtatSessionAsync();
            };
            _notificationTimer.Start();
        }

        // Collection des exercices
        public ObservableCollection<Exercice> Exercices { get; } = new();

        public ICommand SelectExerciceCommand { get; }

        // Notifications in-app
        public ObservableCollection<Notification> Notifications { get; } = new();

        public ICommand OuvrirNotificationCommand { get; }
        public ICommand MarquerToutesLuesCommand { get; }

        public int NombreNotificationsNonLues
        {
            get => _nombreNotificationsNonLues;
            set
            {
                if (SetProperty(ref _nombreNotificationsNonLues, value))
                    OnPropertyChanged(nameof(HasNotificationsNonLues));
            }
        }

        public bool HasNotificationsNonLues => NombreNotificationsNonLues > 0;
        #region proprites
        public string CurrentPageTitle
        {
            get => _currentPageTitle;
            set => SetProperty(ref _currentPageTitle, value);
        }

        public string ExerciceText
        {
            get => _exerciceText;
            set => SetProperty(ref _exerciceText, value);
        }

        public string CommuneName
        {
            get => _communeName;
            set => SetProperty(ref _communeName, value);
        }

        public string UserIdentifier
        {
            get => _userIdentifier;
            set => SetProperty(ref _userIdentifier, value);
        }

        public string UserEmail
        {
            get => _userEmail;
            set => SetProperty(ref _userEmail, value);
        }

        public string UserPhone
        {
            get => _userPhone;
            set => SetProperty(ref _userPhone, value);
        }

        public string UserRole
        {
            get => _userRole;
            set => SetProperty(ref _userRole, value);
        }

        public string UserFullName => _authService.CurrentUser?.Username ?? "Utilisateur";

        public string UserInitials
        {
            get
            {
                var name = UserFullName;
                if (string.IsNullOrWhiteSpace(name))
                    return "U";

                var parts = name.Split(' ', StringSplitOptions.RemoveEmptyEntries);
                if (parts.Length >= 2)
                    return $"{parts[0][0]}{parts[1][0]}".ToUpper();

                return name.Length >= 2 ? name.Substring(0, 2).ToUpper() : name[0].ToString().ToUpper();
            }
        }

        public bool IsMenuOpen
        {
            get => _isMenuOpen;
            set => SetProperty(ref _isMenuOpen, value);
        }

        /// <summary>
        /// Indique si le menu latéral est réduit (icônes seulement)
        /// </summary>
        public bool IsMenuCollapsed
        {
            get => _isMenuCollapsed;
            set
            {
                if (SetProperty(ref _isMenuCollapsed, value))
                {
                    OnPropertyChanged(nameof(IsMenuExpanded));
                }
            }
        }

        /// <summary>
        /// Inverse de IsMenuCollapsed pour les bindings
        /// </summary>
        public bool IsMenuExpanded => !_isMenuCollapsed;

        /// <summary>
        /// Indique si un utilisateur est actuellement connecté.
        /// </summary>
        public bool IsUserLoggedIn => _authService.CurrentUser != null;

        #endregion
        public ICommand LogoutCommand { get; }
        public ICommand OpenProfileCommand { get; }
        public ICommand OpenLoginCommand { get; }
        public ICommand OpenMenuCommand { get; }
        public ICommand CloseMenuCommand { get; }
        public ICommand ToggleMenuCommand { get; }

        #region methodes
        /// <summary>
        /// Charge tous les exercices depuis la base de données
        /// </summary>
        public async Task LoadExercicesAsync()
        {
            try
            {
                var exercices = await _exerciceService.GetAllExerciceAsync();

                // Effacer et recharger la collection
                Exercices.Clear();
                foreach (var exercice in exercices)
                {
                    Exercices.Add(exercice);
                }

                // Initialiser l'exercice courant si pas déjà défini
                if ( exercices.Any())
                {
                    // Prendre l'exercice non clôturé ou le plus récent
                    var activeExercice = exercices.FirstOrDefault(e => !e.EstCloture)
                                        ?? exercices.First();
                    _exerciceService.CurrentExercice = activeExercice;
                }

                // Mettre à jour le texte avec l'exercice actuel
                if (_exerciceService.CurrentExercice != null)
                {
                    ExerciceText = _exerciceService.CurrentExercice.Libelle!;
                }

                // Notifier le changement
                OnPropertyChanged(nameof(Exercices));
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors du chargement des exercices : {ex.Message}");
            }
        }

        /// <summary>
        /// Sélectionne un exercice spécifique
        /// </summary>
        private void SelectExercice(object? parameter)
        {
            if (parameter is int exerciceId)
            {
                var selectedExercice = Exercices.FirstOrDefault(e => e.Id == exerciceId);
                if (selectedExercice != null)
                {
                    // Utiliser la méthode du service pour notifier tous les abonnés
                    _exerciceService.SetCurrentExercice(selectedExercice);

                    // Mettre à jour le texte affiché
                    ExerciceText = selectedExercice.Libelle!;

                    // Notifier le changement
                    OnPropertyChanged(nameof(ExerciceText));
                }
            }
        }

        /// <summary>
        /// Gestionnaire d'événement pour les changements d'exercice
        /// </summary>
        private void OnExerciceChanged(object? sender, Exercice exercice)
        {
            // Mettre à jour l'interface utilisateur sur le thread UI
            Application.Current.Dispatcher.Invoke(() =>
            {
                ExerciceText = exercice.Libelle!;
                
                OnPropertyChanged(nameof(ExerciceText));

                // Vous pouvez ajouter d'autres notifications ici
                // Par exemple, recharger des données dépendantes de l'exercice

            });
        }

        /// <summary>
        /// Gestionnaire pour recharger la liste quand elle est modifiée
        /// </summary>
        private async void OnExercicesListChanged(object? sender, EventArgs e)
        {
            await Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                System.Diagnostics.Debug.WriteLine("🔄 Rafraîchissement de la liste des exercices...");
                await LoadExercicesAsync();
            });
        }
        private void InitializeUserData()
        {
            if (_authService.CurrentUser != null)
            {
                CommuneName = _authService.CurrentUser.Commune?.Nom ?? "Commune";
                UserIdentifier = _authService.CurrentUser.Username;
                UserEmail = _authService.CurrentUser.Email;
                UserPhone = string.IsNullOrWhiteSpace(_authService.CurrentUser.Tel)
                    ? "Téléphone non renseigné"
                    : _authService.CurrentUser.Tel;

                    // Rôle de l'utilisateur
                    UserRole = _authService.CurrentRoleName ?? "Rôle non défini";

                // Notifier les changements
                OnPropertyChanged(nameof(CommuneName));
                OnPropertyChanged(nameof(UserIdentifier));
                OnPropertyChanged(nameof(UserEmail));
                OnPropertyChanged(nameof(UserPhone));
                OnPropertyChanged(nameof(UserFullName));
                OnPropertyChanged(nameof(UserRole));
                OnPropertyChanged(nameof(IsUserLoggedIn));

                _openProfileCommand.RaiseCanExecuteChanged();
            }
            else
            {
                CommuneName = "Commune";
                UserIdentifier = "Non connecté";
                UserEmail = "Email non disponible";
                UserPhone = "Téléphone non disponible";
                    UserRole = "Non connecté";

                // Notifier les changements
                OnPropertyChanged(nameof(CommuneName));
                OnPropertyChanged(nameof(UserIdentifier));
                OnPropertyChanged(nameof(UserEmail));
                OnPropertyChanged(nameof(UserPhone));
                OnPropertyChanged(nameof(UserRole));
                OnPropertyChanged(nameof(IsUserLoggedIn));

                _openProfileCommand.RaiseCanExecuteChanged();
            }
        }

        private void Logout()
        {
            var result = MessageBox.Show(
                "Êtes-vous sûr de vouloir vous déconnecter ?",
                "Déconnexion",
                MessageBoxButton.YesNo,
                MessageBoxImage.Question);

            if (result == MessageBoxResult.Yes)
            {
                // Se désabonner de l'événement
                _exerciceService.ExerciceChanged -= OnExerciceChanged;

                _authService.Logout();
                _openProfileCommand.RaiseCanExecuteChanged();

                var loginWindow = new Views.LoginWindow();
                loginWindow.Show();

                Application.Current.Windows.OfType<Window>()
                    .FirstOrDefault(w => w is MainWindow)?.Close();
            }
        }

        private void OpenLogin()
        {
            // Ouvre la fenêtre de connexion et ferme la fenêtre principale actuelle
            var loginWindow = new Views.LoginWindow();
            loginWindow.Show();

            Application.Current.Windows.OfType<Window>()
                .FirstOrDefault(w => w is MainWindow)?.Close();
        }

        private void ShowProfile()
        {
            if (_authService.CurrentUser == null)
                return;

            var profileWindow = new Views.ProfileWindow(_authService.CurrentUser);
            profileWindow.Owner = Application.Current.Windows
                .OfType<Window>()
                .FirstOrDefault(w => w is MainWindow);

            var result = profileWindow.ShowDialog();

            // Rafraîchir les données si sauvegardées
            if (result == true)
            {
                OnPropertyChanged(nameof(UserFullName));
                OnPropertyChanged(nameof(UserEmail));
                OnPropertyChanged(nameof(UserPhone));
            }
        }

        public void UpdatePageTitle(string title)
        {
            CurrentPageTitle = title;
            OnPropertyChanged(nameof(CurrentPageTitle));
        }

        private async Task RafraichirEtatSessionAsync()
        {
            try
            {
                await _exerciceService.RefreshCurrentExerciceAsync();
                await SessionManager.RefreshPermissionsAsync();
            }
            catch
            {
                // Silencieux : ne doit jamais perturber le reste de l'application.
            }
        }

        #region Notifications in-app

        private async Task RafraichirNotificationsAsync()
        {
            try
            {
                var notifications = await _notificationCenterService.GetMesNotificationsAsync();

                Notifications.Clear();
                foreach (var n in notifications)
                    Notifications.Add(n);

                NombreNotificationsNonLues = await _notificationCenterService.GetNombreNonLuesAsync();
            }
            catch
            {
                // Silencieux : ne doit jamais perturber le reste de l'application.
            }
        }

        private async Task OuvrirNotificationAsync(Notification? notification)
        {
            if (notification == null) return;

            try
            {
                if (!notification.EstLue)
                {
                    await _notificationCenterService.MarquerCommeLuAsync(notification.Id);
                    await RafraichirNotificationsAsync();
                }

                NaviguerVersEntite(notification.EntityType, notification.EntityId);
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur : {ex.Message}");
            }
        }

        private async Task MarquerToutesLuesAsync()
        {
            try
            {
                await _notificationCenterService.MarquerToutesCommeLuesAsync();
                await RafraichirNotificationsAsync();
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur : {ex.Message}");
            }
        }

        private void NaviguerVersEntite(string entityType, int entityId)
        {
            switch (entityType)
            {
                case EntityTypes.Mandat:
                    UpdatePageTitle("MANDAT - DÉTAILS");
                    _navigationService.NavigateTo(new Views.Pages.MandatDetailPage(entityId));
                    break;
                default:
                    NotificationService.ShowInfo("Navigation non disponible pour ce type d'élément.");
                    break;
            }
        }

        #endregion

        /// <summary>
        /// Rafraîchir la liste des exercices (utile après ajout/modification)
        /// </summary>
        public async Task RefreshExercicesAsync()
        {
            await LoadExercicesAsync();
        }

        public void Dispose()
        {
            if (!_isDisposed)
            {
                _exerciceService.ExerciceChanged -= OnExerciceChanged;
                GlobalEvents.ExercicesListChanged -= OnExercicesListChanged;
                _notificationTimer?.Stop();
                _notificationTimer = null;
                _isDisposed = true; ;
            }
        }

        //protected override void OnDispose()
        //{
        //    _exerciceService.ExerciceChanged -= OnExerciceChanged;
        //    GlobalEvents.ExercicesListChanged -= OnExercicesListChanged;
        //    base.OnDispose();
        //}
        #endregion

    }
}