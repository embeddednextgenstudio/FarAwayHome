using System.Collections.Generic;
using System.Reflection;
using FarAwayHome.Gameplay;
using NUnit.Framework;
using Unity.FPS.Game;
using UnityEngine;

public sealed class VehicleDamageTests
{
    static readonly System.Type Integrity = typeof(FAHPhoenixGTController).Assembly
        .GetType("FarAwayHome.Gameplay.VehicleIntegrity", true);
    const BindingFlags InstanceMembers = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void RoadsideRepairReenablesWreckedHovercraftController()
    {
        var target = new GameObject("Hovercraft repair test") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var hovercraft = target.AddComponent<FAHHoverbike>();
            if (!target.GetComponent(Integrity))
                typeof(FAHHoverbike).GetMethod("Awake", InstanceMembers).Invoke(hovercraft, null);
            var integrity = target.GetComponent(Integrity);
            Assert.That(Integrity.GetField("repaired", InstanceMembers).GetValue(integrity), Is.Not.Null);
            typeof(FAHHoverbike).GetMethod("DisableWreck", InstanceMembers).Invoke(hovercraft, null);
            Assert.That(hovercraft.enabled, Is.False);
            Integrity.GetProperty("Wrecked", InstanceMembers).SetValue(integrity, true);

            Integrity.GetMethod("Repair", InstanceMembers).Invoke(integrity, null);

            Assert.That(hovercraft.enabled, Is.True);
            Assert.That(target.GetComponent<Health>().GetRatio(), Is.EqualTo(1f));
        }
        finally
        {
            Object.DestroyImmediate(target);
        }
    }

    [Test]
    public void RepairRestoresHullAndGlassAndNotifiesVehicleOnce()
    {
        var target = new GameObject("Vehicle repair test") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var broken = new GameObject("Vehicle window").AddComponent<MeshRenderer>();
            broken.transform.SetParent(target.transform);
            broken.forceRenderingOff = true;
            var hidden = new GameObject("Hidden vehicle window").AddComponent<MeshRenderer>();
            hidden.transform.SetParent(target.transform);
            hidden.forceRenderingOff = true;
            int repaired = 0;
            var integrity = Integrity.GetMethod("Attach", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { target, 270f, null, false, (System.Action)(() => repaired++) });
            var hull = target.GetComponent<Health>();
            hull.CurrentHealth = 0f;
            var wrecked = Integrity.GetProperty("Wrecked", InstanceMembers);
            wrecked.SetValue(integrity, true);
            var windows = (List<MeshRenderer>)Integrity.GetField("shatteredWindows", InstanceMembers).GetValue(integrity);
            windows.Add(broken);

            var repair = Integrity.GetMethod("Repair", InstanceMembers);
            repair.Invoke(integrity, null);
            repair.Invoke(integrity, null);

            Assert.That(repaired, Is.EqualTo(1));
            Assert.That(hull.CurrentHealth, Is.EqualTo(270f));
            Assert.That(wrecked.GetValue(integrity), Is.False);
            Assert.That(broken.forceRenderingOff, Is.False);
            Assert.That(hidden.forceRenderingOff, Is.True);
        }
        finally
        {
            Object.DestroyImmediate(target);
        }
    }

    [Test]
    public void BlastOnMultipleChildCollidersDamagesVehicleHullOnce()
    {
        var target = new GameObject("Vehicle hull") { hideFlags = HideFlags.HideAndDontSave };
        var blast = new GameObject("Vehicle blast test") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            target.transform.position = blast.transform.position = new Vector3(0f, 5200f, 0f);
            for (int i = -1; i <= 1; i += 2)
            {
                var part = new GameObject("Vehicle body panel");
                part.transform.SetParent(target.transform, false);
                part.transform.localPosition = Vector3.right * i * .6f;
                part.AddComponent<BoxCollider>();
            }

            Integrity.GetMethod("Attach", BindingFlags.Static | BindingFlags.NonPublic)
                .Invoke(null, new object[] { target, 270f, null, false, null });
            typeof(Damageable).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(target.GetComponent<Damageable>(), null);
            var area = blast.AddComponent<DamageArea>();
            area.AreaOfEffectDistance = 3f;
            area.DamageRatioOverDistance = AnimationCurve.Constant(0f, 1f, 1f);
            Physics.SyncTransforms();

            area.InflictDamageInArea(10f, blast.transform.position, Physics.DefaultRaycastLayers,
                QueryTriggerInteraction.Ignore, null);
            Assert.That(target.GetComponent<Health>().CurrentHealth, Is.EqualTo(260f));
        }
        finally
        {
            Object.DestroyImmediate(blast);
            Object.DestroyImmediate(target);
            Physics.SyncTransforms();
        }
    }
}
