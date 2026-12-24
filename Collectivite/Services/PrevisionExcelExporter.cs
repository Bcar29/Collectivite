using ClosedXML.Excel;
using Collectivite.Models;
using System.Collections.Generic;
using System.Linq;

namespace Collectivite.Services
{
    /// <summary>
    /// Export Excel d'une génération de prévisions : une feuille de synthèse (une ligne par
    /// ligne budgétaire) et une feuille de justification (une ligne par exercice historique),
    /// permettant de refaire le calcul à la main.
    /// </summary>
    public class PrevisionExcelExporter
    {
        private static readonly XLColor Entete = XLColor.FromHtml("#1976D2");
        private static readonly XLColor EnteteClair = XLColor.FromHtml("#E3F2FD");
        private static readonly XLColor Alerte = XLColor.FromHtml("#FFF3E0");
        private const string FormatMontant = "#,##0.00";
        private const string FormatPourcent = "0.00%";

        public void Exporter(PrevisionGeneration generation, string exercice, string chemin)
        {
            using var classeur = new XLWorkbook();
            var lignes = generation.Lignes
                .OrderBy(l => l.Nature).ThenBy(l => l.Section).ThenBy(l => l.CodeNomenclature)
                .ToList();

            EcrireSynthese(classeur.Worksheets.Add("Prévisions"), generation, exercice, lignes);
            EcrireJustification(classeur.Worksheets.Add("Détail du calcul"), lignes);
            EcrireParametres(classeur.Worksheets.Add("Paramètres"), generation, exercice);

            classeur.SaveAs(chemin);
        }

        private static void EcrireSynthese(IXLWorksheet ws, PrevisionGeneration g, string exercice, List<PrevisionGenereeLigne> lignes)
        {
            ws.Cell(1, 1).Value = $"Prévisions générées — {exercice}";
            ws.Cell(1, 1).Style.Font.SetBold().Font.SetFontSize(14);
            ws.Cell(2, 1).Value = $"Générée le {g.DateCreation:dd/MM/yyyy HH:mm} par {g.CreePar} — statut : {g.StatutLibelle}" +
                                  (g.DateApplication.HasValue ? $" (appliquée le {g.DateApplication:dd/MM/yyyy HH:mm} par {g.AppliqueePar})" : string.Empty);

            var entetes = new[]
            {
                "Nature", "Section", "Code", "Intitulé",
                "V N-1", "V N-2", "V N-3", "V N-4",
                "Montant proposé", "Montant retenu", "Montant existant (cible)",
                "Statut", "Montant appliqué", "Alertes",
                "Montant ajusté (équilibrage)", "Coefficient d'équilibrage", "Verrouillée"
            };
            const int ligneEntete = 4;
            for (var c = 0; c < entetes.Length; c++)
                ws.Cell(ligneEntete, c + 1).Value = entetes[c];
            StyliserEntete(ws.Range(ligneEntete, 1, ligneEntete, entetes.Length));

            var r = ligneEntete + 1;
            foreach (var l in lignes)
            {
                ws.Cell(r, 1).Value = l.Nature == NatureType.Recette ? "Recette" : "Dépense";
                ws.Cell(r, 2).Value = l.Section.ToString();
                ws.Cell(r, 3).Value = l.CodeNomenclature;
                ws.Cell(r, 4).Value = l.IntituleNomenclature;
                for (var rang = 1; rang <= 4; rang++)
                {
                    var d = l.Details.FirstOrDefault(x => x.Rang == rang);
                    if (d != null && d.EstRetenu)
                        ws.Cell(r, 4 + rang).Value = d.ValeurIntermediaire;
                    else
                        ws.Cell(r, 4 + rang).Value = "—";
                }
                if (l.MontantPropose.HasValue) ws.Cell(r, 9).Value = l.MontantPropose.Value;
                if (l.MontantFinal.HasValue) ws.Cell(r, 10).Value = l.MontantFinal.Value;
                ws.Cell(r, 11).Value = l.MontantExistant;
                ws.Cell(r, 12).Value = LibelleStatut(l.Statut);
                if (l.MontantApplique.HasValue) ws.Cell(r, 13).Value = l.MontantApplique.Value;
                ws.Cell(r, 14).Value = l.Alertes ?? string.Empty;
                ws.Cell(r, 14).Style.Alignment.WrapText = true;
                if (l.AlertesFlags != AlertePrevision.Aucune)
                    ws.Cell(r, 14).Style.Fill.BackgroundColor = Alerte;
                if (l.MontantAjuste.HasValue) ws.Cell(r, 15).Value = l.MontantAjuste.Value;
                if (l.CoefficientEquilibrage.HasValue) ws.Cell(r, 16).Value = l.CoefficientEquilibrage.Value;
                ws.Cell(r, 17).Value = l.EstVerrouillee ? "Oui" : string.Empty;
                r++;
            }

            ws.Range(ligneEntete + 1, 5, r, 13).Style.NumberFormat.Format = FormatMontant;
            ws.Range(ligneEntete + 1, 15, r, 15).Style.NumberFormat.Format = FormatMontant;
            ws.Range(ligneEntete + 1, 16, r, 16).Style.NumberFormat.Format = "0.000000";
            ws.Columns(1, 13).AdjustToContents();
            ws.Columns(15, 17).AdjustToContents();
            ws.Column(4).Width = 50;
            ws.Column(14).Width = 80;
            ws.SheetView.FreezeRows(ligneEntete);
        }

        private static void EcrireJustification(IXLWorksheet ws, List<PrevisionGenereeLigne> lignes)
        {
            var entetes = new[]
            {
                "Code", "Intitulé", "Rang", "Exercice", "Retenu", "Motif d'écart",
                "Prévision définitive (P)", "Prévu initial", "Réalisé constaté", "Réalisé retenu (R)",
                "Méthode", "Coefficient d'estimation", "V = (P + R) / 2",
                "Poids nominal", "Poids normalisé", "Contribution", "Commentaire"
            };
            for (var c = 0; c < entetes.Length; c++)
                ws.Cell(1, c + 1).Value = entetes[c];
            StyliserEntete(ws.Range(1, 1, 1, entetes.Length));

            var r = 2;
            foreach (var l in lignes)
            {
                foreach (var d in l.Details.OrderBy(x => x.Rang))
                {
                    ws.Cell(r, 1).Value = l.CodeNomenclature;
                    ws.Cell(r, 2).Value = l.IntituleNomenclature;
                    ws.Cell(r, 3).Value = d.RangLibelle;
                    ws.Cell(r, 4).Value = d.LibelleExercice ?? d.Annee.ToString();
                    ws.Cell(r, 5).Value = d.EstRetenu ? "Oui" : "Non";
                    ws.Cell(r, 6).Value = d.EstExcluParUtilisateur ? "Exclu manuellement" : d.MotifIndisponibilite ?? string.Empty;
                    if (d.EstDisponible)
                    {
                        ws.Cell(r, 7).Value = d.MontantPrevision;
                        ws.Cell(r, 8).Value = d.MontantPrevuInitial;
                        ws.Cell(r, 9).Value = d.MontantRealiseConstate;
                        ws.Cell(r, 10).Value = d.MontantRealiseRetenu;
                        ws.Cell(r, 11).Value = d.MethodeLibelle;
                        if (d.CoefficientEstimation.HasValue) ws.Cell(r, 12).Value = d.CoefficientEstimation.Value;
                        ws.Cell(r, 13).Value = d.ValeurIntermediaire;
                    }
                    ws.Cell(r, 14).Value = d.PoidsNominal;
                    ws.Cell(r, 15).Value = d.PoidsNormalise;
                    ws.Cell(r, 16).Value = PrevisionCalculator.Arrondir(d.Contribution);
                    ws.Cell(r, 17).Value = d.Commentaire ?? string.Empty;
                    r++;
                }

                ws.Cell(r, 2).Value = "Prévision proposée";
                ws.Cell(r, 2).Style.Font.SetBold();
                if (l.MontantPropose.HasValue) ws.Cell(r, 16).Value = l.MontantPropose.Value;
                ws.Range(r, 1, r, entetes.Length).Style.Fill.BackgroundColor = EnteteClair;
                ws.Cell(r, 16).Style.Font.SetBold();
                r += 2;
            }

            ws.Range(2, 7, r, 10).Style.NumberFormat.Format = FormatMontant;
            ws.Range(2, 12, r, 12).Style.NumberFormat.Format = FormatPourcent;
            ws.Range(2, 13, r, 13).Style.NumberFormat.Format = FormatMontant;
            ws.Range(2, 15, r, 15).Style.NumberFormat.Format = FormatPourcent;
            ws.Range(2, 16, r, 16).Style.NumberFormat.Format = FormatMontant;
            ws.Columns(1, 16).AdjustToContents();
            ws.Column(2).Width = 45;
            ws.Column(17).Width = 90;
            ws.SheetView.FreezeRows(1);
        }

        private static void EcrireParametres(IXLWorksheet ws, PrevisionGeneration g, string exercice)
        {
            var r = 1;
            void Ecrire(string libelle, string valeur)
            {
                ws.Cell(r, 1).Value = libelle;
                ws.Cell(r, 1).Style.Font.SetBold();
                ws.Cell(r, 2).Value = valeur;
                ws.Cell(r, 2).Style.Alignment.WrapText = true;
                r++;
            }

            Ecrire("Exercice cible", exercice);
            Ecrire("Date de référence", g.DateReference.ToString("dd/MM/yyyy"));
            Ecrire("Poids nominaux N-1 / N-2 / N-3 / N-4", $"{g.PoidsN1} / {g.PoidsN2} / {g.PoidsN3} / {g.PoidsN4}");
            Ecrire("Formule", "V = (Prévision définitive + Réalisation) / 2 ; Prévision proposée = Σ(V × poids) / Σ(poids des exercices retenus)");
            Ecrire("Réalisation", "Recettes : montants encaissés ; Dépenses : montants payés");
            Ecrire("Exercices sources", g.ResumeExercices ?? string.Empty);
            Ecrire("Équilibrage", g.ResumeEquilibrage ?? "Aucun équilibrage automatique");
            Ecrire("Avertissements", g.Avertissements ?? "Aucun");
            ws.Column(1).Width = 38;
            ws.Column(2).Width = 110;
        }

        private static void StyliserEntete(IXLRange plage)
        {
            plage.Style.Font.SetBold().Font.SetFontColor(XLColor.White);
            plage.Style.Fill.BackgroundColor = Entete;
            plage.Style.Alignment.WrapText = true;
        }

        public static string LibelleStatut(StatutLignePrevision statut) => statut switch
        {
            StatutLignePrevision.Proposee => "Proposée",
            StatutLignePrevision.SansProposition => "Sans proposition (saisie manuelle)",
            StatutLignePrevision.Appliquee => "Appliquée",
            StatutLignePrevision.ConserveeSaisieManuelle => "Saisie manuelle conservée",
            StatutLignePrevision.NonRetenue => "Non retenue",
            _ => statut.ToString()
        };
    }
}
