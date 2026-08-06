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
        public static List<StayTask> Generate(BreedDefinition breed, DogBackground background, float days)
        {
            var tasks = new List<StayTask>();

            if (breed == null)
            {
                Debug.LogError("[StayTask] Race nulle, aucune tâche générée.");
                return tasks;
            }

            var wholeDays = Mathf.Max(1, Mathf.RoundToInt(days));

            // Soins de base, proportionnels à la durée.
            var meals = wholeDays * 2;
            tasks.Add(new StayTask(StayTaskType.Feed, meals,
                meals > 1 ? $"Le nourrir {meals} fois" : "Le nourrir"));

            tasks.Add(new StayTask(StayTaskType.Play, wholeDays,
                wholeDays > 1 ? $"Jouer avec lui {wholeDays} fois" : "Jouer avec lui"));

            tasks.Add(new StayTask(StayTaskType.Bath, 1, "Lui donner un bain"));

            // Le poil long demande plus de brossage, comme au ticket J1-12.
            var grooming = breed.GetDecayMultiplier(NeedType.Grooming) >= 1.4f ? 2 : 1;

            if (background != null && background.GetDecayMultiplier(NeedType.Grooming) >= 1.4f)
            {
                grooming++;
            }

            tasks.Add(new StayTask(StayTaskType.Groom, grooming,
                grooming > 1 ? $"Le brosser {grooming} fois" : "Le brosser"));

            if (background == null)
            {
                return tasks;
            }

            // Puis ce que ce chien-là réclame, et qui vient de son passé.
            if (background.Has(TraitEffect.HatesSolitude))
            {
                tasks.Add(new StayTask(StayTaskType.Social, 1, "Le mettre avec un autre chien"));
            }

            if (background.Has(TraitEffect.Vocal) || breed.Temperament.energy >= 0.85f)
            {
                tasks.Add(new StayTask(StayTaskType.Walk, wholeDays,
                    wholeDays > 1 ? $"Le sortir {wholeDays} fois" : "Le sortir"));
            }

            // Un chien couvert de boue mérite un second bain, et un chien qui adore l'eau
            // en redemande : deux chemins vers la même tâche, pour des raisons opposées.
            if (background.GetDecayMultiplier(NeedType.Cleanliness) >= 1.8f ||
                background.Has(TraitEffect.LovesWater))
            {
                var bath = tasks.Find(t => t.Type == StayTaskType.Bath);

                if (bath != null)
                {
                    tasks.Remove(bath);
                    tasks.Insert(2, new StayTask(StayTaskType.Bath, 2, "Lui donner deux bains"));
                }
            }

            return tasks;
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
