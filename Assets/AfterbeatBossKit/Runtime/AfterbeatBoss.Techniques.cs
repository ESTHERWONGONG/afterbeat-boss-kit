using System;
using UnityEngine;

namespace Afterbeat.BossKit
{
    public sealed partial class AfterbeatBoss
    {
        const float AirHeight=2.45f,AirTravel=4.6f,NoteRadius=.95f;
        Transform warningRoot;BossFloorScore circle;BossRushLanePresentation lane;BossVolleyPresentation blades;
        readonly Vector3[] centres=new Vector3[3],sources=new Vector3[3];
        readonly bool[] visible=new bool[3];
        bool marked,released,resolved,locked;
        double markedAt,releasedAt,liftAt;
        float rushLength,rushTravel;
        Vector3 groundStart,groundEnd;
        void BuildWarnings(){
            warningRoot=new GameObject("Afterbeat boss ground warnings").transform;
            var floorCard=new GameObject("Bell score");floorCard.transform.SetParent(warningRoot,false);
            circle=floorCard.AddComponent<BossFloorScore>();circle.Build();
            lane=BossRushLanePresentation.Create(warningRoot);
            var art=new GameObject("Aerial volley");art.transform.SetParent(warningRoot,false);
            blades=art.AddComponent<BossVolleyPresentation>();blades.Initialize(3,NoteRadius);art.SetActive(false);
        }
        void OnDestroy(){if(warningRoot)Destroy(warningRoot.gameObject);}
        float FootOffset=>body.center.y-body.height*.5f;
        bool Ground(Vector3 root,out Vector3 point){
            var foot=root+Vector3.up*FootOffset;
            if(Physics.Raycast(foot+Vector3.up*.65f,Vector3.down,out var hit,1.45f,floors,QueryTriggerInteraction.Ignore)&&hit.normal.y>.8f){
                point=hit.point;return true;}
            point=foot;return false;
        }
        bool ClearLine(Vector3 from,Vector3 to){
            Vector3 up=Vector3.up*(FootOffset+body.height*.55f);
            return !Physics.Linecast(from+up,to+up,obstacles,QueryTriggerInteraction.Ignore);
        }
        bool ClearBody(Vector3 root,Vector3 delta){
            float radius=body.radius*.94f,half=Mathf.Max(0,body.height*.5f-radius);
            Vector3 centre=root+transform.rotation*body.center;
            return delta.sqrMagnitude<.000001f || !Physics.CapsuleCast(centre+Vector3.up*half,centre-Vector3.up*half,
                radius,delta.normalized,out _,delta.magnitude,obstacles,QueryTriggerInteraction.Ignore);
        }
        void RestoreVisual(){
            if(pivotMoved && presentationPivot)presentationPivot.localPosition=restPivot;
            pivotMoved=false;
        }
        void CancelMove(){
            RestoreVisual();
            if((state==Mode.Volley||state==Mode.Hop)&&body && body.enabled){
                var p=transform.position;float max=Mathf.Max(1,AirHeight+2);
                if(Physics.Raycast(p+Vector3.up*(FootOffset+.2f),Vector3.down,out var below,max,floors,QueryTriggerInteraction.Ignore))
                    body.Move(Vector3.up*(below.point.y-FootOffset-transform.position.y));}
            timeline.Cancel();if(circle)circle.Hide();if(lane)lane.Hide();if(blades)blades.gameObject.SetActive(false);
            if(Impact)Impact.ResetPresentation();
        }
        void ShowSlam(float p){Ground(origin,out var point);circle.Show(point,slamRadius,p,BeatPhase);}
        void TickSlam(){
            if(!timeline.ImpactConsumed)ShowSlam(Mathf.Clamp01((float)((seconds-timeline.StartTime)/(timeline.ImpactTime-timeline.StartTime))));
            // The source animation's contact pose is sampled on the same beat as damage, even at a different BPM.
            bool authored=false;
            if(model&&model.runtimeAnimatorController&&!string.IsNullOrEmpty(slam)){
                int id=Animator.StringToHash(model.GetLayerName(0)+"."+slam);
                if(model.HasState(0,id)){
                    authored=true;
                    float n=seconds<=timeline.ImpactTime?
                        Mathf.Lerp(0,slamContactNormalized,Mathf.InverseLerp(0,(float)(timeline.ImpactTime-timeline.StartTime),(float)(seconds-timeline.StartTime))):
                        Mathf.Lerp(slamContactNormalized,1,Mathf.InverseLerp(0,(float)(timeline.EndTime-timeline.ImpactTime),(float)(seconds-timeline.ImpactTime)));
                    model.Play(id,0,n);}
            }
            if(!authored && presentationPivot && presentationPivot!=transform && presentationPivot.IsChildOf(transform)){
                float p=Mathf.InverseLerp((float)timeline.StartTime,(float)timeline.ImpactTime,(float)seconds);
                float lift=Mathf.SmoothStep(0,1,p/.48f)*(1-Mathf.SmoothStep(0,1,(p-.58f)/.42f));
                presentationPivot.localPosition=restPivot+presentationPivot.parent.InverseTransformVector(Vector3.up*2.45f*lift);
                pivotMoved=true;
            }
            var events=timeline.Tick(seconds);
            if((events&BossSlamEvents.Impact)!=0){
                RestoreVisual();circle.Hide();Ground(origin,out var p);Impact.Trigger(p,slamRadius,1,timeline.Sequence*7919);Signal("SlamImpact");
                if(state!=Mode.Slam)return;
                if(Flat(target.position-p).magnitude<=slamRadius&&Mathf.Abs(target.position.y-origin.y)<body.height&&ClearLine(origin,target.position))
                    Contact(Technique.Slam,p,false);
                if(state!=Mode.Slam)return;
                MajorEnded(BossMove.Slam);
            }
            if((events&BossSlamEvents.Finished)!=0){state=Mode.Idle;Pose(idle);Signal("SlamRecovered");}
        }
        void DrawLane(float p){
            Ground(transform.position,out var ground);
            lane.Show(ground,direction,Mathf.Max(0,rushLength-rushTravel),body.radius+targetRadius+.18f,p,BeatPhase);
        }
        void TickRush(){
            if(state==Mode.RushTell){
                if(seconds<ends-BeatLength){var v=Flat(target.position-origin);
                    if(v.sqrMagnitude>.001f)direction=v.normalized;
                    rushLength=Mathf.Clamp(v.magnitude+.6f,1.8f,5.5f);}
                else if(!locked){locked=true;Signal("RushLocked");}
                transform.rotation=Quaternion.LookRotation(direction);DrawLane(Mathf.Clamp01((float)((seconds-started)/(ends-started))));
                if(seconds<ends)return;
                Enter(Mode.Rush,BeatLength,rush,"RushStart");
            }
            Vector3 previous=transform.position;
            float desired=rushLength*Mathf.Clamp01((float)((seconds-started)/BeatLength));
            var flags=body.Move(direction*Mathf.Max(0,desired-rushTravel));rushTravel=desired;
            Vector3 path=Flat(transform.position-previous),relative=Flat(target.position-previous);
            float t=path.sqrMagnitude<.000001f?0:Mathf.Clamp01(Vector3.Dot(relative,path)/path.sqrMagnitude);
            bool touched=(relative-path*t).magnitude<=body.radius+targetRadius+.18f &&
                Mathf.Abs(target.position.y-transform.position.y)<body.height && ClearLine(previous+path*t,target.position);
            bool wall=(flags&CollisionFlags.Sides)!=0 && !touched;
            DrawLane(1);
            if(!touched&&!wall&&seconds<ends)return;
            lane.Hide();
            if(touched){Contact(Technique.Rush,transform.position,true);if(state!=Mode.Rush)return;}
            else cadence.EndReason=BossAttackEndReason.Miss;
            MajorEnded(BossMove.Rush);Recover(3,wall?"RushWallBrake":touched?"RushContactRecovery":"RushOvershoot");
        }
        static Vector3 AirPosition(Vector3 from,Vector3 to,float age){
            float height=Mathf.SmoothStep(0,1,age)*Mathf.SmoothStep(0,1,4-age);
            return Vector3.Lerp(from,to,Mathf.SmoothStep(0,1,age/4))+Vector3.up*(height*AirHeight);
        }
        bool BeginAir(bool high){
            origin=transform.position;Vector3 away=Flat(origin-target.position).normalized;
            if(away.sqrMagnitude<.001f)return false;
            if(!Ground(origin,out groundStart))return false;
            foreach(float angle in new[]{32f,-32f,80f,-80f}){
                var end=origin+Quaternion.AngleAxis(angle,Vector3.up)*away*(high?AirTravel:2f);
                if(!Ground(end,out var floor)||Mathf.Abs(floor.y-groundStart.y)>.3f)continue;
                end.y=origin.y+floor.y-groundStart.y;
                Vector3 prev=origin;bool clear=true;
                for(int i=1;i<=8;i++){float p=i/8f;
                    var next=high?AirPosition(origin,end,p*4):Vector3.Lerp(origin,end,p)+Vector3.up*(4*p*(1-p)*.34f);
                    if(!ClearBody(prev,next-prev)){clear=false;break;}prev=next;}
                if(!clear)continue;
                destination=end;groundEnd=floor;marked=released=resolved=false;
                liftAt=(Beat+1)*BeatLength;if(liftAt-seconds<BeatLength*.65)liftAt+=BeatLength;
                if(!high)liftAt=seconds;
                if(high){airReady=(int)Math.Round(liftAt/BeatLength)+4+24;airHits=airRounds=0;blades.gameObject.SetActive(true);}
                hopReady=Beat+8;cadence.MotifStep=0;pressure=0;
                Enter(high?Mode.Volley:Mode.Hop,(liftAt-seconds)+(high?4:1)*BeatLength,high?volley:landing,high?"VolleyTell":"Hop");
                if(high)circle.Show(groundEnd,body.radius,0,BeatPhase);return true;
            }
            return false;
        }
        void TickAir(){
            bool high=state==Mode.Volley;
            float age=(float)((seconds-liftAt)/BeatLength);
            if(high)circle.Show(groundEnd,body.radius,(age+1)/5,BeatPhase);
            if(age<0)return;
            float p=Mathf.Clamp01(age);var next=high?AirPosition(origin,destination,age):
                Vector3.Lerp(origin,destination,p)+Vector3.up*(4*p*(1-p)*.34f);
            var flags=body.Move(next-transform.position);
            if((flags&(CollisionFlags.Sides|CollisionFlags.Above))!=0&&(next-transform.position).sqrMagnitude>.04f){
                CancelMove();Recover(1,"AirInterrupted");return;}
            if(high){
                if(age>=1&&!marked){
                    Vector3 axis=Flat(origin-target.position).normalized;if(axis.sqrMagnitude<.001f)axis=transform.forward;
                    for(int i=0;i<3;i++){
                        Vector3 mark=target.position+axis*((i-1)*2.15f);
                        visible[i]=Ground(mark,out centres[i])&&ClearLine(transform.position,mark);centres[i]+=Vector3.up*.045f;}
                    markedAt=seconds;marked=true;Signal("VolleyMarked");
                }
                if(age>=2&&!released){
                    for(int i=0;i<3;i++){
                        sources[i]=transform.position+Vector3.up*(FootOffset+body.height*.75f)+transform.right*((i-1)*.22f);
                        visible[i]&=!Physics.Linecast(sources[i],centres[i],obstacles,QueryTriggerInteraction.Ignore);}
                    releasedAt=seconds;released=true;Signal("VolleyReleased");}
                if(marked&&battleCamera)blades.Draw(age,visible,centres,sources,.95f,battleCamera);
                if(age>=3&&!resolved){
                    resolved=true;Signal("VolleyImpact");
                    if(seconds-markedAt>=1.5*BeatLength&&seconds-releasedAt>=.55*BeatLength)
                        for(int i=0;i<3;i++)if(visible[i]&&Flat(target.position-centres[i]).sqrMagnitude<=.95f*.95f&&
                            Mathf.Abs(target.position.y-centres[i].y)<body.height&&ClearLine(centres[i],target.position)){
                            Contact(Technique.Volley,centres[i],false);break;}
                    if(state!=Mode.Volley)return;
                }
            }
            if(age<(high?4:1))return;
            circle.Hide();blades.gameObject.SetActive(false);hopReady=Beat+8;
            if(high)cadence.MajorReadyBeat=Beat+10;
            Recover(high?2:1,high?"VolleyLand":"HopLand");
        }
        public float PhaseShotWeight {
            get{if(state!=Mode.Phase)return 0;
                float age=(float)((seconds-started)/BeatLength);
                return Mathf.SmoothStep(0,1,age/.75f)*Mathf.SmoothStep(0,1,(1.75f-age)/.75f);}
        }
        public float AirShotWeight=>state==Mode.Volley?1:0;
        public float TellShotWeight=>state==Mode.Slam&&!timeline.ImpactConsumed?1:state==Mode.RushTell?.65f:0;
        static readonly HumanBodyBones[] FramingBones={HumanBodyBones.Head,HumanBodyBones.LeftHand,HumanBodyBones.RightHand};
        public Vector3 ShotFocus{
            get{var boss=transform.position+Vector3.up*(FootOffset+body.height*.8f);
                if(state==Mode.Slam && !timeline.ImpactConsumed){
                    boss.y=transform.position.y+FootOffset+body.height*1.7f;
                    if(model && model.avatar && model.avatar.isValid && model.isHuman){
                        foreach(var bone in FramingBones){
                            Transform tip=model.GetBoneTransform(bone);if(tip)boss.y=Mathf.Max(boss.y,tip.position.y+.5f);
                        }
                    }
                }
                if(state==Mode.Volley)return Vector3.Lerp(target.position+Vector3.up,groundEnd+Vector3.up,.55f);
                return Vector3.Lerp(target.position+Vector3.up,boss,.62f);}
        }
    }
}
