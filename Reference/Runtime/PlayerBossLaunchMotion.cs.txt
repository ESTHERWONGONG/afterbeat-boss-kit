using System;
using UnityEngine;
namespace MidnightMusicRoom
{
    /// <summary>Only physical root motion; native Receiving An Uppercut remains the sole skeleton pose.</summary>
    public sealed class PlayerBossLaunchMotion
    {
        readonly CharacterController body;
        Vector3 direction,start;
        float started,duration,distance,height,groundRootY,previousRequested,lastSample;
        public bool Active {get;private set;}
        public bool WallBlocked {get;private set;}
        public float ActualPlanarDistance {get;private set;}
        public float PeakRootHeight {get;private set;}
        public float RequestedDistance=>distance;
        public Vector3 Direction=>direction;
        public PlayerBossLaunchMotion(CharacterController controller){body=controller??throw new ArgumentNullException(nameof(controller));}
        public void Begin(float now,Vector3 away,float metres,float seconds=.8f,float arcHeight=.7f)
        {
            away.y=0;if(away.sqrMagnitude<.0001f)away=Vector3.back;
            direction=away.normalized;start=body.transform.position;started=lastSample=now;duration=Mathf.Max(.2f,seconds);
            distance=Mathf.Max(0,metres);height=Mathf.Clamp(arcHeight,.1f,.8f);groundRootY=start.y;
            if(Physics.Raycast(start+Vector3.up*.15f,Vector3.down,out var floor,5,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))groundRootY=floor.point.y+body.skinWidth;
            previousRequested=ActualPlanarDistance=PeakRootHeight=0;WallBlocked=false;Active=true;
        }
        public bool Tick(float now)
        {
            if(!Active||!body.enabled)return false;
            if(now<lastSample){Reset();return false;}lastSample=now;
            float p=Mathf.Clamp01((now-started)/duration);float requested=distance*p;
            float horizontal=WallBlocked?0:requested-previousRequested;previousRequested=requested;
            float desiredY=groundRootY+4*height*p*(1-p);
            var flags=body.Move(direction*horizontal+Vector3.up*(desiredY-body.transform.position.y));
            if(horizontal>.00001f&&(flags&CollisionFlags.Sides)!=0)WallBlocked=true;
            ActualPlanarDistance=Mathf.Max(ActualPlanarDistance,Vector3.Dot(body.transform.position-start,direction));
            PeakRootHeight=Mathf.Max(PeakRootHeight,body.transform.position.y-groundRootY);
            if(p>=1){body.Move(Vector3.down*.06f);Active=false;}return Active;
        }
        public void Reset(){Active=false;WallBlocked=false;previousRequested=0;}
    }
}
