using System;

namespace MidnightMusicRoom.Core
{
    // Small, explicit public-class tuning. Input judgement remains owned by the sequencer.
    public static class CombatPerformanceRules
    {
        public static bool FourthBeatHeavy(bool heavy, bool onBeat, int contactBeat, int beatsPerBar)
            => heavy && onBeat && contactBeat >= 0 && beatsPerBar == 4 && contactBeat % 4 == 3;

        public static int Bonus(bool onBeat, bool perfect, bool fourth, bool counter)
            => !onBeat ? 0 : (perfect ? 1 : 0) + (fourth ? 2 : 0) + (counter ? 2 : 0);

        public static float HitStop(bool heavy, bool onBeat, bool perfect, bool fourth, bool counter)
            => fourth ? .14f : counter ? .105f : heavy ? (onBeat ? (perfect ? .10f : .07f) : .025f)
                : onBeat ? (perfect ? .080f : .045f) : .012f;

        public static int PoiseDamage(bool onBeat, bool perfect, bool fourth, bool counter)
            => !onBeat ? 0 : (perfect ? 1 : 0) + (fourth ? 2 : 0) + (counter ? 2 : 0);

        public static int PoiseLimit(bool elite, bool boss) => boss ? 8 : elite ? 5 : 3;
    }

    // A defensive opening belongs to one enemy and can pay out once, at real contact.
    public sealed class CounterOpportunity
    {
        public int Recipient { get; private set; }
        public double ExpiresAt { get; private set; } = -1;
        public bool Available { get; private set; }
        public void Open(int recipient, double now, double duration)
        {
            Recipient = recipient; ExpiresAt = now + Math.Max(0, duration); Available = true;
        }
        public bool Ready(int recipient, double now) => Available && Recipient == recipient && now <= ExpiresAt;
        public bool Consume(int recipient, double now, bool onBeat)
        {
            if (!onBeat || !Ready(recipient, now)) return false;
            Available = false; return true;
        }
        public void Clear() { Available = false; Recipient = 0; ExpiresAt = -1; }
    }
}
