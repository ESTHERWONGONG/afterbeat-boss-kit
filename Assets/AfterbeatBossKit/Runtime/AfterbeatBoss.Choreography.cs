using System;
using UnityEngine;

namespace Afterbeat.BossKit
{
    public sealed partial class AfterbeatBoss
    {
        enum BossPhrase { None, Press, DelayedHeavy, Mixed, DoubleFinish, RushEntry, SlamDrop }

        sealed partial class BossCadenceState
        {
            public BossPhrase ChosenPhrase, PreviousPhrase, LastOrdinaryPhrase;
            public int PhraseChoiceSerial, PhraseNotBeforeBeat, GuardStreak, DodgeStreak;
            public string PhraseReason="opening", DecisionReason="opening", RushDecision="opening", SlamDecision="opening";
            public float RetreatSeconds, OrbitSeconds;
            public int ObservedDodges;
            public double ObservedAt=-1, LastDodgeAt=-100, LastGuardAt=-100;
            public Vector3 ObservedPlayer, ObservedBoss;
        }

        // The entries are the real bound light and charged strikes. Each one is independently
        // aimed and telegraphed by the normal attack path after its predecessor finishes.
        static readonly BossMove[] PressScore={BossMove.Light,BossMove.Light,BossMove.Heavy};
        static readonly BossMove[] DelayedScore={BossMove.Light,BossMove.Heavy};
        static readonly BossMove[] MixedScore={BossMove.Light,BossMove.Heavy,BossMove.Light};
        static readonly BossMove[] DoubleFinishScore={BossMove.Heavy,BossMove.Light,BossMove.Heavy};

        static BossMove[] OrdinaryScore(BossPhrase phrase)
        {
            switch(phrase)
            {
                case BossPhrase.DelayedHeavy:return DelayedScore;
                case BossPhrase.Mixed:return MixedScore;
                case BossPhrase.DoubleFinish:return DoubleFinishScore;
                default:return PressScore;
            }
        }

        void ObserveBossOpponent()
        {
            var s=cadence;
            double now=seconds, elapsed=now-s.ObservedAt;
            if(s.ObservedAt>=0 && elapsed>=0 && elapsed<.12)return;
            Vector3 player=target.position,boss=transform.position;
            Vector3 delta=Vector3.ProjectOnPlane(player-s.ObservedPlayer,Vector3.up);
            if(s.ObservedAt>=0 && elapsed>0 && elapsed<.6 && delta.sqrMagnitude<4 && !targetLaunched)
            {
                // Measure actual PLAYER displacement relative to the encounter. Boss pursuit,
                // sidesteps and knockback cannot be mistaken for a retreat by a stationary player.
                Vector3 radial=Vector3.ProjectOnPlane((player+s.ObservedPlayer-boss-s.ObservedBoss)*.5f,Vector3.up);
                Vector3 velocity=delta/(float)elapsed;
                float outward=Vector3.Dot(velocity,radial.normalized);
                float lateral=Mathf.Abs(Vector3.Dot(velocity,Vector3.Cross(Vector3.up,radial.normalized)));
                float dt=(float)elapsed;
                s.RetreatSeconds=Mathf.Clamp(s.RetreatSeconds+(outward>.65f && outward>lateral*.7f?dt:-dt*1.6f),0,2);
                s.OrbitSeconds=Mathf.Clamp(s.OrbitSeconds+(radial.magnitude<4 && lateral>.9f && lateral>Mathf.Abs(outward)?dt:-dt*1.6f),0,2);
                if(DodgeCount>s.ObservedDodges)
                {
                    s.DodgeStreak=now-s.LastDodgeAt<=2.4?Math.Min(4,s.DodgeStreak+DodgeCount-s.ObservedDodges):1;
                    s.LastDodgeAt=now;
                }
            }
            else {s.RetreatSeconds=s.OrbitSeconds=0;}
            if(now-s.LastDodgeAt>2.4)s.DodgeStreak=0;
            if(now-s.LastGuardAt>8)s.GuardStreak=0;
            s.ObservedDodges=DodgeCount;s.ObservedPlayer=player;s.ObservedBoss=boss;s.ObservedAt=now;
        }

        static bool HoldBossDecision(BossCadenceState s,string reason)
        {
            s.DecisionReason=s.RushDecision=s.SlamDecision=reason;
            return true;
        }

        static bool WouldTriple(BossCadenceState s,BossPhrase phrase) =>
            s.ChosenPhrase==phrase && s.PreviousPhrase==phrase;

        static void StartBossPhrase(BossCadenceState s,BossPhrase phrase,string reason)
        {
            s.PreviousPhrase=s.ChosenPhrase;s.ChosenPhrase=phrase;s.PhraseChoiceSerial++;
            s.PhraseReason=reason;s.PhraseNotBeforeBeat=0;s.MotifStep=0;s.PhraseFinished=false;
            if(phrase!=BossPhrase.RushEntry && phrase!=BossPhrase.SlamDrop)s.LastOrdinaryPhrase=phrase;
        }

        BossPhrase PickOrdinaryPhrase(BossCadenceState s,bool phase2,float distance,out string reason)
        {
            if (s.PhaseOpenerPending) { reason = "phase-two-opening"; return BossPhrase.Mixed; }
            bool evade=s.DodgeStreak>=2 || s.EndReason==BossAttackEndReason.PerfectDodge;
            bool miss=s.EndReason==BossAttackEndReason.Miss;
            bool pressure=HasRecentBossPressure(s);
            BossPhrase phrase;
            if(evade || s.OrbitSeconds>=.45f || miss)
            {
                phrase=BossPhrase.DelayedHeavy;
                reason=evade?"repeated-dodges":miss?"previous-miss":"circling";
            }
            else if(!phase2 && s.GuardStreak>=2)
            {
                phrase=BossPhrase.DelayedHeavy;reason="guarded-last-two-lights";
            }
            // At point-blank range, probe a quiet opponent with two readable jabs before the red finisher.
            // Established phase-two exchanges still use the mixed and delayed scores.
            else if(phase2 && s.LastOrdinaryPhrase==BossPhrase.None && s.EndReason==BossAttackEndReason.None &&
                s.GuardStreak==0 && s.DodgeStreak==0 && !pressure && s.RetreatSeconds<.32f && distance<=1.6f)
            {
                phrase=BossPhrase.Press;reason="point-blank-opener";
            }
            else if(phase2 && (s.GuardStreak>0 || distance>2.05f))
            {
                phrase=BossPhrase.DoubleFinish;reason=s.GuardStreak>0?"guarded-last-exchange":"reach-at-midrange";
            }
            else if(phase2 && (pressure || s.EndReason==BossAttackEndReason.Hit || s.LastOrdinaryPhrase!=BossPhrase.Mixed))
            {
                phrase=BossPhrase.Mixed;reason=pressure?"close-player-pressure":"phase-two-mixed-pressure";
            }
            else
            {
                phrase=BossPhrase.Press;reason=s.EndReason==BossAttackEndReason.Interrupted?"regroup-after-interruption":"melee-probe";
            }

            // Adjust the next ordinary phrase against a quiet, stationary opponent too.
            // A stable dodge/guard read can repeat twice, never three identical choices.
            bool vary=phrase==s.LastOrdinaryPhrase && !evade && !miss && s.GuardStreak==0 && s.OrbitSeconds<.45f;
            if(WouldTriple(s,phrase) || vary)
            {
                reason=WouldTriple(s,phrase)?"avoid-third-repeat":"change-previous-ordinary-pattern";
                if(phase2)phrase=phrase==BossPhrase.DoubleFinish?BossPhrase.Mixed:BossPhrase.DoubleFinish;
                else phrase=phrase==BossPhrase.Press?BossPhrase.DelayedHeavy:BossPhrase.Press;
            }
            return phrase;
        }

        string MajorAvailability(BossCadenceState s,int beat,float distance,BossMove move)
        {
            if(s.PhaseOpenerPending)return "phase-two-opening";
            if(s.MotifStep>0)return "phrase-locked";
            if(beat<s.MajorReadyBeat)return "major-spacing";
            if(s.LastMajor!=BossMove.None && s.OrdinarySinceMajor==0)return "needs-ordinary-exchange";
            bool rush=move==BossMove.Rush;
            if(beat<(rush?s.RushReadyBeat:s.SlamReadyBeat))return "individual-cooldown";
            if(s.LastMajor==move && s.OrdinarySinceMajor<3)return "repeat-spacing";
            if(WouldTriple(s,rush?BossPhrase.RushEntry:BossPhrase.SlamDrop))return "avoid-third-repeat";
            if(rush?(distance<1.5f || distance>5.4f):distance>bossSlamStartRange)return "wrong-range";
            if (!(rush ? enableRush : enableSlam)) return "disabled";
            return "eligible";
        }

        BossMove SelectBossMajor(BossCadenceState s,int beat,float distance)
        {
            s.RushDecision=MajorAvailability(s,beat,distance,BossMove.Rush);
            s.SlamDecision=MajorAvailability(s,beat,distance,BossMove.Slam);
            bool rush=s.RushDecision=="eligible",slam=s.SlamDecision=="eligible";
            if(!rush && !slam)return BossMove.None;
            bool phase2=phaseTwo;
            bool fleeing=s.RetreatSeconds>=(phase2?.32f:.55f);
            bool guard=s.GuardStreak>=2, flanking=s.OrbitSeconds>=.45f;
            // On first contact inside ordinary reach, show the close-range exchange even if
            // the player has just begun backing away. After a real exchange, pursuit wins normally.
            bool fresh=s.Last==BossMove.None && s.EndReason==BossAttackEndReason.None;
            bool closeOpening=s.PhraseChoiceSerial==0 && !s.MajorOffer && distance<=BossOrdinaryReach(BossMove.Light) &&
                !guard && (!fleeing || fresh);
            if(closeOpening)
            {
                if(rush)s.RushDecision="ordinary-opener";
                if(slam)s.SlamDecision="ordinary-opener";
                return BossMove.None;
            }

            // In the second phase the radial landing can answer sidesteps that have beaten an ordinary strike.
            // A sustained retreat calls for closing distance, and all major/repeat cooldowns still apply.
            bool dodging=s.DodgeStreak>=2 || s.EndReason==BossAttackEndReason.Dodged || s.EndReason==BossAttackEndReason.PerfectDodge;
            bool missedHeavy=s.Last==BossMove.Heavy && s.EndReason==BossAttackEndReason.Miss;
            bool preferArea=phase2 && (dodging || missedHeavy);
            // Roll once at commitment. Range and observed play bias the two legal
            // answers without making the same distance a guaranteed move.
            float rushWeight = Mathf.Lerp(.8f,2.2f,Mathf.InverseLerp(1.5f,3f,distance));
            float slamWeight = 1.4f;
            if(fleeing) rushWeight *= 2.4f;
            if(flanking || guard || preferArea) slamWeight *= 2.2f;
            if(s.LastMajor==BossMove.Rush) rushWeight *= .65f;
            if(s.LastMajor==BossMove.Slam) slamWeight *= .65f;
            bool preferRush = rush && (!slam || UnityEngine.Random.value < rushWeight/(rushWeight+slamWeight));
            if(preferRush)
            {
                s.RushDecision="chosen";if(slam)s.SlamDecision="rush-preferred";
                StartBossPhrase(s,BossPhrase.RushEntry,fleeing?"pursue-retreat":distance>2.3f?"close-distance":"weighted-major-choice");
                return BossMove.Rush;
            }
            s.SlamDecision="chosen";if(rush)s.RushDecision="slam-preferred";
            string reason=guard?"repeated-successful-guards":flanking?"close-orbit":phase2?"phase-two-slam":"punish-close-range";
            if(preferArea && !fleeing && !guard && !flanking)
                reason=dodging?"cover-evasive-player":"cover-after-missed-heavy";
            StartBossPhrase(s,BossPhrase.SlamDrop,reason);
            return BossMove.Slam;
        }

        static float BossOrdinaryReach(BossMove move) => move==BossMove.Heavy?2.7f:2.3f;

        BossMove NextBossOrdinary(BossCadenceState s,int beat,float distance)
        {
            if(s.MotifStep>0 && beat<s.PhraseNotBeforeBeat)
            {s.DecisionReason="delayed-link-before-tell";return BossMove.None;}
            BossPhrase phrase=s.ChosenPhrase;
            string reason=null;
            if(s.MotifStep==0)phrase=PickOrdinaryPhrase(s,phaseTwo,distance,out reason);
            var sequence=OrdinaryScore(phrase);
            var move=sequence[s.MotifStep];
            if(distance>BossOrdinaryReach(move))
            {s.DecisionReason="approach-before-commit";return BossMove.None;}
            if(s.MotifStep==0)
            {
                StartBossPhrase(s,phrase,reason);
                s.PhaseOpenerPending=false;
            }
            s.MotifStep++;s.PhraseFinished=s.MotifStep==sequence.Length;
            s.DecisionReason=s.MotifStep==1?"ordinary-opener":"committed-phrase-link";
            return move;
        }

        static bool NextLinkDelayed(BossCadenceState s) =>
            (s.ChosenPhrase==BossPhrase.DelayedHeavy && s.MotifStep==1) ||
            (s.ChosenPhrase==BossPhrase.DoubleFinish && s.MotifStep==2);
    }
}
