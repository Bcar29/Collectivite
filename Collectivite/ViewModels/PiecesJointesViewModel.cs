using Collectivite.Models;
using Collectivite.Services;
using Collectivite.Utils;
using Microsoft.Win32;
using System;
using System.Collections.ObjectModel;
using System.Threading.Tasks;
using System.Windows.Input;

namespace Collectivite.ViewModels
{
    /// <summary>
    /// ViewModel générique de la liste des pièces jointes d'un enregistrement. Réutilisable
    /// tel quel pour n'importe quel modèle configuré : seuls EntityType et EntityId varient
    /// (voir Views/Controls/PiecesJointesControl). Toutes les règles (activation, extensions,
    /// taille, nombre max) viennent de PieceJointeService / ConfigurationEntite.
    /// </summary>
    public class PiecesJointesViewModel : ViewModelBase
    {
        private readonly PieceJointeService _service = new();
        private readonly ConfigurationEntiteService _configService = new();
        private readonly string _entityType;
        private readonly int _entityId;

        private bool _isLoading;
        private bool _piecesJointesActivees;
        private int _nombreMaxFichiers = 5;

        public PiecesJointesViewModel(string entityType, int entityId)
        {
            _entityType = entityType;
            _entityId = entityId;

            AjouterCommand = new RelayCommand(async _ => await AjouterAsync(), _ => PeutAjouter);
            SupprimerCommand = new RelayCommand<PieceJointe>(async pj => await SupprimerAsync(pj));
            OuvrirCommand = new RelayCommand<PieceJointe>(pj => Ouvrir(pj));

            _ = ChargerAsync();
        }

        public ObservableCollection<PieceJointe> PiecesJointes { get; } = new();

        public bool IsLoading
        {
            get => _isLoading;
            set => SetProperty(ref _isLoading, value);
        }

        public bool PiecesJointesActivees
        {
            get => _piecesJointesActivees;
            private set => SetProperty(ref _piecesJointesActivees, value);
        }

        public bool PeutAjouter => PiecesJointesActivees && PiecesJointes.Count < _nombreMaxFichiers;

        public ICommand AjouterCommand { get; }
        public ICommand SupprimerCommand { get; }
        public ICommand OuvrirCommand { get; }

        private async Task ChargerAsync()
        {
            IsLoading = true;
            try
            {
                var config = await _configService.GetByEntityTypeAsync(_entityType);
                PiecesJointesActivees = config?.PiecesJointesActives ?? false;
                _nombreMaxFichiers = config?.NombreMaxFichiers ?? 5;

                if (!PiecesJointesActivees)
                    return;

                var liste = await _service.GetPiecesJointesAsync(_entityType, _entityId);
                PiecesJointes.Clear();
                foreach (var pieceJointe in liste)
                    PiecesJointes.Add(pieceJointe);

                OnPropertyChanged(nameof(PeutAjouter));
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors du chargement des pièces jointes : {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task AjouterAsync()
        {
            var dialog = new OpenFileDialog
            {
                Title = "Sélectionner une pièce jointe",
                Multiselect = false
            };

            if (dialog.ShowDialog() != true)
                return;

            var (success, message, _) = await _service.AjouterAsync(_entityType, _entityId, dialog.FileName);

            if (success)
            {
                NotificationService.ShowSuccess(message);
                await ChargerAsync();
            }
            else
            {
                NotificationService.ShowError(message);
            }
        }

        private async Task SupprimerAsync(PieceJointe? pieceJointe)
        {
            if (pieceJointe == null)
                return;

            var (success, message) = await _service.SupprimerAsync(pieceJointe.Id);

            if (success)
            {
                NotificationService.ShowSuccess(message);
                await ChargerAsync();
            }
            else
            {
                NotificationService.ShowError(message);
            }
        }

        private void Ouvrir(PieceJointe? pieceJointe)
        {
            if (pieceJointe == null)
                return;

            var (success, message) = _service.Ouvrir(pieceJointe);
            if (!success)
                NotificationService.ShowError(message);
        }
    }
}
