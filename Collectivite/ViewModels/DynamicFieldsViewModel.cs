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
    /// ViewModel générique des champs dynamiques d'un enregistrement. Réutilisable tel quel
    /// pour n'importe quel modèle configuré : seuls EntityType et EntityId varient (voir
    /// Views/Controls/DynamicFieldsControl). Le formulaire est entièrement piloté par les
    /// ChampDynamiqueDefinition actives pour EntityType.
    /// </summary>
    public class DynamicFieldsViewModel : ViewModelBase
    {
        private readonly ChampDynamiqueService _service = new();
        private readonly ConfigurationEntiteService _configService = new();
        private readonly string _entityType;
        private readonly int _entityId;

        private bool _isLoading;
        private bool _champsDynamiquesActifs;

        public DynamicFieldsViewModel(string entityType, int entityId)
        {
            _entityType = entityType;
            _entityId = entityId;

            EnregistrerCommand = new RelayCommand(async _ => await EnregistrerAsync());

            _ = ChargerAsync();
        }

        public ObservableCollection<ChampDynamiqueItemViewModel> Champs { get; } = new();

        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }

        public bool ChampsDynamiquesActifs
        {
            get => _champsDynamiquesActifs;
            private set => SetProperty(ref _champsDynamiquesActifs, value);
        }

        public ICommand EnregistrerCommand { get; }

        private async Task ChargerAsync()
        {
            IsLoading = true;
            try
            {
                var config = await _configService.GetByEntityTypeAsync(_entityType);
                ChampsDynamiquesActifs = config?.ChampsDynamiquesActifs ?? false;

                if (!ChampsDynamiquesActifs)
                    return;

                var definitions = await _service.GetDefinitionsAsync(_entityType);
                var valeurs = await _service.GetValeursAsync(_entityType, _entityId);

                Champs.Clear();
                foreach (var definition in definitions)
                {
                    valeurs.TryGetValue(definition.Code, out var valeurActuelle);
                    Champs.Add(new ChampDynamiqueItemViewModel(definition, valeurActuelle));
                }
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors du chargement des champs dynamiques : {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        /// <summary>Enregistre les valeurs saisies. Peut être appelée par le bouton dédié du contrôle,
        /// ou directement par le ViewModel parent lors de l'enregistrement global de l'entité.</summary>
        public async Task<bool> EnregistrerAsync()
        {
            if (!ChampsDynamiquesActifs)
                return true;

            var valeurs = Champs.ToDictionary(c => c.Definition.Code, c => c.ValeurBrute);
            var (success, message) = await _service.EnregistrerValeursAsync(_entityType, _entityId, valeurs);

            if (success)
                NotificationService.ShowSuccess(message);
            else
                NotificationService.ShowError(message);

            return success;
        }
    }
}
