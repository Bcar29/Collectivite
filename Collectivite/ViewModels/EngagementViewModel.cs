using Collectivite.Models;
using Collectivite.Services;
using Collectivite.Utils;
using System;
using System.Collections.ObjectModel;
using System.Windows;
using System.Windows.Input;

namespace Collectivite.ViewModels
{
    /// <summary>
    /// ViewModel pour la liste des engagements
    /// </summary>
    public class EngagementViewModel : ViewModelBase, IDisposable
    {
        // private readonly string _accessDeniedMessage = "Vous n'avez pas la permission pour cette action.";
        private bool _isLoading;
        private Engagement? _selectedEngagement;
        private string _searchText;
        private int? _selectedExerciceId;
        private bool _isDisposed;
        private readonly ExerciceService _exerciceService;

        // Pagination
        private const int TaillePage = 20;
        private int _pageNumber = 1;
        private int _totalCount;
        private bool _isRecherche;


        public EngagementViewModel()
        {
            _searchText = string.Empty;
            _exerciceService = ExerciceService.Instance;
            _exerciceService.ExerciceChanged += OnExerciceChanged;

            // Commandes
            LoadDataCommand = new RelayCommand(async _ => await LoadDataResetAsync());
            SearchCommand = new RelayCommand(async _ => await SearchResetAsync());
            OpenDetailsCommand = new RelayCommand<Engagement>(engagement => OpenDetails(engagement));
            OpenEditCommand = new RelayCommand<Engagement>(engagement => OpenEdit(engagement));
            DeleteCommand = new RelayCommand<Engagement>(async engagement => await DeleteAsync(engagement));
            NextPageCommand = new RelayCommand(async _ => await ChangerPageAsync(PageNumber + 1), _ => PageNumber < TotalPages);
            PreviousPageCommand = new RelayCommand(async _ => await ChangerPageAsync(PageNumber - 1), _ => PageNumber > 1);
            //ShowStatistiquesCommand = new RelayCommand(async _ => await ShowStatistiquesAsync());

            // Charger les données
            LoadDataCommand.Execute(null);
        }

        #region Permissions

        public bool CanViewEngagement => SessionManager.HasPermission("Engagement.View");
        public bool CanCreateEngagement => SessionManager.HasPermission("Engagement.Create");
        public bool CanEditEngagement => SessionManager.HasPermission("Engagement.Edit");
        public bool CanDeleteEngagement => SessionManager.HasPermission("Engagement.Delete");

        #endregion

        #region Properties

        public ObservableCollection<Engagement> Engagements { get; } = new();

        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }

        public Engagement? SelectedEngagement
        {
            get => _selectedEngagement;
            set => SetProperty(ref _selectedEngagement, value);
        }

        public string SearchText
        {
            get => _searchText;
            set => SetProperty(ref _searchText, value);
        }

        public int? SelectedExerciceId
        {
            get => _selectedExerciceId;
            set
            {
                if (SetProperty(ref _selectedExerciceId, value))
                {
                    LoadDataCommand.Execute(null);
                }
            }
        }

        public int TotalEngagements => Engagements.Count;

        public int PageNumber
        {
            get => _pageNumber;
            set => SetProperty(ref _pageNumber, value);
        }

        public int TotalCount
        {
            get => _totalCount;
            set
            {
                if (SetProperty(ref _totalCount, value))
                {
                    OnPropertyChanged(nameof(TotalPages));
                }
            }
        }

        public int TotalPages => Math.Max(1, (int)Math.Ceiling(TotalCount / (double)TaillePage));

        #endregion

        #region Commands

        public ICommand LoadDataCommand { get; }
        public ICommand SearchCommand { get; }
        public ICommand OpenDetailsCommand { get; }
        public ICommand OpenEditCommand { get; }
        public ICommand DeleteCommand { get; }
        public ICommand NextPageCommand { get; }
        public ICommand PreviousPageCommand { get; }
        //public ICommand ShowStatistiquesCommand { get; }

        #endregion

        #region Methods
        private async void OnExerciceChanged(object? sender, Exercice exercice)
        {
            await Application.Current.Dispatcher.InvokeAsync(async () =>
            {
                await LoadDataAsync();
            });
        }
        private async System.Threading.Tasks.Task LoadDataResetAsync()
        {
            _isRecherche = false;
            PageNumber = 1;
            await LoadDataAsync();
        }

        private async System.Threading.Tasks.Task LoadDataAsync()
        {
            IsLoading = true;

            try
            {
                if (!CanViewEngagement)
                {
                    NotificationService.ShowWarning("Accès refusé : vous n'avez pas la permission de consulter les engagements.");
                    Engagements.Clear();
                    IsLoading = false;
                    return;
                }

                var service = new EngagementService();
                List<Engagement> engagements;
                int totalCount;

                if (SelectedExerciceId.HasValue)
                {
                    (engagements, totalCount) = await service.GetEngagementsByExerciceAsync(SelectedExerciceId.Value, PageNumber, TaillePage);
                }
                else
                {
                    (engagements, totalCount) = await service.GetEngagementsPagedAsync(PageNumber, TaillePage);
                }

                TotalCount = totalCount;

                Engagements.Clear();
                foreach (var engagement in engagements)
                {
                    Engagements.Add(engagement);
                }

                OnPropertyChanged(nameof(TotalEngagements));
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors du chargement : {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async System.Threading.Tasks.Task ChangerPageAsync(int nouvellePage)
        {
            if (nouvellePage < 1 || nouvellePage > TotalPages) return;
            PageNumber = nouvellePage;
            await (_isRecherche ? SearchAsync() : LoadDataAsync());
        }

        private async System.Threading.Tasks.Task SearchResetAsync()
        {
            _isRecherche = true;
            PageNumber = 1;
            await SearchAsync();
        }

        private async System.Threading.Tasks.Task SearchAsync()
        {
            IsLoading = true;

            try
            {
                if (!CanViewEngagement)
                {
                    NotificationService.ShowWarning("Accès refusé : vous n'avez pas la permission de consulter les engagements.");
                    Engagements.Clear();
                    IsLoading = false;
                    return;
                }

                var service = new EngagementService();
                var (results, totalCount) = await service.SearchEngagementsAsync(SearchText, PageNumber, TaillePage);
                TotalCount = totalCount;

                Engagements.Clear();
                foreach (var engagement in results)
                {
                    Engagements.Add(engagement);
                }

                OnPropertyChanged(nameof(TotalEngagements));
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors de la recherche : {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void OpenDetails(Engagement? engagement)
        {
            if (engagement == null) return;

            if (!CanViewEngagement)
            {
                NotificationService.ShowWarning("Accès refusé : vous n'avez pas la permission de consulter les engagements.");
                return;
            }

            NavigationService.Instance.NavigateTo(new Views.Pages.EngagementDetailPage(engagement.Id));
        }

        private void OpenEdit(Engagement? engagement)
        {
            if (engagement == null) return;

            if (!CanEditEngagement)
            {
                NotificationService.ShowWarning("Accès refusé : vous n'avez pas la permission de modifier les engagements.");
                return;
            }

            NavigationService.Instance.NavigateTo(new Views.Pages.EngagementFormPage(engagement.Id));
        }

        private async System.Threading.Tasks.Task DeleteAsync(Engagement? engagement)
        {
            if (engagement == null) return;

            if (!CanDeleteEngagement)
            {
                NotificationService.ShowWarning("Accès refusé : vous n'avez pas la permission de supprimer les engagements.");
                return;
            }

            var result = MessageBox.Show(
                $"Êtes-vous sûr de vouloir supprimer cet engagement ?\n\n" +
                $"Objet : {engagement.Objet}\n" +
                $"Montant : {engagement.MontantEngagement:N0} GNF\n" +
                $"Tiers : {engagement.Tiers?.Nom}\n\n" +
                "Cette action est irréversible.",
                "Confirmation de suppression",
                MessageBoxButton.YesNo,
                MessageBoxImage.Warning);

            if (result == MessageBoxResult.Yes)
            {
                IsLoading = true;

                var service = new EngagementService();
                var (success, message) = await service.DeleteEngagementAsync(engagement.Id);

                if (success)
                {
                    NotificationService.ShowSuccess(message);
                }
                else
                {
                    NotificationService.ShowWarning(message);
                }

                if (success)
                {
                    await LoadDataAsync();
                }

                IsLoading = false;
            }
        }

        //private async System.Threading.Tasks.Task ShowStatistiquesAsync()
        //{
        //    try
        //    {
        //        var service = new EngagementService();
        //        var stats = await service.GetStatistiquesAsync(SelectedExerciceId);

        //        var message = $"📊 STATISTIQUES DES ENGAGEMENTS\n\n" +
        //                     $"Total d'engagements : {stats.TotalEngagements}\n" +
        //                     $"Montant total : {stats.MontantTotal:N0} GNF\n" +
        //                     $"Montant moyen : {stats.MontantMoyen:N0} GNF\n\n" +
        //                     $"Top 10 des tiers :\n";

        //        foreach (var item in stats.Top10Tiers)
        //        {
        //            message += $"• {item.Key} : {item.Value:N0} GNF\n";
        //        }

        //        MessageBox.Show(message, "Statistiques",
        //            MessageBoxButton.OK, MessageBoxImage.Information);
        //    }
        //    catch (Exception ex)
        //    {
        //        MessageBox.Show($"Erreur : {ex.Message}", "Erreur",
        //            MessageBoxButton.OK, MessageBoxImage.Error);
        //    }
        //}

        /// <summary>
        /// Nettoyer les ressources et se désabonner des événements
        /// </summary>
        public void Dispose()
        {
            if (!_isDisposed)
            {
                _exerciceService.ExerciceChanged -= OnExerciceChanged;
                _isDisposed = true;
            }
        }

        #endregion
    }
}