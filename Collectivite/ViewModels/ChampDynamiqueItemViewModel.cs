using Collectivite.Models;
using Collectivite.Utils;
using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Collectivite.ViewModels
{
    /// <summary>
    /// Représente un champ dynamique et sa valeur courante pour un enregistrement, prêt à être
    /// bindé dans le formulaire (voir Views/Controls/DynamicFieldsControl). Une seule des
    /// propriétés Valeur* est pertinente selon Definition.TypeDonnee.
    /// </summary>
    public class ChampDynamiqueItemViewModel : ViewModelBase
    {
        private string? _valeurTexte;
        private decimal? _valeurNombre;
        private DateTime? _valeurDate;
        private bool _valeurBooleenne;

        public ChampDynamiqueItemViewModel(ChampDynamiqueDefinition definition, object? valeurActuelle)
        {
            Definition = definition;

            switch (definition.TypeDonnee)
            {
                case TypeChampDynamique.Nombre:
                    _valeurNombre = valeurActuelle as decimal?;
                    break;
                case TypeChampDynamique.Date:
                    _valeurDate = valeurActuelle as DateTime?;
                    break;
                case TypeChampDynamique.Booleen:
                    _valeurBooleenne = valeurActuelle as bool? ?? false;
                    break;
                default:
                    _valeurTexte = (valeurActuelle as string) ?? definition.ValeurParDefaut;
                    break;
            }
        }

        public ChampDynamiqueDefinition Definition { get; }

        public string Libelle => Definition.Obligatoire ? $"{Definition.Libelle} *" : Definition.Libelle;

        public TypeChampDynamique TypeDonnee => Definition.TypeDonnee;

        /// <summary>Options possibles pour TypeDonnee = Liste, décodées depuis Definition.OptionsJson.</summary>
        public List<string> Options
        {
            get
            {
                if (string.IsNullOrWhiteSpace(Definition.OptionsJson))
                    return new List<string>();

                try
                {
                    return JsonSerializer.Deserialize<List<string>>(Definition.OptionsJson!) ?? new List<string>();
                }
                catch (JsonException)
                {
                    return new List<string>();
                }
            }
        }

        public string? ValeurTexte
        {
            get => _valeurTexte;
            set => SetProperty(ref _valeurTexte, value);
        }

        public decimal? ValeurNombre
        {
            get => _valeurNombre;
            set => SetProperty(ref _valeurNombre, value);
        }

        public DateTime? ValeurDate
        {
            get => _valeurDate;
            set => SetProperty(ref _valeurDate, value);
        }

        public bool ValeurBooleenne
        {
            get => _valeurBooleenne;
            set => SetProperty(ref _valeurBooleenne, value);
        }

        /// <summary>Valeur telle qu'elle doit être transmise à ChampDynamiqueService.EnregistrerValeursAsync.</summary>
        public object? ValeurBrute => TypeDonnee switch
        {
            TypeChampDynamique.Nombre => ValeurNombre,
            TypeChampDynamique.Date => ValeurDate,
            TypeChampDynamique.Booleen => ValeurBooleenne,
            _ => ValeurTexte
        };
    }
}
