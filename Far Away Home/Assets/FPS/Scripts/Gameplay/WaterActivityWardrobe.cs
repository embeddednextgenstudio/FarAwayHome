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

        internal static WaterActivityWardrobe Acquire(Transform target, bool optionalVisit = false)
        {
            if (!target) return null;
            if (!active.TryGetValue(target,out var change))
            {
                var companion=target.GetComponent<CompanionBedSleep>();
                if(optionalVisit && (!companion||!FieldTerminal.OwnsWaterKit(companion)))return null;
                var economy=FreeRoamEconomy.Instance;
                if(companion&&economy&&economy.Data.keepWaterClothes?.Contains(FieldTerminal.AllyInventoryId(companion))==true)return null;
                var umi=target.GetComponentInChildren<HomeUmaCompanion>();
                Action undo = null;
                if(umi)undo=umi.BeginWaterOutfit();
                else if(companion)undo=companion.BeginWaterOutfit();
                if(undo==null)return null;
                change=new Change{Restore=undo};
                active.Add(target,change);
            }
            change.Uses++;
            return new WaterActivityWardrobe{actor=target};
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
