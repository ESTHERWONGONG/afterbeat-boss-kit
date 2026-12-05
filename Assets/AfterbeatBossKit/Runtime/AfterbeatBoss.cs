using System;
using UnityEngine;
using UnityEngine.Events;

namespace Afterbeat.BossKit
{
    public enum Technique { Light, Heavy, Rush, Slam, Volley }
    public enum PlayerReply { Hit, Blocked, PerfectParry, Dodged, PerfectDodge }
    public enum IncomingResult { Ignored, Damaged, Guarded, PoiseBroken, Defeated }
    public interface IAfterbeatBossTarget
    {
        // The receiver owns player HP, invulnerability and launch movement. Called once at actual contact.
        PlayerReply ResolveBossHit(AfterbeatBoss boss, Technique move, int damage, bool blockable, Vector3 origin);
    }

    [DisallowMultipleComponent, RequireComponent(typeof(CharacterController))]
    public sealed partial class AfterbeatBoss : MonoBehaviour
    {
        [Header("Scene bindings")]
        public Transform target;
        public Camera battleCamera;
        public Animator model;
        [Tooltip("Optional model-only child. Provides a jump when no authored Slam state exists.")]
        public Transform presentationPivot;
        Vector3 restPivot; bool pivotMoved;
        [Tooltip("Receiver on the player. May be assigned explicitly or found on the target or its parents.")]
        public MonoBehaviour playerReceiver;
        [Tooltip("Solid floors only. The boss and player layers must be excluded.")]
        public LayerMask floors = 1;
        [Tooltip("Walls and solid obstacles only. Exclude actors and ground.")]
        public LayerMask obstacles;
        [Header("Score")]
        public bool openWithSlam;
        public bool automatic = true, enableRush = true, enableSlam = true, enableVolley = true;
        [Min(1)] public float bpm=100, pursuitSpeed=2.5f;
        [Min(1)] public int maxHealth=96;
        [Min(.1f)] public float slamRadius=2.4f, bossSlamStartRange=3, targetRadius=.3f;
        [Header("Animation states (identical state names are optional)")]
        public string idle="Idle", walk="Walk", light="Light", heavy="Heavy", rushTell="RushTell", rush="Rush";
        public string slam="Slam", volley="Volley", guard="Guard", recoil="Hit", broken="PoiseBreak";
        public string landing="Landing", phase="PhaseTwo", die="Death";
        [Range(.05f,.95f)] public float slamContactNormalized=1.6666667f/3.7f;
        [Header("Hooks")]
        public UnityEvent<string> onCue=new UnityEvent<string>();
        [Tooltip("Fallback damage signal only when no IAfterbeatBossTarget is bound.")]
        public UnityEvent<int> onPlayerDamaged=new UnityEvent<int>();
        public UnityEvent<int> onBossHealthChanged=new UnityEvent<int>();
        public event Action<string> Cue;
        public int Health {get; private set;}
        public bool IsPhaseTwo=>phaseTwo;
        public string CurrentAction=>state.ToString();
        public Vector3 LandingPoint=>destination;
        public bool CounterAvailable=>counter.Ready(1,seconds);
        public BossGroundImpactPresentation Impact {get; private set;}
        public Func<double> SongSeconds {get; set;}
        public bool Paused {get;set;}
        public void NotifyPlayerDodge(){DodgeCount++;}
        public void SetPlayerLaunched(bool value){targetLaunched=value;}

        enum Mode { Idle, Light, Heavy, Riposte, RushTell, Rush, Slam, Volley, Guard, Hop, Recovery, Phase, Broken, Dead }
        enum BossMove { None,Light,Heavy,Rush,Slam }
        enum BossAttackEndReason {None, Hit,Miss,Blocked,PerfectParry,PerfectDodge,Interrupted,Dodged}
        sealed partial class BossCadenceState
        {
            public BossMove Last,LastMajor;public BossAttackEndReason EndReason;
            public int MotifStep,RushReadyBeat,SlamReadyBeat,MajorReadyBeat,OrdinarySinceMajor;
            public bool MajorOffer,PhraseFinished,PhaseOpenerPending;
        }
        BossCadenceState cadence=new BossCadenceState();
        readonly CounterOpportunity counter=new CounterOpportunity();
        readonly BossSlamTimeline timeline=new BossSlamTimeline();
        Mode state;CharacterController body;IAfterbeatBossTarget receiver;
        bool phaseTwo,targetLaunched;int DodgeCount,pressure,airHits,airRounds,poise;
        int guardReady,hopReady,airReady,lastDecision=int.MinValue;
        double seconds,started,ends,lastPressure=-1000,lastAirHit=-1000;
        Vector3 direction,origin,destination;
        double BeatLength=>60.0/Math.Max(1,bpm);
        int Beat=>(int)Math.Floor(seconds/BeatLength);
        float BeatPhase=>(float)(seconds/BeatLength-Beat);
        Vector3 Flat(Vector3 v)=>Vector3.ProjectOnPlane(v,Vector3.up);
        bool HasRecentBossPressure(BossCadenceState s)=>pressure>=3 && seconds-lastPressure<=6*BeatLength;

        void Awake(){
            body=GetComponent<CharacterController>();Health=maxHealth;
            if(!model)model=GetComponentInChildren<Animator>();
            if(!battleCamera)battleCamera=Camera.main;
            Impact=gameObject.AddComponent<BossGroundImpactPresentation>();
            BuildWarnings();
            if(!GetComponent<AfterbeatBossSound>())gameObject.AddComponent<AfterbeatBossSound>();
        }
        [ContextMenu("Play Mode - Test Slam")]
        void TestSlam(){if(Application.isPlaying)TryStart(Technique.Slam);}
        [ContextMenu("Play Mode - Test Volley")]
        void TestVolley(){if(Application.isPlaying)TryStart(Technique.Volley);}
        void Start(){
            BindTarget(target,battleCamera);
            if(SongSeconds!=null)seconds=SongSeconds();
            if(openWithSlam)TryStart(Technique.Slam);
        }
        public void BindTarget(Transform player,Camera camera){
            target=player;battleCamera=camera;
            receiver=playerReceiver as IAfterbeatBossTarget;
            if(receiver==null && player)
                foreach(var c in player.GetComponentsInParent<MonoBehaviour>())
                    if(c is IAfterbeatBossTarget found){receiver=found;break;}
            Impact.BindCamera(camera,player);
        }
        void Signal(string key){onCue.Invoke(key);Cue?.Invoke(key);}
        string lastAnim;
        void Pose(string key){
            if(!model||!model.runtimeAnimatorController||string.IsNullOrEmpty(key)||key==lastAnim)return;
            int id=Animator.StringToHash(model.GetLayerName(0)+"."+key);
            if(model.HasState(0,id)){model.CrossFadeInFixedTime(id,.07f,0,0);lastAnim=key;}
        }
        void SampleStrike(bool hard){
            if(!model || !model.runtimeAnimatorController)return;
            string key=hard?heavy:light;if(string.IsNullOrEmpty(key))return;
            int id=Animator.StringToHash(model.GetLayerName(0)+"."+key);
            if(!model.HasState(0,id))return;
            float progress=Mathf.InverseLerp((float)started,(float)ends,(float)seconds);
            if(hard)progress=Mathf.SmoothStep(0,1,Mathf.InverseLerp(.20f,1,progress))*.78f+Mathf.Min(1,progress/.2f)*.22f;
            model.Play(id,0,progress*(hard?heavyContactNormalized:lightContactNormalized));
        }
        [Range(.02f,.98f)] public float lightContactNormalized=.4f,heavyContactNormalized=.48f;
        void Enter(Mode next,double duration,string anim,string cue){
            state=next;started=seconds;ends=seconds+duration;lastAnim=null;Pose(anim);Signal(cue);
        }
        public void ResetEncounter(){
            CancelMove();state=Mode.Idle;Health=maxHealth;phaseTwo=targetLaunched=Paused=false;
            seconds=SongSeconds!=null?SongSeconds():0;cadence=new BossCadenceState();counter.Clear();
            guardReady=hopReady=airReady=pressure=airHits=airRounds=poise=DodgeCount=0;
            lastDecision=int.MinValue;lastPressure=lastAirHit=-1000;Pose(idle);onBossHealthChanged.Invoke(Health);
        }
        void OnDisable(){if(Impact){CancelMove();if(state!=Mode.Dead)state=Mode.Idle;}}
        void Update(){
            if(Paused||!target||Time.deltaTime<=0)return;
            seconds=SongSeconds!=null?SongSeconds():seconds+Time.deltaTime;
            Impact.Tick(Time.deltaTime,false);if(state==Mode.Dead)return;
            if(state==Mode.Idle){
                if(!phaseTwo&&Health*2<=maxHealth&&cadence.MotifStep==0&&!CounterAvailable){
                    phaseTwo=true;cadence.PhaseOpenerPending=true;pressure=0;
                    Enter(Mode.Phase,2*BeatLength,phase,"PhaseTwo");return;}
                if(!automatic || CounterAvailable)return;
                ObserveBossOpponent();
                Vector3 delta=Flat(target.position-transform.position);
                Turn(delta);bool approach=delta.magnitude>1.75f;
                Pose(approach?walk:idle);
                if(approach)body.Move(delta.normalized*Mathf.Min(delta.magnitude-1.75f,pursuitSpeed*Time.deltaTime));
                if(lastDecision!=Beat && Vector3.Dot(transform.forward,delta.normalized)>.707f && ClearLine(transform.position,target.position)){
                    lastDecision=Beat;Decide(delta.magnitude);}
            }else TickMove();
        }
        void Decide(float range){
            if(!cadence.PhaseOpenerPending && cadence.MotifStep==0 && !CounterAvailable){
                if(airRounds>=3&&TryStart(Technique.Volley))return;
                if(HasRecentBossPressure(cadence)&&RespondToPressure())return;
            }
            var move=SelectBossMajor(cadence,Beat,range);
            if(move==BossMove.None)move=NextBossOrdinary(cadence,Beat,range);
            if(move!=BossMove.None)StartMove(move);
        }
        void Turn(Vector3 toward){
            if(toward.sqrMagnitude>.001f)transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(toward),Time.deltaTime*300);
        }
        // Manual AI entry. It uses the same warning, lock, contact and recovery path as automatic decisions.
        public bool TryStart(Technique move){
            if(!isActiveAndEnabled || Paused || !target || Health<=0 || state!=Mode.Idle || CounterAvailable)return false;
            if(!ClearLine(transform.position,target.position))return false;
            float d=Flat(target.position-transform.position).magnitude;
            if(move==Technique.Volley)return enableVolley&&Beat>=airReady&&Beat>=hopReady&&Beat>=cadence.MajorReadyBeat&&d<=3.2f&&BeginAir(true);
            var choice=move==Technique.Light?BossMove.Light:move==Technique.Heavy?BossMove.Heavy:move==Technique.Rush?BossMove.Rush:BossMove.Slam;
            if(choice==BossMove.Rush||choice==BossMove.Slam){if(MajorAvailability(cadence,Beat,d,choice)!="eligible")return false;}
            else if(d>BossOrdinaryReach(choice))return false;
            cadence.PhraseFinished=true;StartMove(choice);return true;
        }
        void StartMove(BossMove move){
            cadence.Last=move;origin=transform.position;direction=Flat(target.position-origin).normalized;
            if(direction.sqrMagnitude<.001f)direction=transform.forward;
            transform.rotation=Quaternion.LookRotation(direction);
            if(move==BossMove.Slam){
                if(presentationPivot && presentationPivot!=transform && presentationPivot.IsChildOf(transform))restPivot=presentationPivot.localPosition;
                timeline.Begin(Beat,beat=>beat*BeatLength,2,3);
                Enter(Mode.Slam,timeline.EndTime-seconds,slam,"SlamTell");
                ShowSlam(0);return;}
            if(move==BossMove.Rush){
                rushLength=Mathf.Clamp(Flat(target.position-origin).magnitude+.6f,1.8f,5.5f);rushTravel=0;locked=false;
                Enter(Mode.RushTell,(Beat+2)*BeatLength-seconds,rushTell,"RushTell");DrawLane(0);return;}
            bool hard=move==BossMove.Heavy;
            Enter(hard?Mode.Heavy:Mode.Light,(Beat+(hard?2:1))*BeatLength-seconds,hard?heavy:light,hard?"HeavyTell":"LightTell");
        }
        void Recover(double beats,string cue="Recovery"){Enter(Mode.Recovery,beats*BeatLength,landing,cue);}
        void MajorEnded(BossMove move){
            cadence.LastMajor=move;cadence.MotifStep=0;cadence.OrdinarySinceMajor=0;
            cadence.MajorReadyBeat=Beat+10;
            if(move==BossMove.Rush)cadence.RushReadyBeat=Beat+18;else cadence.SlamReadyBeat=Beat+22;
        }
        void OrdinaryEnded(bool missed){
            cadence.OrdinarySinceMajor++;
            bool end=cadence.PhraseFinished||state==Mode.Riposte||!automatic;
            if(end){cadence.MotifStep=0;cadence.MajorOffer=true;}
            else if(NextLinkDelayed(cadence))cadence.PhraseNotBeforeBeat=Beat+2;
            // Let the strike clip play its follow-through after the contact sample.
            state=Mode.Recovery;started=seconds;ends=seconds+(end?1.5:.75)*BeatLength;
            Signal(missed&&end?"WhiffRecovery":"Recovery");
        }
        void TickMove(){
            switch(state){
                case Mode.Slam:
                    TickSlam();break;
                case Mode.Volley:case Mode.Hop:
                    TickAir();break;
                case Mode.RushTell:case Mode.Rush:
                    TickRush();break;
                case Mode.Light:case Mode.Heavy:case Mode.Riposte:
                    SampleStrike(state==Mode.Heavy);
                    if(seconds>=ends){
                        bool hard=state==Mode.Heavy;var v=Flat(target.position-transform.position);
                        bool inReach=v.magnitude<=BossOrdinaryReach(hard?BossMove.Heavy:BossMove.Light)&&Vector3.Dot(direction,v.normalized)>=.5f&&ClearLine(transform.position,target.position);
                        if(inReach)Contact(hard?Technique.Heavy:Technique.Light,transform.position,!hard);
                        else cadence.EndReason=BossAttackEndReason.Miss;
                        if(state==Mode.Light || state==Mode.Heavy || state==Mode.Riposte) OrdinaryEnded(!inReach);
                    }break;
                default:
                    if(seconds>=ends){
                        if(state==Mode.Guard)Signal("GuardExpired");
                        state=Mode.Idle;Pose(idle);
                    }break;
            }
        }
        void Contact(Technique move,Vector3 centre,bool blockable){
            int damage=(move==Technique.Light||move==Technique.Volley)?1:2;
            var result=receiver==null?PlayerReply.Hit:receiver.ResolveBossHit(this,move,damage,blockable,centre);
            if(!blockable && (result==PlayerReply.Blocked||result==PlayerReply.PerfectParry))result=PlayerReply.Hit;
            if(result==PlayerReply.Hit&&receiver==null)onPlayerDamaged.Invoke(damage);
            cadence.EndReason=(BossAttackEndReason)Enum.Parse(typeof(BossAttackEndReason),result.ToString());
            if(result==PlayerReply.PerfectParry){lastAnim=null;Pose(recoil);}
            if(result==PlayerReply.Blocked||result==PlayerReply.PerfectParry){
                counter.Open(1,seconds,3*BeatLength);cadence.LastGuardAt=seconds;cadence.GuardStreak++;cadence.MotifStep=0;cadence.PhraseFinished=true;
            }else if(result==PlayerReply.PerfectDodge||result==PlayerReply.Dodged)NotifyPlayerDodge();
            Signal(move+"_"+result);
        }
        bool InFront(Vector3 attacker){
            Vector3 delta=Flat(attacker-transform.position);
            return delta.sqrMagnitude>.001f&&Vector3.Dot(transform.forward,delta.normalized)>=.5f;
        }
        bool RespondToPressure(){
            if(InFront(target.position)&&Beat>=guardReady){
                pressure=0;guardReady=Beat+10;cadence.MotifStep=0;
                Enter(Mode.Guard,.12+1.8*BeatLength,guard,"GuardRaised");return true;}
            if(Beat>=hopReady&&BeginAir(false)){pressure=0;cadence.MotifStep=0;return true;}
            return false;
        }
        public IncomingResult ReceivePlayerHit(Vector3 attacker,int baseDamage,bool ordinaryLight,bool onBeat,bool perfect=false,bool fourthHeavy=false){
            if(Health<=0||!isActiveAndEnabled||Paused||baseDamage<=0)return IncomingResult.Ignored;
            bool protectedHit=counter.Ready(1,seconds);
            int poiseGain=CombatPerformanceRules.PoiseDamage(onBeat,perfect,fourthHeavy,protectedHit&&onBeat);
            if(state==Mode.Guard && seconds-started>=.12 && seconds<ends && ordinaryLight&&!perfect&&!protectedHit&&poise+poiseGain<8&&InFront(attacker)){
                Signal("GuardContact");origin=transform.position;direction=Flat(attacker-origin).normalized;
                Enter(Mode.Riposte,Math.Max(BeatLength,(Math.Ceiling(seconds/BeatLength)+1)*BeatLength-seconds),light,"RiposteTell");return IncomingResult.Guarded;
            }
            bool counterHit=counter.Consume(1,seconds,onBeat);
            Health=Math.Max(0,Health-baseDamage-(counterHit?2:0));onBossHealthChanged.Invoke(Health);
            if(Health==0){CancelMove();Enter(Mode.Dead,0,die,"Defeated");return IncomingResult.Defeated;}
            poise=Math.Min(8,poise+poiseGain);
            if(poise>=8&&state!=Mode.Volley&&state!=Mode.Hop&&poiseGain>0){
                poise=pressure=0;cadence.MotifStep=0;CancelMove();Enter(Mode.Broken,2*BeatLength,broken,"PoiseBroken");return IncomingResult.PoiseBroken;}
            if(state==Mode.Guard){state=Mode.Idle;Pose(recoil);}
            if(counterHit)Signal("CounterHit");
            if(ordinaryLight){
                if(seconds-lastAirHit>2*BeatLength)airHits=0;
                lastAirHit=seconds;if(++airHits==3){airHits=0;airRounds=Math.Min(3,airRounds+1);}
                if(!perfect&&!protectedHit){
                    if(seconds-lastPressure>6*BeatLength)pressure=0;
                    lastPressure=seconds;pressure++;
                    if(state==Mode.Idle&&pressure>=3&&target)RespondToPressure();}
            }else airHits=0;
            return IncomingResult.Damaged;
        }
    }
}
