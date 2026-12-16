using System.Reflection;
using FarAwayHome.Gameplay;
using NUnit.Framework;
using Unity.FPS.Game;
using UnityEngine;

public sealed class CivilianResponseTests
{
    const BindingFlags InternalStatic = BindingFlags.Static | BindingFlags.NonPublic;

    [Test]
    public void PrefabDamageableResolvesHealthAddedAfterAwake()
    {
        var target = new GameObject("Streamed civilian test") { hideFlags = HideFlags.HideAndDontSave };
        try
        {
            var damageable = target.AddComponent<Damageable>();
            typeof(Damageable).GetMethod("Awake", BindingFlags.Instance | BindingFlags.NonPublic)
                .Invoke(damageable, null);
            Assert.That(damageable.Health, Is.Null);

            var health = target.AddComponent<Health>();
            health.MaxHealth = 90f;
            health.Restore(90f);
            damageable.InflictDamage(20f, false, null);

            Assert.That(health.CurrentHealth, Is.EqualTo(70f));
        }
        finally
        {
            Object.DestroyImmediate(target);
        }
    }

    [TestCase(-.7f)]
    [TestCase(.8f)]
    public void FallenSupportPointCanBePlacedOnPavementFromEitherHeight(float heightOffset)
    {
        var lowestPoint = typeof(FAHPhoenixGTController).Assembly
            .GetType("FarAwayHome.Gameplay.CivilianMedicalResponse", true)
            .GetMethod("LowestPoint", InternalStatic);
        var vertices = new[] { Vector3.zero, new Vector3(.3f, 1.4f, 0), new Vector3(-.2f, .8f, .1f) };
        var rotation = Quaternion.Euler(0, 0, -88f);
        const float floor = -12f;
        var position = new Vector3(3f, floor + heightOffset, 4f);
        var matrix = Matrix4x4.TRS(position, rotation, Vector3.one * .93f);
        var lowest = (Vector3)lowestPoint.Invoke(null, new object[] { matrix, vertices });
        position += Vector3.up * (floor + .015f - lowest.y);
        matrix = Matrix4x4.TRS(position, rotation, Vector3.one * .93f);
        lowest = (Vector3)lowestPoint.Invoke(null, new object[] { matrix, vertices });

        Assert.That(lowest.y, Is.EqualTo(floor + .015f).Within(.0001f));
    }

    [Test]
    public void RobotStepLiftsBetweenTwoPavementContacts()
    {
        var step = typeof(FAHPhoenixGTController).Assembly.GetType("FarAwayHome.Gameplay.ServiceRobotGait", true)
            .GetMethod("StepPosition", InternalStatic);
        var from = new Vector3(3f, -12f, 4f);
        var to = from + new Vector3(.32f, .14f, 0f);
        var start = (Vector3)step.Invoke(null, new object[] { from, to, 0f });
        var swing = (Vector3)step.Invoke(null, new object[] { from, to, .5f });
        var end = (Vector3)step.Invoke(null, new object[] { from, to, 1f });

        Assert.That(start, Is.EqualTo(from));
        Assert.That(swing.y, Is.GreaterThan(to.y));
        Assert.That(end, Is.EqualTo(to));
    }
}
