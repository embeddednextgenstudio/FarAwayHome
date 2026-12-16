namespace FarAwayHome.Gameplay
{
    internal sealed class EmergencyRobotDialogue
    {
        internal enum Cue { None, KeepBack, KeptDistance, Accusation, BeginRepair }

        const float SpeakRange = 18f;
        const float WarningDistance = 2.5f;
        const float SafeDistance = 4.5f;
        const float SafeHoldTime = .75f;
        const float FollowUpTime = 16f;

        bool warned, thanked, accused, introduced;
        float warnedAt;
        float safeSince = -1f;
        internal bool TreatingPatient { get; set; }

        internal Cue Evaluate(float now, float robotDistance, float vehicleDistance, bool hazardous, bool servicing,
            bool playerCausedIncident, bool speaking, bool finished)
        {
            if (robotDistance > SpeakRange)
            {
                safeSince = -1f;
                return Cue.None;
            }
            if (hazardous && !warned && vehicleDistance <= WarningDistance)
                return Cue.KeepBack;

            if (warned && !thanked && now <= warnedAt + FollowUpTime)
            {
                if (vehicleDistance < SafeDistance) safeSince = -1f;
                else if (safeSince < 0f) safeSince = now;
                if (!speaking && safeSince >= 0f && now >= safeSince + SafeHoldTime)
                    return Cue.KeptDistance;
            }

            if (speaking) return Cue.None;
            if (servicing && !accused && playerCausedIncident && robotDistance <= 11f) return Cue.Accusation;
            if (servicing && !finished && !TreatingPatient && !introduced) return Cue.BeginRepair;
            return Cue.None;
        }

        internal void MarkSpoken(Cue cue, float now)
        {
            switch (cue)
            {
                case Cue.KeepBack: warned = true; warnedAt = now; break;
                case Cue.KeptDistance: thanked = true; break;
                case Cue.Accusation: accused = true; break;
                case Cue.BeginRepair: introduced = true; break;
            }
        }

        internal void Interrupt(Cue cue)
        {
            if (cue == Cue.BeginRepair) introduced = false;
        }
    }
}
