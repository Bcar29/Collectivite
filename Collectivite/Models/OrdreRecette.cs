using System;
using System.Collections.Generic;
using System.ComponentModel.DataAnnotations;
using System.ComponentModel.DataAnnotations.Schema;
using System.Linq;
using System.Text;
using System.Threading.Tasks;
using static Collectivite.Models.Mandat;

namespace Collectivite.Models
{
    public class OrdreRecette
    {
        public enum EtatOdre { Non_Validé, Validé }
        public enum StatutOrdre { Non_Encaissé, Partiel, Enciassé }
        public enum OrigineOrdre { DroitConstate, DroitAuComptant }
        [Key]
        public int Id { get; set; }

        [Required(ErrorMessage = "Le numéro de l'ordre de recette est obligatoire")]
        [MaxLength(50, ErrorMessage = "Le numéro d'ordre ne doit pas dépasser 50 caractères")]
        public string NumeroOrdre { get; set; } = null!;

        // 🔹 Relation avec la ligne budgétaire
        [ForeignKey("BudgetLine")]
        [Required(ErrorMessage = "La ligne budgétaire est obligatoire")]
        public int BudgetLineId { get; set; }
        public BudgetLine BudgetLine { get; set; } = null!;

        // 🔹 Relation avec l'exercice
        [ForeignKey("Exercice")]
        [Required(ErrorMessage = "L'exercice est obligatoire")]
        public int ExerciceId { get; set; }
        public Exercice Exercice { get; set; } = null!;

        // 🔹 Relation avec la commune
        [ForeignKey("Commune")]
        [Required(ErrorMessage = "La commune est obligatoire")]
        public int CommuneId { get; set; }
        public Commune Commune { get; set; } = null!;

        // 🔹 Comptable
        
        [Required(ErrorMessage = "Le nom du comptable est obligatoire")]
        public string? Comptable { get; set; } = null!;

        // 🔹 Relation avec le tiers
        [ForeignKey("Tiers")]
        //[Required(ErrorMessage = "Le tiers est obligatoire")]
        public int? TiersId { get; set; }
        public Tiers? Tiers { get; set; } = null!;

        [Column(TypeName = "text")]
        public string? Motifs { get; set; }

        // 🔹 Montant de l’ordre
        [Required(ErrorMessage = "Le montant de l'ordre est obligatoire")]
        [Range(0, double.MaxValue, ErrorMessage = "Le montant doit être positif")]
        public decimal MontantOrdre { get; set; }

        // 🔹 Montant en lettres
        [Required(ErrorMessage = "Le montant en lettres est obligatoire")]
        [MaxLength(255, ErrorMessage = "Le montant en lettres ne doit pas dépasser 255 caractères")]
        public string MontantOrdreLettre { get; set; } = null!;

        // 🔹 Date d’émission
        [Required(ErrorMessage = "La date de l'ordre est obligatoire")]
        public DateTime DateOrdre { get; set; } = DateTime.Now;
        public StatutOrdre Status { get; set; } = StatutOrdre.Non_Encaissé;
        public EtatOdre Etat { get; set; } = EtatOdre.Non_Validé;

        // 🔹 Origine de l'ordre (droit constaté saisi manuellement, ou droit au comptant généré
        // automatiquement depuis un encaissement immédiat) — les deux partagent le même registre
        // séquentiel de numéros (OR-{année}-{séquence}), seule l'origine les distingue.
        public OrigineOrdre Origine { get; set; } = OrigineOrdre.DroitConstate;

        public ICollection<EcritureComptable>? EcritureComptables { get; set; } = new List<EcritureComptable>();
        public ICollection<Mouvement>? Mouvements { get; set; } = new List<Mouvement>();

        public override string ToString()
        {
            return $"OrdreRecette(Id={Id}, NumeroOrdre={NumeroOrdre}, MontantOrdre={MontantOrdre}, DateOrdre={DateOrdre.ToShortDateString()})";
        }

        // Methode qui recupere le status du mandat

        public string OrdreStatut
        {
            get
            {
                return Status switch
                {
                    StatutOrdre.Non_Encaissé => "Non Encaissé",
                    StatutOrdre.Partiel => "Partiel",
                    StatutOrdre.Enciassé => "Encaissé",
                    _ => ""
                };
            }
        }
        // Methode qui recupere l Etat de l'ordre

        public string OrdreEtat
        {
            get
            {
                return Etat switch
                {
                    EtatOdre.Non_Validé => "Non Validé",
                    EtatOdre.Validé => "Validé",

                    _ => ""
                };
            }
        }

        // Methode qui recupere l'origine de l'ordre sous forme lisible

        public string OrdreOrigine
        {
            get
            {
                return Origine switch
                {
                    OrigineOrdre.DroitConstate => "Droit constaté",
                    OrigineOrdre.DroitAuComptant => "Droit au comptant",
                    _ => ""
                };
            }
        }
    }

}
