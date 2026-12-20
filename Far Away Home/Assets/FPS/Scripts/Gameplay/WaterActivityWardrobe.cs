using System;
using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class WaterActivityWardrobe : IDisposable
    {
        static readonly Dictionary<Transform, Change> active = new();
        Transform actor;

        sealed class Change
        {
            internal int Uses;
            internal Action Restore;
        }

        internal static WaterActivityWardrobe Acquire(Transform target, bool optionalVisit = false, bool carrierPool = false)
        {
            if (!target) return null;
            if (!active.TryGetValue(target,out var change))
            {
                var companion=target.GetComponent<CompanionBedSleep>();
                if(optionalVisit && (!companion||!FieldTerminal.OwnsWaterKit(companion)))return null;
                var economy=FreeRoamEconomy.Instance;
                if(!carrierPool&&companion&&economy&&economy.Data.keepWaterClothes?.Contains(FieldTerminal.AllyInventoryId(companion))==true)return null;
                var umi=target.GetComponentInChildren<HomeUmaCompanion>();
                Action undo = null;
                if(umi)undo=umi.BeginWaterOutfit(carrierPool);
                else if(carrierPool)
                {
                    undo = BeginUmaSwimsuit(target);
                    if(undo==null&&companion)undo=companion.BeginCarrierPoolOutfit();
                }
                else if(companion)undo=companion.BeginWaterOutfit();
                if(undo==null)return null;
                change=new Change{Restore=undo};
                active.Add(target,change);
            }
            change.Uses++;
            return new WaterActivityWardrobe{actor=target};
        }

        internal static Action BeginUmaSwimsuit(Transform target)
        {
            var avatar = target.GetComponentInChildren<UMA.CharacterSystem.DynamicCharacterAvatar>();
            if (!avatar || !avatar.isActiveAndEnabled || avatar.WardrobeRecipes.Count == 0 ||
                string.IsNullOrEmpty(avatar.activeRace.name)) return null;
            bool female = avatar.activeRace.name.IndexOf("female", StringComparison.OrdinalIgnoreCase) >= 0;
            var index = UMA.UMAAssetIndexer.Instance;
            if (!index) return null;
            var bottom = index.GetRecipe(female ? "swimwear_black_bottom_Recipe" : "male_swimwear_granit_Recipe", false);
            var top = female ? index.GetRecipe("swimwear_black_top_Recipe", false) : null;
            if (!bottom || (female && !top)) return null;
            var slots = new Dictionary<string, UMA.UMATextRecipe>();
            foreach (string slot in new[] { "Chest", "Legs", "Feet", "TopUnderlayer", "BottomUnderlayer", "Hands", "Shoulders", "Back", "Waist", "FullBody" })
                slots[slot] = avatar.GetWardrobeItem(slot);
            slots[bottom.wardrobeSlot] = avatar.GetWardrobeItem(bottom.wardrobeSlot);
            if (top) slots[top.wardrobeSlot] = avatar.GetWardrobeItem(top.wardrobeSlot);
            void Restore()
            {
                if (!avatar) return;
                avatar.ClearSlot(bottom.wardrobeSlot);
                if (top) avatar.ClearSlot(top.wardrobeSlot);
                foreach (var item in slots)
                {
                    avatar.ClearSlot(item.Key);
                    if (item.Value) avatar.SetSlot(item.Value);
                }
                avatar.BuildCharacter(true, true);
            }
            foreach (string slot in slots.Keys) avatar.ClearSlot(slot);
            if (!avatar.SetSlot(bottom) || (top && !avatar.SetSlot(top))) { Restore(); return null; }
            avatar.BuildCharacter(true, true);
            return Restore;
        }

        public void Dispose()
        {
            if (ReferenceEquals(actor,null) || !active.TryGetValue(actor,out var change))return;
            var target=actor;
            actor=null;
            if(--change.Uses>0)return;
            active.Remove(target);
            if(target)change.Restore();
        }
    }
}
