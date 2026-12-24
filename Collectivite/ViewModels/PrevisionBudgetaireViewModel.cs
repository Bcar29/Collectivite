using Collectivite.Models;
using Collectivite.Services;
using Collectivite.Utils;
using System;
using System.Collections.Generic;
using System.Collections.ObjectModel;
using System.Globalization;
using System.Linq;
using System.Threading.Tasks;
using System.Windows;
using System.Windows.Input;

namespace Collectivite.ViewModels
{
    /// <summary>Un exercice historique d'une ligne, avec exclusion manuelle possible.</summary>
    public class PrevisionDetailViewModel : ViewModelBase
    {
        private readonly PrevisionLigneViewModel _parent;

        public PrevisionGenereeDetail Detail { get; }

        public PrevisionDetailViewModel(PrevisionGenereeDetail detail, PrevisionLigneViewModel parent)
        {
            Detail = detail;
            _parent = parent;
        }

        public string Rang => Detail.RangLibelle;
        public string Exercice => Detail.LibelleExercice ?? Detail.Annee.ToString(CultureInfo.InvariantCulture);
        public bool EstDisponible => Detail.EstDisponible;
        public bool PeutExclure => Detail.EstDisponible && _parent.EstModifiable;

        public bool EstExclu
        {
            get => Detail.EstExcluParUtilisateur;
            set
            {
                if (Detail.EstExcluParUtilisateur == value || !PeutExclure) return;
                Detail.EstExcluParUtilisateur = value;
                OnPropertyChanged();
                _parent.RecalculerApresExclusion();
            }
        }

        public string Motif => Detail.EstExcluParUtilisateur
            ? "Exclu manuellement"
            : Detail.MotifIndisponibilite ?? string.Empty;

        public decimal? Prevision => Detail.EstDisponible ? Detail.MontantPrevision : null;
        public decimal? RealiseConstate => Detail.EstDisponible ? Detail.MontantRealiseConstate : null;
        public decimal? RealiseRetenu => Detail.EstDisponible ? Detail.MontantRealiseRetenu : null;
        public string Methode => Detail.EstDisponible ? Detail.MethodeLibelle : string.Empty;
        public decimal? ValeurIntermediaire => Detail.EstDisponible ? Detail.ValeurIntermediaire : null;
        public decimal PoidsNominal => Detail.PoidsNominal;
        public decimal PoidsNormalise => Detail.PoidsNormalise;
        public decimal Contribution => PrevisionCalculator.Arrondir(Detail.Contribution);

        public void Rafraichir()
        {
            OnPropertyChanged(nameof(PoidsNormalise));
            OnPropertyChanged(nameof(Contribution));
            OnPropertyChanged(nameof(Motif));
            OnPropertyChanged(nameof(PeutExclure));
        }
    }

    /// <summary>Une ligne proposée, éditable tant que la génération n'est pas appliquée.</summary>
    public class PrevisionLigneViewModel : ViewModelBase
    {
        private static readonly CultureInfo Fr = CultureInfo.GetCultureInfo("fr-FR");
        private readonly PrevisionBudgetaireViewModel _owner;

        public PrevisionGenereeLigne Ligne { get; }
        public ObservableCollection<PrevisionDetailViewModel> Details { get; }

        public PrevisionLigneViewModel(PrevisionGenereeLigne ligne, PrevisionBudgetaireViewModel owner)
        {
            Ligne = ligne;
            _owner = owner;
            Details = new ObservableCollection<PrevisionDetailViewModel>(
                ligne.Details.OrderBy(d => d.Rang).Select(d => new PrevisionDetailViewModel(d, this)));
        }

        public bool EstModifiable => _owner.EstModifiable;

        public string Code => Ligne.CodeNomenclature;
        public string Intitule => Ligne.IntituleNomenclature;
        public NatureType Nature => Ligne.Nature;
        public SectionType Section => Ligne.Section;

        public decimal? ValeurN1 => Valeur(1);
        public decimal? ValeurN2 => Valeur(2);
        public decimal? ValeurN3 => Valeur(3);
        public decimal? ValeurN4 => Valeur(4);

        private decimal? Valeur(int rang)
        {
            var d = Ligne.Details.FirstOrDefault(x => x.Rang == rang);
            return d != null && d.EstRetenu ? d.ValeurIntermediaire : null;
        }

        public decimal? MontantPropose => Ligne.MontantPropose;
        public decimal? MontantAjuste => Ligne.MontantAjuste;
        public decimal MontantExistant => Ligne.MontantExistant;
        public decimal? MontantFinal => Ligne.MontantFinal;
        public bool EstModifiee => Ligne.EstModifiee;
        public bool EstDepense => Ligne.Nature == NatureType.Depense;

        /// <summary>Verrouillage manuel : la dépense garde son montant lors de l'équilibrage automatique.</summary>
        public bool EstVerrouillee
        {
            get => Ligne.EstVerrouillee;
            set
            {
                if (Ligne.EstVerrouillee == value || !EstModifiable || !EstDepense) return;
                Ligne.EstVerrouillee = value;
                OnPropertyChanged();
                OnPropertyChanged(nameof(Explication));
                _owner.OnLigneModifiee();
            }
        }

        /// <summary>
        /// Montant retenu saisi en texte : accepte le format affiché (espaces de milliers, virgule)
        /// comme la saisie avec point décimal. Une saisie vide revient au montant de référence
        /// (ajusté par l'équilibrage, sinon proposé).
        /// </summary>
        public string MontantRetenuTexte
        {
            get => Ligne.MontantFinal?.ToString("N2", Fr) ?? string.Empty;
            set
            {
                if (!EstModifiable) return;

                if (string.IsNullOrWhiteSpace(value))
                {
                    Ligne.MontantRetenu = null;
                }
                else if (TryParseMontant(value, out var montant) && montant >= 0)
                {
                    montant = PrevisionCalculator.Arrondir(montant);
                    Ligne.MontantRetenu = montant == Ligne.MontantReference ? null : montant;
                    if (!Ligne.EstSelectionnee) Ligne.EstSelectionnee = true;
                }
                else
                {
                    NotificationService.ShowWarning($"« {value} » n'est pas un montant valide (nombre positif attendu).");
                }

                RafraichirMontants();
                _owner.OnLigneModifiee();
            }
        }

        public bool EstSelectionnee
        {
            get => Ligne.EstSelectionnee;
            set
            {
                if (Ligne.EstSelectionnee == value || !EstModifiable) return;
                Ligne.EstSelectionnee = value;
                OnPropertyChanged();
                _owner.OnLigneModifiee();
            }
        }

        public bool ForcerRemplacement
        {
            get => Ligne.ForcerRemplacement;
            set
            {
                if (Ligne.ForcerRemplacement == value || !EstModifiable) return;
                Ligne.ForcerRemplacement = value;
                OnPropertyChanged();
                _owner.OnLigneModifiee();
            }
        }

        /// <summary>Une saisie existe dans le budget cible et diffère de la proposition : risque d'écrasement.</summary>
        public bool ADejaUnMontant => Ligne.MontantExistant != 0;

        public string Statut => PrevisionExcelExporter.LibelleStatut(Ligne.Statut) + (Ligne.EstModifiee ? " (modifiée)" : string.Empty);

        public bool AAlertes => Ligne.AlertesFlags != AlertePrevision.Aucune;
        public string Alertes => Ligne.Alertes ?? string.Empty;
        public string Explication => PrevisionCalculator.ConstruireExplication(Ligne);

        public void RecalculerApresExclusion()
        {
            PrevisionCalculator.RecalculerProposition(Ligne);
            foreach (var d in Details) d.Rafraichir();
            OnPropertyChanged(nameof(ValeurN1));
            OnPropertyChanged(nameof(ValeurN2));
            OnPropertyChanged(nameof(ValeurN3));
            OnPropertyChanged(nameof(ValeurN4));
            OnPropertyChanged(nameof(MontantPropose));
            RafraichirMontants();
            _owner.OnLigneModifiee();
        }

        public void RafraichirEtat()
        {
            OnPropertyChanged(nameof(EstModifiable));
            foreach (var d in Details) d.Rafraichir();
        }

        public void RafraichirMontants()
        {
            OnPropertyChanged(nameof(MontantAjuste));
            OnPropertyChanged(nameof(MontantRetenuTexte));
            OnPropertyChanged(nameof(MontantFinal));
            OnPropertyChanged(nameof(EstModifiee));
            OnPropertyChanged(nameof(EstSelectionnee));
            OnPropertyChanged(nameof(Statut));
            OnPropertyChanged(nameof(Explication));
        }

        public static bool TryParseMontant(string text, out decimal value)
        {
            value = 0;
            if (string.IsNullOrWhiteSpace(text)) return false;

            var nettoye = new string(text.Where(c => !char.IsWhiteSpace(c) && c != ' ' && c != ' ').ToArray())
                .Replace("GNF", string.Empty, StringComparison.OrdinalIgnoreCase);

            return decimal.TryParse(nettoye, NumberStyles.Number, Fr, out value)
                   || decimal.TryParse(nettoye, NumberStyles.Number, CultureInfo.InvariantCulture, out value);
        }
    }

    /// <summary>
    /// Écran « Budget Préparatoire › Génération des prévisions » : calcul, ajustement,
    /// justification, enregistrement et report dans le budget de l'exercice cible.
    /// </summary>
    public class PrevisionBudgetaireViewModel : ViewModelBase
    {
        private readonly PrevisionBudgetaireService _service = new();
        private List<PrevisionLigneViewModel> _toutesLesLignes = new();
        private bool _chargementHistorique;

        public ObservableCollection<Exercice> ExercicesCibles { get; } = new();
        public ObservableCollection<PrevisionGeneration> Generations { get; } = new();
        public ObservableCollection<PrevisionLigneViewModel> LignesAffichees { get; } = new();

        public ICommand CalculerCommand { get; }
        public ICommand EnregistrerCommand { get; }
        public ICommand AppliquerCommand { get; }
        public ICommand ExporterCommand { get; }
        public ICommand RafraichirCommand { get; }
        public ICommand ToutSelectionnerCommand { get; }
        public ICommand ToutDeselectionnerCommand { get; }
        public ICommand EquilibrerCommand { get; }
        public ICommand AnnulerEquilibrageCommand { get; }
        public ICommand FermerJustificationCommand { get; }
        public ICommand AfficherJustificationCommand { get; }

        public PrevisionBudgetaireViewModel()
        {
            FermerJustificationCommand = new RelayCommand(_ => LigneJustifiee = null);
            AfficherJustificationCommand = new RelayCommand(p =>
            {
                if (p is PrevisionLigneViewModel ligne)
                {
                    SelectedLigne = ligne;
                    LigneJustifiee = ligne;
                }
            });
            EquilibrerCommand = new RelayCommand(_ => Equilibrer(), _ => EstModifiable && !IsLoading);
            AnnulerEquilibrageCommand = new RelayCommand(_ => AnnulerEquilibrage(),
                _ => EstModifiable && !IsLoading && _toutesLesLignes.Any(l => l.MontantAjuste.HasValue));
            CalculerCommand = new RelayCommand(async _ => await CalculerAsync(), _ => PeutGenerer && SelectedExerciceCible != null && !IsLoading);
            EnregistrerCommand = new RelayCommand(async _ => await EnregistrerAsync(), _ => PeutGenerer && EstModifiable && !IsLoading);
            AppliquerCommand = new RelayCommand(async _ => await AppliquerAsync(), _ => PeutAppliquer && EstModifiable && !IsLoading);
            ExporterCommand = new RelayCommand(_ => Exporter(), _ => Generation != null && !IsLoading);
            RafraichirCommand = new RelayCommand(async _ => await ChargerExercicesAsync());
            ToutSelectionnerCommand = new RelayCommand(_ => DefinirSelection(true), _ => EstModifiable);
            ToutDeselectionnerCommand = new RelayCommand(_ => DefinirSelection(false), _ => EstModifiable);

            _ = ChargerExercicesAsync();
        }

        // ═══════════════════════════════════════════════════════════
        // ÉTAT
        // ═══════════════════════════════════════════════════════════

        public bool PeutGenerer => SessionManager.HasPermission(PrevisionBudgetaireService.PermissionGenerer);
        public bool PeutAppliquer => SessionManager.HasPermission(PrevisionBudgetaireService.PermissionAppliquer);

        private bool _isLoading;
        public bool IsLoading
        {
            get => _isLoading;
            set { if (SetProperty(ref _isLoading, value)) CommandManager.InvalidateRequerySuggested(); }
        }

        private string _messageChargement = "Chargement...";
        public string MessageChargement
        {
            get => _messageChargement;
            set => SetProperty(ref _messageChargement, value);
        }

        public DateOnly DateReference { get; } = DateOnly.FromDateTime(DateTime.Today);

        private Exercice? _selectedExerciceCible;
        public Exercice? SelectedExerciceCible
        {
            get => _selectedExerciceCible;
            set
            {
                if (SetProperty(ref _selectedExerciceCible, value))
                    _ = ChargerHistoriqueAsync();
            }
        }

        private decimal _poidsN1 = 40m, _poidsN2 = 30m, _poidsN3 = 20m, _poidsN4 = 10m;
        public decimal PoidsN1 { get => _poidsN1; set => SetProperty(ref _poidsN1, value); }
        public decimal PoidsN2 { get => _poidsN2; set => SetProperty(ref _poidsN2, value); }
        public decimal PoidsN3 { get => _poidsN3; set => SetProperty(ref _poidsN3, value); }
        public decimal PoidsN4 { get => _poidsN4; set => SetProperty(ref _poidsN4, value); }

        private PrevisionGeneration? _selectedGenerationHistorique;
        public PrevisionGeneration? SelectedGenerationHistorique
        {
            get => _selectedGenerationHistorique;
            set
            {
                if (SetProperty(ref _selectedGenerationHistorique, value) && value != null && !_chargementHistorique)
                    _ = OuvrirGenerationAsync(value.Id);
            }
        }

        private PrevisionGeneration? _generation;
        public PrevisionGeneration? Generation
        {
            get => _generation;
            private set
            {
                if (!SetProperty(ref _generation, value)) return;
                OnPropertyChanged(nameof(EstModifiable));
                OnPropertyChanged(nameof(EstEnLectureSeule));
                OnPropertyChanged(nameof(AGeneration));
                OnPropertyChanged(nameof(TitreGeneration));
                OnPropertyChanged(nameof(ResumeExercices));
                OnPropertyChanged(nameof(ResumeEquilibrage));
                OnPropertyChanged(nameof(AEquilibrage));
                OnPropertyChanged(nameof(Avertissements));
                OnPropertyChanged(nameof(AAvertissements));
                OnPropertyChanged(nameof(PoidsAppliques));
                CommandManager.InvalidateRequerySuggested();
            }
        }

        public bool AGeneration => Generation != null;
        public bool EstModifiable => Generation != null && Generation.Statut == StatutGenerationPrevision.Brouillon;

        public string TitreGeneration => Generation == null
            ? string.Empty
            : Generation.Id == 0
                ? "Nouveau calcul (non enregistré)"
                : $"Génération #{Generation.Id} du {Generation.DateCreation:dd/MM/yyyy HH:mm} par {Generation.CreePar} — {Generation.StatutLibelle}" +
                  (Generation.DateApplication.HasValue ? $" le {Generation.DateApplication:dd/MM/yyyy HH:mm} par {Generation.AppliqueePar}" : string.Empty);

        public string ResumeEquilibrage => Generation?.ResumeEquilibrage ?? string.Empty;
        public bool AEquilibrage => !string.IsNullOrWhiteSpace(Generation?.ResumeEquilibrage);

        public string ResumeExercices => Generation?.ResumeExercices ?? string.Empty;
        public string Avertissements => Generation?.Avertissements ?? string.Empty;
        public bool AAvertissements => !string.IsNullOrWhiteSpace(Generation?.Avertissements);

        public string PoidsAppliques => Generation == null
            ? string.Empty
            : $"Poids N-1 / N-2 / N-3 / N-4 : {Generation.PoidsN1:0.##} / {Generation.PoidsN2:0.##} / {Generation.PoidsN3:0.##} / {Generation.PoidsN4:0.##} — date de référence {Generation.DateReference:dd/MM/yyyy}";

        // Onglets : 0 = RF, 1 = RI, 2 = DF, 3 = DI (même ordre que la saisie du budget)
        private int _selectedOngletIndex;
        public int SelectedOngletIndex
        {
            get => _selectedOngletIndex;
            set { if (SetProperty(ref _selectedOngletIndex, value)) AppliquerFiltre(); }
        }

        private bool _alertesSeulement;
        public bool AlertesSeulement
        {
            get => _alertesSeulement;
            set { if (SetProperty(ref _alertesSeulement, value)) AppliquerFiltre(); }
        }

        private string _recherche = string.Empty;
        public string Recherche
        {
            get => _recherche;
            set { if (SetProperty(ref _recherche, value)) AppliquerFiltre(); }
        }

        /// <summary>Ligne surlignée dans la grille (aucun effet sur la mise en page).</summary>
        private PrevisionLigneViewModel? _selectedLigne;
        public PrevisionLigneViewModel? SelectedLigne
        {
            get => _selectedLigne;
            set => SetProperty(ref _selectedLigne, value);
        }

        /// <summary>
        /// Ligne dont la justification est affichée. Ouverte uniquement par le bouton dédié ou un
        /// double-clic : l'ouvrir à la simple sélection rétrécissait la grille sous le curseur
        /// pendant le clic, qui n'atteignait alors jamais les cases « Retenir » / « Verrou ».
        /// </summary>
        private PrevisionLigneViewModel? _ligneJustifiee;
        public PrevisionLigneViewModel? LigneJustifiee
        {
            get => _ligneJustifiee;
            set { if (SetProperty(ref _ligneJustifiee, value)) OnPropertyChanged(nameof(ALigneJustifiee)); }
        }
        public bool ALigneJustifiee => LigneJustifiee != null;

        /// <summary>Génération affichée en consultation seule (déjà appliquée).</summary>
        public bool EstEnLectureSeule => Generation != null && !EstModifiable;

        // Totaux projetés : ce que portera le budget cible après application (montants retenus des
        // lignes écrites, montants existants des lignes conservées ou décochées), hors 110 / 662.
        private IEnumerable<PrevisionGenereeLigne> LignesModele => _toutesLesLignes.Select(l => l.Ligne);

        public decimal RessourcesFonctionnement => PrevisionCalculator.ProjeterSection(LignesModele, SectionType.Fonctionnement).Ressources;
        public decimal DepensesFonctionnement => PrevisionCalculator.ProjeterSection(LignesModele, SectionType.Fonctionnement).Depenses;
        public decimal EcartFonctionnement => RessourcesFonctionnement - DepensesFonctionnement;
        public decimal RessourcesInvestissement => PrevisionCalculator.ProjeterSection(LignesModele, SectionType.Investissement).Ressources;
        public decimal DepensesInvestissement => PrevisionCalculator.ProjeterSection(LignesModele, SectionType.Investissement).Depenses;
        public decimal EcartInvestissement => RessourcesInvestissement - DepensesInvestissement;

        /// <summary>Écart vérifié à l'approbation du budget : recettes (hors 110) − dépenses (hors 662).</summary>
        public decimal Ecart => EcartFonctionnement + EcartInvestissement;
        public bool EstEquilibre => Ecart == 0 && EcartFonctionnement == 0;
        public bool FonctionnementEquilibre => EcartFonctionnement == 0;
        public bool InvestissementEquilibre => EcartInvestissement == 0;

        public int NombreLignes => _toutesLesLignes.Count;
        public int NombreAlertes => _toutesLesLignes.Count(l => l.AAlertes);
        public int NombreSansProposition => _toutesLesLignes.Count(l => !l.MontantPropose.HasValue);

        internal void OnLigneModifiee()
        {
            foreach (var nom in new[]
                     {
                         nameof(RessourcesFonctionnement), nameof(DepensesFonctionnement), nameof(EcartFonctionnement),
                         nameof(RessourcesInvestissement), nameof(DepensesInvestissement), nameof(EcartInvestissement),
                         nameof(Ecart), nameof(EstEquilibre), nameof(FonctionnementEquilibre), nameof(InvestissementEquilibre)
                     })
                OnPropertyChanged(nom);
        }

        // ═══════════════════════════════════════════════════════════
        // ÉQUILIBRAGE
        // ═══════════════════════════════════════════════════════════

        private void Equilibrer()
        {
            if (Generation == null) return;

            var sections = PrevisionCalculator.Equilibrer(Generation);
            var utilisateur = SessionManager.CurrentUser?.Username ?? "Utilisateur inconnu";
            var date = DateTime.Now;

            Generation.ResumeEquilibrage = PrevisionCalculator.ResumerEquilibrage(sections, utilisateur, date);
            Generation.EquilibreePar = utilisateur;
            Generation.DateEquilibrage = date;
            RafraichirApresEquilibrage();

            var erreurs = sections.Where(s => s.Erreur != null).ToList();
            if (erreurs.Count == 0)
                NotificationService.ShowSuccess("Budget équilibré par section. Enregistrez ou appliquez pour conserver l'équilibrage.");
            else
                MessageBox.Show(Generation.ResumeEquilibrage, "Équilibrage incomplet", MessageBoxButton.OK, MessageBoxImage.Warning);
        }

        private void AnnulerEquilibrage()
        {
            if (Generation == null) return;

            foreach (var l in Generation.Lignes)
            {
                l.MontantAjuste = null;
                l.CoefficientEquilibrage = null;
            }
            Generation.ResumeEquilibrage = null;
            Generation.EquilibreePar = null;
            Generation.DateEquilibrage = null;
            RafraichirApresEquilibrage();
            NotificationService.ShowInfo("Équilibrage annulé : les montants proposés sont rétablis.");
        }

        private void RafraichirApresEquilibrage()
        {
            foreach (var l in _toutesLesLignes) l.RafraichirMontants();
            OnPropertyChanged(nameof(ResumeEquilibrage));
            OnPropertyChanged(nameof(AEquilibrage));
            OnLigneModifiee();
            CommandManager.InvalidateRequerySuggested();
        }

        // ═══════════════════════════════════════════════════════════
        // CHARGEMENTS
        // ═══════════════════════════════════════════════════════════

        private async Task ChargerExercicesAsync()
        {
            try
            {
                IsLoading = true;
                MessageChargement = "Chargement des exercices...";
                var exercices = await _service.GetExercicesCiblesAsync();

                ExercicesCibles.Clear();
                foreach (var e in exercices) ExercicesCibles.Add(e);

                // Par défaut : l'exercice le plus récent dont le budget est encore modifiable
                // (en pratique, l'exercice N que l'on prépare).
                SelectedExerciceCible = ExercicesCibles.FirstOrDefault();

                if (ExercicesCibles.Count == 0)
                    NotificationService.ShowInfo("Aucun exercice n'a de budget modifiable. Créez d'abord l'exercice à préparer.");
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors du chargement des exercices : {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task ChargerHistoriqueAsync(int? selectionnerId = null)
        {
            Generation = null;
            DefinirLignes(new List<PrevisionLigneViewModel>());
            Generations.Clear();

            if (SelectedExerciceCible == null) return;

            try
            {
                var generations = await _service.GetGenerationsAsync(SelectedExerciceCible.Id);
                _chargementHistorique = true;
                foreach (var g in generations) Generations.Add(g);
                SelectedGenerationHistorique = selectionnerId.HasValue ? Generations.FirstOrDefault(g => g.Id == selectionnerId) : null;
                _chargementHistorique = false;

                var poids = await _service.GetPoidsSuggeresAsync(SelectedExerciceCible.Id);
                PoidsN1 = poids[0];
                PoidsN2 = poids[1];
                PoidsN3 = poids[2];
                PoidsN4 = poids[3];
            }
            catch (Exception ex)
            {
                _chargementHistorique = false;
                NotificationService.ShowError($"Erreur lors du chargement de l'historique : {ex.Message}");
            }
        }

        private async Task OuvrirGenerationAsync(int id)
        {
            try
            {
                IsLoading = true;
                MessageChargement = "Ouverture de la génération...";
                var generation = await _service.GetGenerationAsync(id);
                if (generation == null)
                {
                    NotificationService.ShowWarning("Génération introuvable.");
                    return;
                }
                AfficherGeneration(generation);
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors de l'ouverture : {ex.Message}");
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void AfficherGeneration(PrevisionGeneration generation)
        {
            Generation = generation;
            DefinirLignes(generation.Lignes.Select(l => new PrevisionLigneViewModel(l, this)).ToList());
        }

        private void DefinirLignes(List<PrevisionLigneViewModel> lignes)
        {
            _toutesLesLignes = lignes;
            LigneJustifiee = null;
            AppliquerFiltre();
            OnLigneModifiee();
            OnPropertyChanged(nameof(NombreLignes));
            OnPropertyChanged(nameof(NombreAlertes));
            OnPropertyChanged(nameof(NombreSansProposition));
        }

        private void AppliquerFiltre()
        {
            var (nature, section) = SelectedOngletIndex switch
            {
                1 => (NatureType.Recette, SectionType.Investissement),
                2 => (NatureType.Depense, SectionType.Fonctionnement),
                3 => (NatureType.Depense, SectionType.Investissement),
                _ => (NatureType.Recette, SectionType.Fonctionnement)
            };

            var texte = Recherche?.Trim() ?? string.Empty;
            var selection = SelectedLigne;

            LignesAffichees.Clear();
            foreach (var l in _toutesLesLignes.Where(l =>
                         l.Nature == nature && l.Section == section
                         && (!AlertesSeulement || l.AAlertes)
                         && (texte.Length == 0
                             || l.Code.Contains(texte, StringComparison.OrdinalIgnoreCase)
                             || l.Intitule.Contains(texte, StringComparison.OrdinalIgnoreCase))))
            {
                LignesAffichees.Add(l);
            }

            SelectedLigne = selection != null && LignesAffichees.Contains(selection) ? selection : null;
        }

        // ═══════════════════════════════════════════════════════════
        // ACTIONS
        // ═══════════════════════════════════════════════════════════

        private async Task CalculerAsync()
        {
            if (SelectedExerciceCible == null) return;

            var poids = new[] { PoidsN1, PoidsN2, PoidsN3, PoidsN4 };
            if (poids.Any(p => p < 0) || poids.Sum() <= 0)
            {
                NotificationService.ShowWarning("Les poids doivent être positifs ou nuls, et au moins un doit être supérieur à 0.");
                return;
            }

            if (EstModifiable && Generation?.Id == 0 && _toutesLesLignes.Any(l => l.EstModifiee))
            {
                var confirmation = MessageBox.Show(
                    "Le calcul en cours contient des montants modifiés non enregistrés. Les remplacer par un nouveau calcul ?",
                    "Nouveau calcul", MessageBoxButton.YesNo, MessageBoxImage.Question);
                if (confirmation != MessageBoxResult.Yes) return;
            }

            try
            {
                IsLoading = true;
                MessageChargement = "Calcul des prévisions à partir des exercices précédents...";
                var generation = await _service.CalculerAsync(SelectedExerciceCible.Id, poids, DateReference);

                _chargementHistorique = true;
                SelectedGenerationHistorique = null;
                _chargementHistorique = false;

                AfficherGeneration(generation);
                NotificationService.ShowSuccess(
                    $"{generation.Lignes.Count} ligne(s) calculée(s). Vérifiez les propositions puis enregistrez ou appliquez.");
            }
            catch (Exception ex)
            {
                NotificationService.ShowError(ex.Message);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task EnregistrerAsync()
        {
            if (Generation == null) return;

            try
            {
                IsLoading = true;
                MessageChargement = "Enregistrement...";
                var (success, message, enregistree) = await _service.EnregistrerAsync(Generation);
                if (!success || enregistree == null)
                {
                    NotificationService.ShowError(message);
                    return;
                }

                await ChargerHistoriqueAsync(enregistree.Id);
                AfficherGeneration(enregistree);
                NotificationService.ShowSuccess(message);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private async Task AppliquerAsync()
        {
            if (Generation == null) return;

            var aReporter = _toutesLesLignes.Count(l => l.EstSelectionnee && l.MontantFinal.HasValue);
            var risques = _toutesLesLignes.Count(l => l.EstSelectionnee && l.MontantFinal.HasValue && l.ADejaUnMontant);
            var forces = _toutesLesLignes.Count(l => l.EstSelectionnee && l.ForcerRemplacement && l.ADejaUnMontant);

            var texte =
                $"Reporter {aReporter} montant(s) dans le budget {SelectedExerciceCible?.Libelle} ?\n\n" +
                $"• Les lignes vides du budget seront remplies.\n" +
                $"• {risques} ligne(s) ont déjà un montant : il ne sera remplacé que s'il provient d'une génération précédente non retouchée" +
                (forces > 0 ? $", ou pour les {forces} ligne(s) où « Remplacer » est coché." : ".") + "\n" +
                $"• Les prélèvements 110 / 662 et les lignes parentes seront recalculés automatiquement.\n\n" +
                $"Écart ressources − dépenses après application : fonctionnement {EcartFonctionnement:N2} GNF, " +
                $"investissement {EcartInvestissement:N2} GNF, total {Ecart:N2} GNF.\n" +
                (EstEquilibre
                    ? "Le budget sera équilibré par section.\n"
                    : "⚠ Le budget ne sera pas équilibré : il ne pourra pas être approuvé en l'état (utilisez « Équilibrer » ou ajustez ensuite la saisie).\n") +
                "Le budget reste modifiable ensuite depuis la saisie, jusqu'à sa validation.";

            if (MessageBox.Show(texte, "Appliquer au budget", MessageBoxButton.YesNo, MessageBoxImage.Question) != MessageBoxResult.Yes)
                return;

            try
            {
                IsLoading = true;
                MessageChargement = "Application au budget...";
                var (success, message, appliquee) = await _service.AppliquerAsync(Generation);
                if (!success || appliquee == null)
                {
                    NotificationService.ShowError(message);
                    return;
                }

                await ChargerHistoriqueAsync(appliquee.Id);
                AfficherGeneration(appliquee);
                MessageBox.Show(message, "Prévisions appliquées", MessageBoxButton.OK, MessageBoxImage.Information);
            }
            finally
            {
                IsLoading = false;
            }
        }

        private void Exporter()
        {
            if (Generation == null) return;

            try
            {
                var exercice = SelectedExerciceCible?.Libelle ?? $"Exercice {Generation.ExerciceCibleId}";
                var dialog = new Microsoft.Win32.SaveFileDialog
                {
                    FileName = $"Previsions_{exercice}_{DateTime.Now:yyyyMMdd_HHmm}".Replace(' ', '_'),
                    DefaultExt = ".xlsx",
                    Filter = "Fichiers Excel|*.xlsx"
                };

                if (dialog.ShowDialog() != true) return;

                new PrevisionExcelExporter().Exporter(Generation, exercice, dialog.FileName);
                NotificationService.ShowSuccess("Export Excel généré.");
            }
            catch (Exception ex)
            {
                NotificationService.ShowError($"Erreur lors de l'export : {ex.Message}");
            }
        }

        private void DefinirSelection(bool selection)
        {
            foreach (var l in LignesAffichees.Where(l => l.MontantFinal.HasValue))
                l.EstSelectionnee = selection;
        }
    }
}
