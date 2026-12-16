using System.Collections.Generic;
using System.Reflection;
using FarAwayHome.Gameplay;
using NUnit.Framework;
using UnityEngine;

public sealed class VehicleExitTests
{
    static readonly Vector3 Origin = new(0f, 5200f, 0f);
    readonly List<GameObject> fixtures = new();
    Transform car, seat;
    CharacterController player;

    [SetUp]
    public void SetUp()
    {
        car = Box("Car", new Vector3(0f, .9f, 0f), new Vector3(2f, 1.2f, 3.65f)).transform;
        var marker = Create("Driver seat");
        seat = marker.transform;
        seat.SetParent(car);
        seat.position = Origin + new Vector3(-.5f, .42f, 0f);
        player = Create("Player").AddComponent<CharacterController>();
        player.transform.position = Origin + Vector3.up * 4f;
        player.center = Vector3.up * .9f;
        player.height = 1.8f;
        player.radius = .4f;
    }

    [TearDown]
    public void TearDown()
    {
        for (int i = fixtures.Count - 1; i >= 0; i--) Object.DestroyImmediate(fixtures[i]);
        fixtures.Clear();
        Physics.SyncTransforms();
    }

    [Test]
    public void ExitFindsCurbAboveSeatProbe()
    {
        Box("Raised paving", new Vector3(-2.6f, .46f, 0f), new Vector3(3.2f, .92f, 7f));
        Assert.That(TryExit(null, out var foot, out var side), Is.True);
        Assert.That(side, Is.EqualTo(-1f));
        Assert.That(foot.y - Origin.y, Is.EqualTo(.965f).Within(.005f));
    }

    [Test]
    public void ExitFindsBumperWhenBothDoorsAreBlocked()
    {
        Box("Road", new Vector3(0f, -.3f, 0f), new Vector3(12f, .6f, 12f));
        Box("Left barrier", new Vector3(-2.3f, 1f, 0f), new Vector3(2.35f, 2f, 4.65f));
        Box("Right barrier", new Vector3(2.3f, 1f, 0f), new Vector3(2.35f, 2f, 4.65f));

        Assert.That(TryExit(null, out var foot, out _), Is.True);
        Assert.That(Mathf.Abs(foot.z - Origin.z), Is.GreaterThan(2.35f));
    }

    [Test]
    public void PhoenixExitClearsCompoundSillsAndBumpers()
    {
        Box("Road", new Vector3(0f, -.3f, 0f), new Vector3(18f, .6f, 18f));
        player.radius = .35f;
        car.gameObject.AddComponent<Rigidbody>().isKinematic = true;
        BodyPart("Left sill", new Vector3(-1.83f, .82f, 0f), new Vector3(.74f, .72f, 7.12f));
        BodyPart("Right sill", new Vector3(1.83f, .82f, 0f), new Vector3(.74f, .72f, 7.12f));
        BodyPart("Cabin", new Vector3(0f, 1.16f, 0f), new Vector3(3.75f, 1.68f, 3.60f));
        BodyPart("Hood and bumper", new Vector3(0f, .92f, 3.48f), new Vector3(3.75f, .99f, 3.25f));
        BodyPart("Rear deck and bumper", new Vector3(0f, .92f, -3.48f), new Vector3(3.75f, .99f, 3.25f));
        car.rotation = Quaternion.Euler(0f, 37f, 0f);

        Assert.That(TryExit(null, out var foot, out var side), Is.True);
        Assert.That(side, Is.EqualTo(-1f));
        Assert.That(car.InverseTransformPoint(foot).x, Is.EqualTo(-2.65f).Within(.02f));
        Assert.That(foot.y - Origin.y, Is.EqualTo(.045f).Within(.005f));
    }

    [Test]
    public void PassengerChecksForASeparateStandingSpot()
    {
        Box("Road", new Vector3(0f, -.3f, 0f), new Vector3(12f, .6f, 12f));
        Assert.That(TryExit(null, out var driverFoot, out _), Is.True);
        Assert.That(TryExit(driverFoot, out var companionFoot, out _), Is.True);
        Assert.That(Vector3.Distance(driverFoot, companionFoot), Is.GreaterThanOrEqualTo(.85f));
    }

    bool TryExit(Vector3? keepClear, out Vector3 foot, out float side)
    {
        Physics.SyncTransforms();
        var type = typeof(FAHPhoenixGTController).Assembly.GetType("FarAwayHome.Gameplay.CarDoorTransfer", true);
        var method = type.GetMethod("TryExitFoot", BindingFlags.Static | BindingFlags.NonPublic);
        var args = new object[] { car, seat, -1f, player.transform, player, Vector3.zero, 0f, keepClear };
        bool result = (bool)method.Invoke(null, args);
        foot = (Vector3)args[5];
        side = (float)args[6];
        return result;
    }

    GameObject Create(string title)
    {
        var fixture = new GameObject(title) { hideFlags = HideFlags.HideAndDontSave };
        fixtures.Add(fixture);
        return fixture;
    }

    GameObject Box(string title, Vector3 position, Vector3 size)
    {
        var fixture = Create(title);
        fixture.transform.position = Origin + position;
        fixture.AddComponent<BoxCollider>().size = size;
        return fixture;
    }

    void BodyPart(string title, Vector3 position, Vector3 size)
    {
        Box(title, position, size).transform.SetParent(car, true);
    }
}
