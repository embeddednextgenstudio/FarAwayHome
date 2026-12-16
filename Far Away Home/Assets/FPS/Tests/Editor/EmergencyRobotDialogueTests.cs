using System;
using System.Reflection;
using FarAwayHome.Gameplay;
using NUnit.Framework;

public sealed class EmergencyRobotDialogueTests
{
    static readonly Type Dialogue = typeof(FAHPhoenixGTController).Assembly
        .GetType("FarAwayHome.Gameplay.EmergencyRobotDialogue", true);
    static readonly Type Cue = Dialogue.GetNestedType("Cue", BindingFlags.NonPublic);
    const BindingFlags Internal = BindingFlags.Instance | BindingFlags.NonPublic;

    [Test]
    public void WarningCanInterruptAndBackingAwayMustBeSustained()
    {
        var response = Activator.CreateInstance(Dialogue, true);
        Assert.That(Evaluate(response, 0f, 4f, 2f, true, false, false, true), Is.EqualTo("KeepBack"));
        Mark(response, "KeepBack", 0f);
        Assert.That(Evaluate(response, .2f, 9f, 6f, true, false, false, true), Is.EqualTo("None"));
        Assert.That(Evaluate(response, .8f, 4f, 3f, true, false, false, false), Is.EqualTo("None"));
        Assert.That(Evaluate(response, 1f, 9f, 6f, true, false, false, false), Is.EqualTo("None"));
        Assert.That(Evaluate(response, 1.8f, 9f, 6f, false, false, false, false), Is.EqualTo("KeptDistance"));
        Mark(response, "KeptDistance", 1.8f);
        Assert.That(Evaluate(response, 3f, 4f, 2f, true, false, false, false), Is.EqualTo("None"));
    }

    [Test]
    public void AccusationRequiresKnownPlayerDamageAndAudibleDistance()
    {
        Assert.That(Evaluate(Activator.CreateInstance(Dialogue, true), 1f, 19f, 8f, true, true, true, false), Is.EqualTo("None"));
        Assert.That(Evaluate(Activator.CreateInstance(Dialogue, true), 1f, 8f, 6f, true, true, false, false), Is.EqualTo("BeginRepair"));
        var response = Activator.CreateInstance(Dialogue, true);
        Assert.That(Evaluate(response, 1f, 8f, 6f, true, true, true, false), Is.EqualTo("Accusation"));
        Mark(response, "Accusation", 1f);
        Assert.That(Evaluate(response, 4f, 8f, 6f, false, true, true, false), Is.EqualTo("BeginRepair"));
    }

    [Test]
    public void PlayerCanBeAddressedAfterRepairWhenTheyApproachLate()
    {
        var response = Activator.CreateInstance(Dialogue, true);
        Assert.That(Evaluate(response, 1f, 14f, 9f, false, true, true, false), Is.EqualTo("BeginRepair"));
        Mark(response, "BeginRepair", 1f);
        Assert.That(Evaluate(response, 9f, 8f, 7f, false, true, true, false, true), Is.EqualTo("Accusation"));
        Mark(response, "Accusation", 9f);
        Assert.That(Evaluate(response, 14f, 8f, 7f, false, true, true, false, true), Is.EqualTo("None"));
    }

    [Test]
    public void MedicalCallUsesAccusationWithoutVehicleDialogue()
    {
        var response = Activator.CreateInstance(Dialogue, true);
        Dialogue.GetProperty("TreatingPatient", Internal).SetValue(response, true);
        Assert.That(Evaluate(response, 1f, 4f, 1f, false, true, false, false), Is.EqualTo("None"));
        Assert.That(Evaluate(response, 1f, 4f, 1f, false, true, true, false), Is.EqualTo("Accusation"));
        Mark(response, "Accusation", 1f);
        Assert.That(Evaluate(response, 4f, 4f, 1f, false, true, true, false), Is.EqualTo("None"));
    }

    static string Evaluate(object response, float now, float robotDistance, float vehicleDistance, bool hazardous,
        bool servicing, bool playerCausedWreck, bool speaking, bool finished = false) =>
        Dialogue.GetMethod("Evaluate", Internal).Invoke(response,
            new object[] { now, robotDistance, vehicleDistance, hazardous, servicing, playerCausedWreck, speaking, finished }).ToString();

    static void Mark(object response, string cue, float now) =>
        Dialogue.GetMethod("MarkSpoken", Internal).Invoke(response, new object[] { Enum.Parse(Cue, cue), now });
}
