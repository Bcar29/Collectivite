using Collectivite.Models;
using Collectivite.Services;
using Collectivite.Utils;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Linq;
using System.Text.Json;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Collectivite.ViewModels
{
    /// <summary>
    /// ViewModel de l'écran d'administration "Configuration des modèles" : active/désactive
    /// les champs dynamiques et les pièces jointes par modèle, ajuste leurs limites, et gère
    /// les définitions de champs dynamiques de chaque modèle. Un seul écran pour tous les
    /// modèles configurés (Facture, Mandat, Tiers, ...), sans code spécifique à l'un d'eux.
    /// </summary>
    public class ConfigurationEntiteViewModel : ViewModelBase
    {
        private readonly ConfigurationEntiteService _configService = new();
        private readonly ChampDynamiqueService _champService = new();

        private bool _isLoading;
        private bool _isDialogOpen;
        private ConfigurationEntite _dialogConfiguration = new();

        private ConfigurationEntite? _configurationCourante;
        private bool _isChampsDialogOpen;
        private ChampDynamiqueDefinition _nouveauChamp = new();
        private string _nouvellesOptionsTexte = string.Empty;

        public ConfigurationEntiteViewModel()
        {
            LoadCommand = new RelayCommand(async _ => await LoadAsync());
            OpenEditDialogCommand = new RelayCommand<ConfigurationEntite>(config => OpenEditDialog(config));
            SaveCommand = new RelayCommand(async _ => await SaveAsync());
            CloseDialogCommand = new RelayCommand(_ => IsDialogOpen = false);

            OpenChampsDialogCommand = new RelayCommand<ConfigurationEntite>(async config => await OpenChampsDialogAsync(config));
            AjouterChampCommand = new RelayCommand(async _ => await AjouterChampAsync(), _ => CanManageChamps);
            SupprimerChampCommand = new RelayCommand<ChampDynamiqueDefinition>(async champ => await SupprimerChampAsync(champ));
            CloseChampsDialogCommand = new RelayCommand(_ => IsChampsDialogOpen = false);

            _ = LoadAsync();
        }

        public ObservableCollection<ConfigurationEntite> Configurations { get; } = new();

        public ObservableCollection<ChampDynamiqueDefinition> ChampsDuModele { get; } = new();

        public List<TypeChampDynamique> TypesDisponibles { get; } =
            Enum.GetValues<TypeChampDynamique>().ToList();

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

        public ConfigurationEntite DialogConfiguration
        {
            get => _dialogConfiguration;
            set => SetProperty(ref _dialogConfiguration, value);
        }

        public bool IsChampsDialogOpen
        {
            get => _isChampsDialogOpen;
            set => SetProperty(ref _isChampsDialogOpen, value);
        }

        public string ChampsDialogTitle => _configurationCourante == null
            ? "Champs dynamiques"
            : $"Champs dynamiques — {_configurationCourante.Libelle}";

        public ChampDynamiqueDefinition NouveauChamp
        {
            get => _nouveauChamp;
            set => SetProperty(ref _nouveauChamp, value);
        }

        /// <summary>Saisie libre, séparée par des virgules, pour les options d'un champ de type Liste.</summary>
        public string NouvellesOptionsTexte
        {
            get => _nouvellesOptionsTexte;
            set => SetProperty(ref _nouvellesOptionsTexte, value);
        }

        public bool CanEdit => SessionManager.HasPermission("ConfigurationEntite.Edit");
        public bool CanManageChamps => SessionManager.HasPermission("ChampDynamique.Manage");

        public ICommand LoadCommand { get; }
        public ICommand OpenEditDialogCommand { get; }
        public ICommand SaveCommand { get; }
        public ICommand CloseDialogCommand { get; }

        public ICommand OpenChampsDialogCommand { get; }
        public ICommand AjouterChampCommand { get; }
        public ICommand SupprimerChampCommand { get; }
        public ICommand CloseChampsDialogCommand { get; }

        private async Task LoadAsync()
        {
            IsLoading = true;
            try
            {
                var configurations = await _configService.GetAllAsync();
                Configurations.Clear();
                foreach (var configuration in configurations)
                    Configurations.Add(configuration);
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors du chargement des configurations : {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void OpenEditDialog(ConfigurationEntite? configuration)
        {
            if (configuration == null)
                return;

            // Copie de travail : on ne modifie l'entité affichée dans la grille qu'après un
            // enregistrement réussi, pour permettre l'annulation sans effet de bord.
            DialogConfiguration = new ConfigurationEntite
            {
                Id = configuration.Id,
                EntityType = configuration.EntityType,
                Libelle = configuration.Libelle,
                ChampsDynamiquesActifs = configuration.ChampsDynamiquesActifs,
                PiecesJointesActives = configuration.PiecesJointesActives,
                NombreMaxFichiers = configuration.NombreMaxFichiers,
                TailleMaxFichierMo = configuration.TailleMaxFichierMo,
                ExtensionsAutorisees = configuration.ExtensionsAutorisees,
                IsActive = configuration.IsActive
            };

            IsDialogOpen = true;
        }

        private async Task SaveAsync()
        {
            var (success, message) = await _configService.UpdateAsync(DialogConfiguration);

            if (success)
            {
                NotificationService.ShowSuccess(message);
                IsDialogOpen = false;
                await LoadAsync();
            }
            else
            {
                NotificationService.ShowError(message);
            }
        }

        private async Task OpenChampsDialogAsync(ConfigurationEntite? configuration)
        {
            if (configuration == null)
                return;

            _configurationCourante = configuration;
            OnPropertyChanged(nameof(ChampsDialogTitle));

            NouveauChamp = new ChampDynamiqueDefinition
            {
                EntityType = configuration.EntityType,
                TypeDonnee = TypeChampDynamique.Texte
            };
            NouvellesOptionsTexte = string.Empty;

            await ChargerChampsAsync();

            IsChampsDialogOpen = true;
        }

        private async Task ChargerChampsAsync()
        {
            if (_configurationCourante == null)
                return;

            var definitions = await _champService.GetDefinitionsAsync(_configurationCourante.EntityType);
            ChampsDuModele.Clear();
            foreach (var definition in definitions)
                ChampsDuModele.Add(definition);
        }

        private async Task AjouterChampAsync()
        {
            if (_configurationCourante == null)
                return;

            if (string.IsNullOrWhiteSpace(NouveauChamp.Code) || string.IsNullOrWhiteSpace(NouveauChamp.Libelle))
            {
                NotificationService.ShowWarning("Le code et le libellé du champ sont obligatoires.");
                return;
            }

            var champ = new ChampDynamiqueDefinition
            {
                EntityType = _configurationCourante.EntityType,
                Code = NouveauChamp.Code.Trim(),
                Libelle = NouveauChamp.Libelle.Trim(),
                TypeDonnee = NouveauChamp.TypeDonnee,
                Obligatoire = NouveauChamp.Obligatoire,
                ValeurParDefaut = NouveauChamp.ValeurParDefaut,
                Ordre = ChampsDuModele.Count,
                IsActive = true
            };

            if (champ.TypeDonnee == TypeChampDynamique.Liste)
            {
                var options = NouvellesOptionsTexte
                    .Split(',', StringSplitOptions.RemoveEmptyEntries | StringSplitOptions.TrimEntries)
                    .ToList();
                champ.OptionsJson = JsonSerializer.Serialize(options);
            }

            var (success, message) = await _champService.CreerDefinitionAsync(champ);

            if (success)
            {
                NotificationService.ShowSuccess(message);
                NouveauChamp = new ChampDynamiqueDefinition
                {
                    EntityType = _configurationCourante.EntityType,
                    TypeDonnee = TypeChampDynamique.Texte
                };
                NouvellesOptionsTexte = string.Empty;
                await ChargerChampsAsync();
            }
            else
            {
                NotificationService.ShowError(message);
            }
        }

        private async Task SupprimerChampAsync(ChampDynamiqueDefinition? champ)
        {
            if (champ == null)
                return;

            var (success, message) = await _champService.SupprimerDefinitionAsync(champ.Id);

            if (success)
            {
                NotificationService.ShowSuccess(message);
                await ChargerChampsAsync();
            }
            else
            {
                NotificationService.ShowError(message);
            }
        }
    }
}
