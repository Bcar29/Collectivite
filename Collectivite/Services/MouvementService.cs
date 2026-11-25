
using Collectivite.Models;
using Collectivite.Utils;
using Microsoft.EntityFrameworkCore;
using System;
using System.Collections.Generic;
using System.Diagnostics;
using System.IO;
using System.Linq;
using System.Threading;
using System.Threading.Tasks;

namespace Collectivite.Services
{
    /// <summary>
    /// Service pour la gestion des mouvements (paiements de mandats et encaissements d'ordres de recette)
    /// </summary>
    public class MouvementService : IMouvementService
    {
        private readonly AppDbContext _context;
        private readonly EcritureComptableMouvementHelper _ecritureHelper;
        private readonly string _logPath = Path.Combine(Path.GetTempPath(), "collectivite_mouvement.log");

        public MouvementService(AppDbContext context)
        {
            _context = context;
            _ecritureHelper = new EcritureComptableMouvementHelper(context);
        }

        #region MANDATS

        /// <summary>
        /// Récupère les mandats non totalement payés
        /// </summary>
        public async Task<List<MandatPaiementDTO>> GetMandatsNonPayesAsync()
        {
            var exerciceService = ExerciceService.Instance;

            if (exerciceService.CurrentExercice == null)
            {
                return new List<MandatPaiementDTO>();
            }
            var mandats = await _context.Mandats
                .Where(m => m.Etat == Mandat.EtatMandat.Validé && exerciceService.CurrentExercice.Id == m.Engagement.ExerciceId)
                .Include(m => m.Engagement)
                    .ThenInclude(e => e.Tiers)
                .Include(m => m.Engagement)
                    .ThenInclude(e => e.Facture)
                .Include(m => m.Engagement)
                    .ThenInclude(e => e.BonCommande)
                .OrderByDescending(m => m.DateEmission)
                .ToListAsync();

            // Une seule requête groupée pour tous les mandats (au lieu d'un aller-retour par
            // mandat) : sensible dès que la base n'est plus en local.
            var montantsPayes = await _context.Mouvements
                .Where(mv => mv.idMandat != null && mandats.Select(m => m.Id).Contains(mv.idMandat.Value))
                .GroupBy(mv => mv.idMandat!.Value)
                .Select(g => new { Id = g.Key, Total = g.Sum(x => x.Montant) })
                .ToDictionaryAsync(x => x.Id, x => x.Total);

            var result = new List<MandatPaiementDTO>();

            foreach (var mandat in mandats)
            {
                var montantPaye = montantsPayes.TryGetValue(mandat.Id, out var v) ? v : 0m;

                var dto = new MandatPaiementDTO
                {
                    Id = mandat.Id,
                    NumeroMandat = mandat.NumeroMandat,
                    Bordereau = mandat.Bordereau,
                    DateEmission = mandat.DateEmission,
                    Objet = mandat.Objet,
                    Motif = mandat.Objet,
                    EngagementId = mandat.EngagementId,
                    FactureId = mandat.Engagement?.FactureId,
                    BonCommandeId = mandat.Engagement?.BonCommandeId,
                    Beneficiaire = mandat.Engagement?.Tiers?.Nom
                        ?? mandat.Engagement?.Tiers?.RaisonSociale
                        ?? "Tiers non défini",
                    MontantBrut = mandat.MontantBrut,
                    MontantNet = mandat.MontantNet,
                    MontantPaye = montantPaye,
                    Etat = mandat.Etat,
               
                };

                // Ne garder que les mandats non totalement payés
                if (!dto.EstTotalementPaye)
                {
                    result.Add(dto);
                }
            }

            return result;
        }

        /// <summary>
        /// Récupère un mandat avec son état de paiement
        /// </summary>
        public async Task<MandatPaiementDTO?> GetMandatPaiementAsync(int mandatId)
        {
            var mandat = await _context.Mandats
                .Include(m => m.Engagement)
                    .ThenInclude(e => e.Tiers)
                .Include(m => m.Engagement)
                    .ThenInclude(e => e.Facture)
                .Include(m => m.Engagement)
                    .ThenInclude(e => e.BonCommande)
                .FirstOrDefaultAsync(m => m.Id == mandatId);

            if (mandat == null) return null;

            var montantPaye = await _context.Mouvements
                .Where(mv => mv.idMandat == mandatId)
                .SumAsync(mv => mv.Montant);

            return new MandatPaiementDTO
            {
                Id = mandat.Id,
                NumeroMandat = mandat.NumeroMandat,
                Bordereau = mandat.Bordereau,
                DateEmission = mandat.DateEmission,
                Objet = mandat.Objet,
                Motif = mandat.Objet,
                EngagementId = mandat.EngagementId,
                FactureId = mandat.Engagement?.FactureId,
                BonCommandeId = mandat.Engagement?.BonCommandeId,
                Beneficiaire = mandat.Engagement?.Tiers?.Nom
                    ?? mandat.Engagement?.Tiers?.RaisonSociale
                    ?? "Tiers non défini",
                MontantBrut = mandat.MontantBrut,
                MontantNet = mandat.MontantNet,
                MontantPaye = montantPaye,
                Etat = mandat.Etat
            };
        }
        /// <summary>
        /// Récupère le dernier mouvement associé à un mandat (le plus récent)
        /// </summary>
        public async Task<Mouvement?> GetMouvementByMandatIdAsync(int mandatId)
        {
            return await _context.Mouvements
                .Include(m => m.CompteComptable)
                .Where(m => m.idMandat == mandatId)
                .OrderByDescending(m => m.Date)
                .FirstOrDefaultAsync();
        }

        /// <summary>
        /// Récupère tous les mouvements associés à un ordre de recette
        /// </summary>
        public async Task<List<Mouvement>> GetMouvementsByOrdreRecetteIdAsync(int ordreRecetteId)
        {
            return await _context.Mouvements
                .Include(m => m.CompteComptable)
                .Where(m => m.idOrdreRecette == ordreRecetteId)
                .OrderByDescending(m => m.Date)
                .ToListAsync();
        }

        /// <summary>
        /// Récupère tous les mouvements associés à un mandat
        /// </summary>
        public async Task<List<Mouvement>> GetMouvementsByMandatIdAsync(int mandatId)
        {
            return await _context.Mouvements
                .Include(m => m.CompteComptable)
                .Where(m => m.idMandat == mandatId)
                .OrderByDescending(m => m.Date)
                .ToListAsync();
        }
        /// <summary>
        /// Récupère l'historique des paiements d'un mandat
        /// </summary>
        public async Task<List<MouvementHistoriqueDTO>> GetHistoriquePaiementsMandatAsync(int mandatId)
        {
            var mouvements = await _context.Mouvements
                .Include(m => m.CompteComptable)
                .Where(m => m.idMandat == mandatId)
                .OrderByDescending(m => m.Date)
                .ToListAsync();

            return mouvements.Select(m => new MouvementHistoriqueDTO
            {
                Id = m.id,
                Date = m.Date,
                Montant = m.Montant,
                ModeReglement = DeterminerModeReglement(m),
                Reference = m.RefVirement ?? m.RefChèque ?? "-",
                CompteComptable = m.CompteComptable?.NumeroCompte + " - " + m.CompteComptable?.IntituleCompte
            }).ToList();
        }

        /// <summary>
        /// Effectue un paiement sur un mandat
        /// </summary>
        public async Task<(bool Success, string Message, Mouvement? Mouvement)>PayerMandatAsync(MouvementCreationDTO dto)
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                await using var transaction = await _context.Database.BeginTransactionAsync();

                try
                {
                   
                    // 1. Vérifier que le mandat existe
                    if (!dto.IdMandat.HasValue)
                        return ((bool Success, string Message, Mouvement? Mouvement))
                            (false, "L'identifiant du mandat est requis.", null);

                    var mandat = await _context.Mandats
                        .Include(m => m.Engagement)
                        .FirstOrDefaultAsync(m => m.Id == dto.IdMandat.Value);

                    if (mandat == null)
                        return (false, "Le mandat spécifié n'existe pas.", null);

                    // Verrou pessimiste sur la ligne Mandat : sérialise les paiements concurrents
                    // sur le même mandat (deux postes) pour empêcher que deux paiements lisent le
                    // même "montant déjà payé" et fassent tous deux passer le total au-delà de
                    // MontantNet (surpaiement).
                    await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM Mandats WHERE Id = {dto.IdMandat.Value} FOR UPDATE");

                    // 2. Vérifier le montant restant
                    var montantDejaPaye = await _context.Mouvements
                        .Where(mv => mv.idMandat == dto.IdMandat.Value)
                        .SumAsync(mv => mv.Montant);

                    var montantRestant = mandat.MontantNet - montantDejaPaye;

                    if (dto.Montant <= 0)
                        return (false, "Le montant doit être supérieur à zéro.", null);

                    if (dto.Montant > montantRestant)
                        return (false,
                            $"Le montant saisi ({dto.Montant:N0} GNF) dépasse le montant restant ({montantRestant:N0} GNF).",
                            null);

                    // 3. Compte trésorerie
                    var compteTresorerie =
                        await _ecritureHelper.GetCompteTresorerieAsync(dto.ModeReglement);


                    var exercice = ExerciceService.Instance.CurrentExercice;
                    if (exercice == null)
                    {
                        throw new InvalidOperationException(
                            "Aucun exercice actif n’est sélectionné. Impossible de créer le mouvement."
                        );
                    }

                    var mouvement = new Mouvement
                    {
                        Date = dto.Date,
                        Montant = dto.Montant,
                        idCompteComptable = compteTresorerie.Id,
                        idMandat = dto.IdMandat!.Value,
                        RefVirement = dto.ModeReglement == ModeReglement.Virement ? dto.RefVirement : null,
                        NumBanqueBenef = dto.ModeReglement == ModeReglement.Virement ? dto.NumBanqueBenef : null,
                        RefChèque = dto.ModeReglement == ModeReglement.Cheque ? dto.RefCheque : null,
                        FichierJoint = dto.FichierJoint,
                        FileName = dto.FileName,
                        idExercice = exercice.Id
                    };


                    _context.Mouvements.Add(mouvement);
                    //await _context.SaveChangesAsync();

                    // 5. Écriture comptable
                    var ecriture =
                        await _ecritureHelper.GenererEcriturePaiementMandatAsync(
                            mouvement, mandat, dto.ModeReglement);

                    _context.EcritureComptables.Add(ecriture);
                    await _context.SaveChangesAsync();

                    await AuditService.Instance.LogAsync(
                    $"Paiement Mandat {mandat.NumeroMandat}",
                    $"mandat payé | ID: {mandat.Id} | Numero : {mandat.NumeroMandat} | Montant: {mandat.MontantNet:N0}",
                    SessionManager.CurrentUser?.Username ?? "Utilisateur Inconnu");
                    // 6. Commit
                    await transaction.CommitAsync();

                    // Notification in-app si le mandat est désormais intégralement payé. Ne doit
                    // jamais faire échouer l'enregistrement du paiement (déjà commité).
                    if (montantDejaPaye + dto.Montant >= mandat.MontantNet)
                    {
                        try
                        {
                            await new NotificationCenterService().CreerDepuisTemplateAsync(
                                "Mandat.Paye",
                                EntityTypes.Mandat,
                                mandat.Id,
                                new Dictionary<string, string>
                                {
                                    ["NumeroMandat"] = mandat.NumeroMandat,
                                    ["MontantNet"] = mandat.MontantNet.ToString("N2")
                                });
                        }
                        catch (Exception exNotif)
                        {
                            Debug.WriteLine($"Notification Mandat.Paye ignorée : {exNotif.Message}");
                        }
                    }

                    return (
                        true,
                        $"Paiement de {dto.Montant:N0} GNF enregistré avec succès sur le mandat {mandat.NumeroMandat}.",
                        mouvement
                    );
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    return (false, $"Erreur lors du paiement : {ex.Message}", null);
                }
            });
        }

        #endregion

        #region ORDRES DE RECETTE

        /// <summary>
        /// Récupère les ordres de recette non totalement encaissés
        /// </summary>
        public async Task<List<OrdreRecetteEncaissementDTO>> GetOrdresRecetteNonEncaissesAsync()
        {
            Log("MouvementService.GetOrdresRecetteNonEncaissesAsync - start");
            var exerciceService = ExerciceService.Instance;

            if (exerciceService.CurrentExercice == null)
            {
                Log("MouvementService.GetOrdresRecetteNonEncaissesAsync - no exercice");
                return new List<OrdreRecetteEncaissementDTO>();
            }
            Log("MouvementService.GetOrdresRecetteNonEncaissesAsync - query start");
            _context.Database.SetCommandTimeout(10);
            using var cts = new CancellationTokenSource(TimeSpan.FromSeconds(10));
            var queryTask = _context.OrdreRecettes
                .Where(o => o.Etat == OrdreRecette.EtatOdre.Validé && o.ExerciceId == exerciceService.CurrentExercice.Id)
                .Include(o => o.Tiers)
                .AsNoTracking()
                .OrderByDescending(o => o.DateOrdre)
                .ToListAsync(cts.Token);

            if (await Task.WhenAny(queryTask, Task.Delay(TimeSpan.FromSeconds(10), cts.Token)) != queryTask)
            {
                Log("MouvementService.GetOrdresRecetteNonEncaissesAsync - query timeout");
                throw new TimeoutException("Timeout lors du chargement des ordres de recette.");
            }

            var ordres = await queryTask;
            Log($"MouvementService.GetOrdresRecetteNonEncaissesAsync - query done ({ordres.Count})");

            // Une seule requête groupée pour tous les ordres (au lieu d'un aller-retour par
            // ordre) : sensible dès que la base n'est plus en local.
            var montantsEncaisses = await _context.Mouvements
                .Where(mv => mv.idOrdreRecette != null && ordres.Select(o => o.Id).Contains(mv.idOrdreRecette.Value))
                .GroupBy(mv => mv.idOrdreRecette!.Value)
                .Select(g => new { Id = g.Key, Total = g.Sum(x => x.Montant) })
                .ToDictionaryAsync(x => x.Id, x => x.Total);

            var result = new List<OrdreRecetteEncaissementDTO>();

            foreach (var ordre in ordres)
            {
                var montantEncaisse = montantsEncaisses.TryGetValue(ordre.Id, out var v) ? v : 0m;

                var dto = new OrdreRecetteEncaissementDTO
                {
                    Id = ordre.Id,
                    NumeroOrdre = ordre.NumeroOrdre,
                    DateOrdre = ordre.DateOrdre,
                    Motifs = ordre.Motifs,
                    Debiteur = ordre.Tiers?.NomComplet ?? "Non spécifié",
                    MontantOrdre = ordre.MontantOrdre,
                    MontantEncaisse = montantEncaisse,
                    Etat = ordre.Etat
                };

                // Ne garder que les ordres non totalement encaissés
                if (!dto.EstTotalementEncaisse)
                {
                    result.Add(dto);
                }
            }

            Log($"MouvementService.GetOrdresRecetteNonEncaissesAsync - done ({result.Count})");
            return result;
        }

        private void Log(string message)
        {
            var line = $"{DateTime.Now:yyyy-MM-dd HH:mm:ss.fff} | {message}";
            Debug.WriteLine(line);
            try
            {
                File.AppendAllText(_logPath, line + Environment.NewLine);
            }
            catch
            {
                // ignorer les erreurs d'écriture de log
            }
        }

        /// <summary>
        /// Récupère un ordre de recette avec son état d'encaissement
        /// </summary>
        public async Task<OrdreRecetteEncaissementDTO?> GetOrdreRecetteEncaissementAsync(int ordreRecetteId)
        {
            var ordre = await _context.OrdreRecettes
                .Include(o => o.Tiers)
                .FirstOrDefaultAsync(o => o.Id == ordreRecetteId);

            if (ordre == null) return null;

            var montantEncaisse = await _context.Mouvements
                .Where(mv => mv.idOrdreRecette == ordreRecetteId)
                .SumAsync(mv => mv.Montant);

            return new OrdreRecetteEncaissementDTO
            {
                Id = ordre.Id,
                NumeroOrdre = ordre.NumeroOrdre,
                DateOrdre = ordre.DateOrdre,
                Motifs = ordre.Motifs,
                Debiteur = ordre.Tiers?.NomComplet ?? "Non spécifié",
                MontantOrdre = ordre.MontantOrdre,
                MontantEncaisse = montantEncaisse,
                Etat = ordre.Etat
            };
        }

        /// <summary>
        /// Récupère l'historique des encaissements d'un ordre de recette
        /// </summary>
        public async Task<List<MouvementHistoriqueDTO>> GetHistoriqueEncaissementsOrdreRecetteAsync(int ordreRecetteId)
        {
            var mouvements = await _context.Mouvements
                .Include(m => m.CompteComptable)
                .Where(m => m.idOrdreRecette == ordreRecetteId)
                .OrderByDescending(m => m.Date)
                .ToListAsync();

            return mouvements.Select(m => new MouvementHistoriqueDTO
            {
                Id = m.id,
                Date = m.Date,
                Montant = m.Montant,
                ModeReglement = DeterminerModeReglement(m),
                Reference = m.RefVirement ?? m.RefChèque ?? "-",
                CompteComptable = m.CompteComptable?.NumeroCompte + " - " + m.CompteComptable?.IntituleCompte
            }).ToList();
        }

        /// <summary>
        /// Effectue un encaissement sur un ordre de recette
        /// </summary>
        public async Task<(bool Success, string Message, Mouvement? Mouvement)>
    EncaisserOrdreRecetteAsync(MouvementCreationDTO dto)
        {
            var strategy = _context.Database.CreateExecutionStrategy();

            return await strategy.ExecuteAsync(async () =>
            {
                (bool Success, string Message, Mouvement? Mouvement) result;

                await using var transaction =
                    await _context.Database.BeginTransactionAsync();

                try
                {
                    // 1. Vérifier l'ordre de recette
                    if (!dto.IdOrdreRecette.HasValue)
                    {
                        result = (false, "L'identifiant de l'ordre de recette est requis.", null);
                        return result;
                    }

                    var ordreRecette = await _context.OrdreRecettes
                        .Include(o => o.Tiers)
                        .FirstOrDefaultAsync(o => o.Id == dto.IdOrdreRecette.Value);

                    if (ordreRecette == null)
                    {
                        result = (false, "L'ordre de recette spécifié n'existe pas.", null);
                        return result;
                    }

                    // Verrou pessimiste sur la ligne OrdreRecette : même logique que pour le
                    // paiement de mandat, pour empêcher un surencaissement lors de deux
                    // encaissements concurrents sur le même ordre.
                    await _context.Database.ExecuteSqlInterpolatedAsync($"SELECT Id FROM OrdreRecettes WHERE Id = {dto.IdOrdreRecette.Value} FOR UPDATE");

                    // 2. Montant restant
                    var montantDejaEncaisse = await _context.Mouvements
                        .Where(mv => mv.idOrdreRecette == dto.IdOrdreRecette.Value)
                        .SumAsync(mv => mv.Montant);

                    var montantRestant = ordreRecette.MontantOrdre - montantDejaEncaisse;

                    if (dto.Montant <= 0)
                    {
                        result = (false, "Le montant doit être supérieur à zéro.", null);
                        return result;
                    }

                    if (dto.Montant > montantRestant)
                    {
                        result = (
                            false,
                            $"Le montant saisi ({dto.Montant:N0} GNF) dépasse le montant restant à encaisser ({montantRestant:N0} GNF).",
                            null
                        );
                        return result;
                    }

                    // 3. Compte trésorerie
                    var compteTresorerie =
                        await _ecritureHelper.GetCompteTresorerieAsync(dto.ModeReglement);
                    var exercice = ExerciceService.Instance.CurrentExercice;
                    if (exercice == null)
                    {
                        throw new InvalidOperationException(
                            "Aucun exercice actif n’est sélectionné. Impossible de créer le mouvement."
                        );
                    }
                    // 4. Mouvement
                    var mouvement = new Mouvement
                    {
                        Date = dto.Date,
                        Montant = dto.Montant,
                        idCompteComptable = compteTresorerie.Id,
                        idOrdreRecette = dto.IdOrdreRecette.Value,
                        RefVirement = dto.ModeReglement == ModeReglement.Virement ? dto.RefVirement : null,
                        NumBanqueBenef = dto.ModeReglement == ModeReglement.Virement ? dto.NumBanqueBenef : null,
                        RefChèque = dto.ModeReglement == ModeReglement.Cheque ? dto.RefCheque : null,
                        FichierJoint = dto.FichierJoint,
                        FileName = dto.FileName,
                        idExercice = exercice.Id
                    };

                    _context.Mouvements.Add(mouvement);

                    // 5. Écriture comptable
                    var ecriture =
                        await _ecritureHelper.GenererEcritureEncaissementOrdreRecetteAsync(
                            mouvement, ordreRecette, dto.ModeReglement);

                    _context.EcritureComptables.Add(ecriture);

                    await _context.SaveChangesAsync();

                    await AuditService.Instance.LogAsync(
                    $"Encaissement Ordre Recette {ordreRecette.NumeroOrdre}",
                    $"mandat payé | ID: {ordreRecette.Id} | Numero : {ordreRecette.NumeroOrdre} | Montant: {ordreRecette.MontantOrdre:N0}",
                    SessionManager.CurrentUser?.Username ?? "Utilisateur Inconnu");
                    await transaction.CommitAsync();

                    result = (
                        true,
                        $"Encaissement de {dto.Montant:N0} GNF enregistré avec succès sur l'ordre de recette {ordreRecette.NumeroOrdre}.",
                        mouvement
                    );

                    return result;
                }
                catch (Exception ex)
                {
                    await transaction.RollbackAsync();
                    result = (false, $"Erreur lors de l'encaissement : {ex.Message}", null);
                    return result;
                }
            });
        }

        #endregion

        #region UTILITAIRES

        /// <summary>
        /// Récupère un mouvement par son ID
        /// </summary>
        public async Task<Mouvement?> GetMouvementByIdAsync(int id)
        {
            return await _context.Mouvements
                .Include(m => m.CompteComptable)
                .Include(m => m.Mandat)
                .Include(m => m.OrdreRecette)
                .FirstOrDefaultAsync(m => m.id == id);
        }

        /// <summary>
        /// Supprime un mouvement (avec annulation de l'écriture comptable associée)
        /// </summary>
        public async Task<(bool Success, string Message)> SupprimerMouvementAsync(int mouvementId)
        {
            // Transaction exécutée dans la stratégie de réessai (EnableRetryOnFailure) : EF refuse
            // sinon toute transaction ouverte manuellement.
            var strategy = _context.Database.CreateExecutionStrategy();
            return await strategy.ExecuteAsync<(bool Success, string Message)>(async () =>
            {
            using var transaction = await _context.Database.BeginTransactionAsync();

            try
            {
                var mouvement = await _context.Mouvements
                    .FirstOrDefaultAsync(m => m.id == mouvementId);

                if (mouvement == null)
                {
                    return (false, "Le mouvement spécifié n'existe pas.");
                }

                // Supprimer le mouvement
                _context.Mouvements.Remove(mouvement);
                await _context.SaveChangesAsync();

                await transaction.CommitAsync();

                return (true, "Mouvement supprimé avec succès.");
            }
            catch (Exception ex)
            {
                await transaction.RollbackAsync();
                return (false, $"Erreur lors de la suppression : {ex.Message}");
            }
            });
        }

        /// <summary>
        /// Récupère les comptes de trésorerie (53 et 55)
        /// </summary>
        public async Task<List<CompteComptable>> GetComptesTresorerieAsync()
        {
            return await _context.CompteComptables
                .Where(c => c.NumeroCompte.StartsWith("53") || c.NumeroCompte.StartsWith("55"))
                .OrderBy(c => c.NumeroCompte)
                .ToListAsync();
        }

        /// <summary>
        /// Récupère le solde actuel d'un compte par son numéro (toutes les écritures)
        /// Le solde est calculé comme : Total Débit - Total Crédit
        /// Positif = Débiteur, Négatif = Créditeur
        /// </summary>
        /// <param name="numeroCompte">Le numéro du compte (ex: "55" pour Caisse, "53" pour Banque)</param>
        /// <returns>Le solde du compte (positif = débiteur, négatif = créditeur)</returns>
        public async Task<decimal> GetSoldeCompteParNumeroAsync(string numeroCompte)
        {
            // Trouver le compte principal qui commence par le numéro
            var compte = await _context.CompteComptables
                .Where(c => c.NumeroCompte.StartsWith(numeroCompte))
                .OrderBy(c => c.NumeroCompte.Length)  // Prendre le compte principal d'abord
                .ThenBy(c => c.NumeroCompte)
                .FirstOrDefaultAsync();

            if (compte == null)
            {
                throw new InvalidOperationException(
                    $"Le compte de trésorerie {numeroCompte} n'existe pas dans le plan comptable.");
            }

            // Récupérer toutes les écritures comptables où ce compte est impliqué (toutes les écritures, pas seulement l'exercice en cours)
            var ecritures = await _context.EcritureComptables
                .Where(e => e.CompteDebitId == compte.Id || e.CompteCreditId == compte.Id)
                .ToListAsync();

            // Calculer le solde : Total Débit - Total Crédit
            decimal totalDebit = ecritures
                .Where(e => e.CompteDebitId == compte.Id)
                .Sum(e => e.Montant);

            decimal totalCredit = ecritures
                .Where(e => e.CompteCreditId == compte.Id)
                .Sum(e => e.Montant);

            decimal solde = totalDebit - totalCredit;

            return solde;
        }

        /// <summary>
        /// Détermine le mode de règlement à partir d'un mouvement
        /// </summary>
        private string DeterminerModeReglement(Mouvement mouvement)
        {
            if (!string.IsNullOrEmpty(mouvement.RefVirement))
                return "Virement";
            if (!string.IsNullOrEmpty(mouvement.RefChèque))
                return "Chèque";
            return "Espèces";
        }

        #endregion
    }
}