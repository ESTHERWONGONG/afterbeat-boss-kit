using System;
namespace MidnightMusicRoom.Core
{
    [Flags] public enum BossSlamEvents { None=0, Impact=1, Finished=2 }
    /// <summary>Music owns one in-place attack. Impact is consumed once, including a late frame.</summary>
    public sealed class BossSlamTimeline
    {
        public bool Active {get;private set;}
        public bool ImpactConsumed {get;private set;}
        public int Sequence {get;private set;}
        public int StartBeat {get;private set;}
        public int ImpactBeat {get;private set;}
        public int EndBeat {get;private set;}
        public double StartTime {get;private set;}
        public double ImpactTime {get;private set;}
        public double EndTime {get;private set;}
        public float SourceStart,SourceImpact=1.6666667f,SourceEnd=3.7f;
        public void Begin(int beat,Func<int,double> beatTime,int windupBeats=2,int recoveryBeats=3)
        {
            if(Active)throw new InvalidOperationException("Boss slam already active");
            if(beatTime==null||windupBeats<1||recoveryBeats<1||SourceImpact<=SourceStart||SourceEnd<=SourceImpact)throw new ArgumentException("Complete boss attack profile required");
            StartBeat=beat;ImpactBeat=checked(beat+windupBeats);EndBeat=checked(ImpactBeat+recoveryBeats);
            StartTime=beatTime(StartBeat);ImpactTime=beatTime(ImpactBeat);EndTime=beatTime(EndBeat);
            if(!(StartTime<ImpactTime&&ImpactTime<EndTime))throw new ArgumentException("Increasing music timeline required");
            Sequence++;ImpactConsumed=false;Active=true;
        }
        public BossSlamEvents Tick(double songTime)
        {
            if(!Active)return BossSlamEvents.None;var events=BossSlamEvents.None;
            if(!ImpactConsumed&&songTime+1e-8>=ImpactTime){ImpactConsumed=true;events|=BossSlamEvents.Impact;}
            if(songTime+1e-8>=EndTime){Active=false;events|=BossSlamEvents.Finished;}return events;
        }
        public float SourceTime(double songTime)
        {
            if(songTime<=ImpactTime)return Lerp(SourceStart,SourceImpact,Ratio(songTime,StartTime,ImpactTime));
            return Lerp(SourceImpact,SourceEnd,Ratio(songTime,ImpactTime,EndTime));
        }
        public void Cancel(){Active=false;ImpactConsumed=true;}
        public void Reset(){Cancel();Sequence=0;}
        static float Ratio(double t,double a,double b)=>(float)Math.Max(0,Math.Min(1,(t-a)/(b-a)));
        static float Lerp(float a,float b,float t)=>a+(b-a)*t;
    }
}
