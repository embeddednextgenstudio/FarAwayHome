using System;
using Unity.FPS.Game;
using UnityEngine;

namespace FarAwayHome.Gameplay.Social
{
    [Serializable] public sealed class ResidentMeal
    {
        public string id;
        public double ateAt;
        public bool sick;
    }

    public sealed partial class SocialWorld
    {
        ResidentMeal MealFor(string id)
        {
            var meal = Ledger.State.meals.Find(x => x.id == id);
            if (meal != null) return meal;
            meal = new ResidentMeal { id = id, ateAt = Ledger.State.hours };
            Ledger.State.meals.Add(meal);
            return meal;
        }

        void MarkResidentFed(string id)
        {
            var meal = MealFor(id);
            meal.ateAt = Ledger.State.hours;
            meal.sick = false;
        }

        internal void RecordAllyFoodGift(CompanionBedSleep ally)
        {
            if (Ledger == null || SaveReadOnly) return;
            string id = FieldTerminal.AllyInventoryId(ally);
            MarkResidentFed(id);
            Ledger.Record(id, "player", SocialAct.Help, "You brought me food.");
            Save();
        }

        internal bool AllyFedRecently(CompanionBedSleep ally, double withinHours)
        {
            if (Ledger == null || !ally) return false;
            var identity = ally.GetComponent<SocialIdentity>();
            string id = identity && !string.IsNullOrEmpty(identity.Id) ? identity.Id : FemaleId(ally.SocialPersistentId);
            var meal = Ledger.State.meals.Find(x => x.id == id);
            return meal != null && Ledger.State.hours - meal.ateAt < withinHours;
        }

        bool TryResidentMeal(SocialResidentActor resident, double hour)
        {
            var meal = MealFor(resident.ResidentId);
            double sinceFood = Ledger.State.hours - meal.ateAt;
            if (!meal.sick && sinceFood >= FreeRoamEconomy.SickAfter)
            {
                meal.sick = true;
                FreeRoamEconomy.ApplyMildSickness(resident.GetComponent<Health>());
            }
            if (resident.ForceHome || sinceFood < 24d || hour < 7d || hour > 20d) return false;
            if (!Venues.TryGetValue("market", out var market) || !market) return false;
            if ((market.position - resident.transform.position).sqrMagnitude > 15f)
            {
                resident.GoTo(market.position, meal.sick ? "Feeling unwell · Getting food" : "Shopping for food");
                return true;
            }
            if (meal.sick && resident.TryGetComponent<Health>(out var health)) health.Heal(health.MaxHealth * .25f);
            MarkResidentFed(resident.ResidentId);
            return false;
        }
    }
}
