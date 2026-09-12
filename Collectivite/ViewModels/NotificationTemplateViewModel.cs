using Collectivite.Models;
using Collectivite.Services;
using Collectivite.Utils;
using System;
using System.Collections.ObjectModel;
using System.Linq;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Collectivite.ViewModels
{
    /// <summary>
    /// ViewModel de l'écran d'administration "Configuration des notifications" : édite le texte
    /// (avec placeholders), le public visé (permission requise) et l'activation de chaque modèle
    /// de notification in-app seedé par défaut (voir SeedNotificationTemplates). Aucun code
    /// spécifique à un événement métier — un seul écran pour tous les modèles.
    /// </summary>
    public class NotificationTemplateViewModel : ViewModelBase
    {
        private readonly NotificationCenterService _notificationCenterService = new();
        private readonly PermissionService _permissionService = new();

        private bool _isLoading;
        private bool _isDialogOpen;
        private NotificationTemplate _dialogTemplate = new();

        public NotificationTemplateViewModel()
        {
            LoadCommand = new RelayCommand(async _ => await LoadAsync());
            OpenEditDialogCommand = new RelayCommand<NotificationTemplate>(template => OpenEditDialog(template));
            SaveCommand = new RelayCommand(async _ => await SaveAsync());
            CloseDialogCommand = new RelayCommand(_ => IsDialogOpen = false);

            _ = LoadAsync();
        }

        public ObservableCollection<NotificationTemplate> Templates { get; } = new();
        public ObservableCollection<Permission> PermissionsDisponibles { get; } = new();

        public TypeNotification[] TypesDisponibles { get; } = Enum.GetValues<TypeNotification>();

        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }

        public bool IsDialogOpen
        {
            get => _isDialogOpen;
            set => SetProperty(ref _isDialogOpen, value);
        }

        public NotificationTemplate DialogTemplate
        {
            get => _dialogTemplate;
            set => SetProperty(ref _dialogTemplate, value);
        }

        public bool CanManage => SessionManager.HasPermission("Notification.Manage");

        public ICommand LoadCommand { get; }
        public ICommand OpenEditDialogCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand CloseDialogCommand { get; }

        private async Task LoadAsync()
        {
            if (!CanManage)
            {
                NotificationService.ShowWarning("Vous n'avez pas la permission de consulter les modèles de notification.");
                return;
            }

            IsLoading = true;
            try
            {
                var templates = await _notificationCenterService.GetTemplatesAsync();
                Templates.Clear();
                foreach (var t in templates) Templates.Add(t);

                if (PermissionsDisponibles.Count == 0)
                {
                    var permissions = await _permissionService.GetAllAsync();
                    foreach (var p in permissions.OrderBy(p => p.Code))
                        PermissionsDisponibles.Add(p);
                }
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

        private void OpenEditDialog(NotificationTemplate? template)
        {
            if (template == null) return;
            if (!CanManage)
            {
                NotificationService.ShowWarning("Vous n'avez pas la permission de modifier les modèles de notification.");
                return;
            }

            DialogTemplate = new NotificationTemplate
            {
                Id = template.Id,
                Code = template.Code,
                Libelle = template.Libelle,
                Titre = template.Titre,
                Corps = template.Corps,
                EntityType = template.EntityType,
                PermissionDestinataire = template.PermissionDestinataire,
                Type = template.Type,
                IsActive = template.IsActive
            };

            IsDialogOpen = true;
        }

        private async Task SaveAsync()
        {
            try
            {
                var (success, message) = await _notificationCenterService.UpdateTemplateAsync(DialogTemplate);

                if (success)
                {
                    NotificationService.ShowSuccess(message);
                    IsDialogOpen = false;
                    await LoadAsync();
                }
                else
                {
                    NotificationService.ShowWarning(message);
                }
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur : {ex.Message}");
            }
        }
    }
}
