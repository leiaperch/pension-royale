using System;
using System.Collections.Generic;
using PensionRoyale.Dogs;
using UnityEngine;

namespace PensionRoyale.Stays
{
    public enum StayTaskType
    {
        Bath,
        Feed,
        Play,
        Groom,
        Social,
        Walk
    }

    /// <summary>
    /// Une ligne de la liste « à faire pendant le séjour ». Ticket J1-08 / J1-15.
    ///
    /// C'est la demande première de Lou : chaque chien arrive avec des choses à faire, et
    /// quand elles sont faites il repart. La liste vient du background, pas du hasard.
    /// </summary>
    [Serializable]
    public class StayTask
    {
        [SerializeField] private StayTaskType type;
        [SerializeField] private int targetCount = 1;
        [SerializeField] private int doneCount;

        [SerializeField, Tooltip("Formulation affichée. Écrite à la génération pour que " +
                                 "la fiche n'ait rien à recomposer.")]
        private string label;

        public StayTask() { }

        public StayTask(StayTaskType type, int targetCount, string label)
        {
            this.type = type;
            this.targetCount = Mathf.Max(1, targetCount);
            this.label = label;
        }

        public StayTaskType Type => type;
        public int TargetCount => targetCount;
        public int DoneCount => doneCount;
        public string Label => label;
        public bool IsDone => doneCount >= targetCount;

        /// <summary>Enregistre une occurrence. Renvoie true si la tâche vient d'être finie.</summary>
        public bool Advance()
        {
            if (IsDone)
            {
                return false;
            }

            doneCount++;
            return IsDone;
        }
    }

    /// <summary>
    /// Fabrique la liste de tâches d'un séjour. Ticket J1-08.
    ///
    /// Deux sources : la durée du séjour, qui donne les soins de base, et le background,
    /// qui ajoute ce que ce chien-là réclame en particulier. C'est ce second bloc qui
    /// fait qu'on lit les fiches (GDD §3.2).
    /// </summary>
    public static class StayTaskGenerator
    {
        /// <summary>
        /// **Toutes** les tâches montent avec la durée du séjour, et elles se répètent,
        /// comme dans Dog Hotel. Ce n'est pas une liste de courses à cocher une fois :
        /// on nourrit, on brosse, on sort, encore et encore.
        ///
        /// C'est aussi ce qui rend le paiement juste. Le tarif vaut « jours × satisfaction »,
        /// et un chien repart dès ses tâches finies : si le travail ne montait pas avec la
        /// durée, accepter un séjour de cinq jours rapporterait cinq fois plus pour le même
        /// effort. Voir [D-009](../../../docs/DECISIONS.md).
        /// </summary>
        /// <param name="individualTemperament">Tempérament propre du chien. Omis dans les
        /// appels existants et par les tests : on retombe alors sur celui de la race, comme
        /// avant que le tempérament ne vive sur l'individu.</param>
        public static List<StayTask> Generate(BreedDefinition breed, DogBackground background, float days,
            Temperament? individualTemperament = null)
        {
            var tasks = new List<StayTask>();

            if (breed == null)
            {
                Debug.LogError("[StayTask] Race nulle, aucune tâche générée.");
                return tasks;
            }

            var temperament = individualTemperament ?? breed.Temperament;
            var wholeDays = Mathf.Max(1, Mathf.RoundToInt(days));

            // Deux repas par jour, un jeu par jour.
            Add(tasks, StayTaskType.Feed, wholeDays * 2, "Le nourrir", "Le nourrir {0} fois");
            Add(tasks, StayTaskType.Play, wholeDays, "Jouer avec lui", "Jouer avec lui {0} fois");

            // Un bain et un brossage tous les deux jours, arrondis au-dessus.
            var baths = Mathf.CeilToInt(wholeDays / 2f);
            var grooming = Mathf.CeilToInt(wholeDays / 2f);

            // Poil long : un brossage de plus par tranche, comme au ticket J1-12.
            if (breed.GetDecayMultiplier(NeedType.Grooming) >= 1.4f)
            {
                grooming += Mathf.CeilToInt(wholeDays / 2f);
            }

            if (background != null && background.GetDecayMultiplier(NeedType.Grooming) >= 1.4f)
            {
                grooming++;
            }

            // Chien boueux ou amoureux de l'eau : un bain de plus, deux raisons opposées.
            if (background != null &&
                (background.GetDecayMultiplier(NeedType.Cleanliness) >= 1.8f ||
                 background.Has(TraitEffect.LovesWater)))
            {
                baths++;
            }

            Add(tasks, StayTaskType.Bath, baths, "Lui donner un bain", "Lui donner {0} bains");
            Add(tasks, StayTaskType.Groom, grooming, "Le brosser", "Le brosser {0} fois");

            if (background == null)
            {
                return tasks;
            }

            // Puis ce que ce chien-là réclame, et qui vient de son passé.
            if (background.Has(TraitEffect.HatesSolitude))
            {
                Add(tasks, StayTaskType.Social, wholeDays,
                    "Le mettre avec un autre chien", "Le mettre avec un autre chien {0} fois");
            }

            if (background.Has(TraitEffect.Vocal) || temperament.energy >= 0.85f)
            {
                Add(tasks, StayTaskType.Walk, wholeDays, "Le sortir", "Le sortir {0} fois");
            }

            return tasks;
        }

        private static void Add(List<StayTask> tasks, StayTaskType type, int count,
            string singular, string pluralFormat)
        {
            count = Mathf.Max(1, count);
            tasks.Add(new StayTask(type, count, count > 1 ? string.Format(pluralFormat, count) : singular));
        }

        /// <summary>Nombre total d'occurrences à accomplir, toutes lignes confondues.</summary>
        public static int GetTotalWork(IReadOnlyList<StayTask> tasks)
        {
            if (tasks == null)
            {
                return 0;
            }

            var total = 0;

            for (var i = 0; i < tasks.Count; i++)
            {
                total += tasks[i].TargetCount;
            }

            return total;
        }

        /// <summary>Part des tâches accomplies, pour la barre de progression de la fiche.</summary>
        public static float GetCompletion(IReadOnlyList<StayTask> tasks)
        {
            if (tasks == null || tasks.Count == 0)
            {
                return 1f;
            }

            var done = 0;
            var total = 0;

            for (var i = 0; i < tasks.Count; i++)
            {
                done += Mathf.Min(tasks[i].DoneCount, tasks[i].TargetCount);
                total += tasks[i].TargetCount;
            }

            return total == 0 ? 1f : (float)done / total;
        }

        public static bool AllDone(IReadOnlyList<StayTask> tasks)
        {
            if (tasks == null)
            {
                return false;
            }

            for (var i = 0; i < tasks.Count; i++)
            {
                if (!tasks[i].IsDone)
                {
                    return false;
                }
            }

            return tasks.Count > 0;
        }

        /// <summary>
        /// Signale qu'un soin vient d'être donné. Renvoie true si une tâche s'est
        /// terminée, ce qui déclenche la pastille verte sur l'icône de fiche.
        /// </summary>
        public static bool Report(IReadOnlyList<StayTask> tasks, StayTaskType type)
        {
            if (tasks == null)
            {
                return false;
            }

            for (var i = 0; i < tasks.Count; i++)
            {
                if (tasks[i].Type == type && !tasks[i].IsDone)
                {
                    return tasks[i].Advance();
                }
            }

            return false;
        }
    }
}
