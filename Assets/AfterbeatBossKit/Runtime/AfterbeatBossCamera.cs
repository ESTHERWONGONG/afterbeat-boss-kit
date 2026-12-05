using UnityEngine;

namespace Afterbeat.BossKit
{
    [DefaultExecutionOrder(20000), DisallowMultipleComponent, RequireComponent(typeof(Camera))]
    public sealed class AfterbeatBossCamera : MonoBehaviour
    {
        public AfterbeatBoss boss;
        [Range(0,1)] public float framing = 1, impact = 1;
        Camera view;
        bool applied;
        Vector3 basePosition, finalPosition;
        Quaternion baseRotation, finalRotation;
        float baseFov, finalFov, weight;
        void Awake(){view=GetComponent<Camera>();}
        void Update(){Restore();}
        void OnDisable(){Restore();weight=0;}
        void Restore(){
            if(!applied||!view)return;
            if((transform.localPosition-finalPosition).sqrMagnitude<.0000001f)transform.localPosition=basePosition;
            if(Quaternion.Angle(transform.localRotation,finalRotation)<.001f)transform.localRotation=baseRotation;
            if(Mathf.Abs(view.fieldOfView-finalFov)<.0001f)view.fieldOfView=baseFov;
            applied=false;
        }
        void LateUpdate(){
            Restore();
            if(!boss||!boss.isActiveAndEnabled||!boss.target||!boss.Impact)return;
            float desired=Mathf.Max(boss.PhaseShotWeight,boss.AirShotWeight,boss.TellShotWeight);
            weight=Mathf.MoveTowards(weight,desired,Time.deltaTime*4);
            basePosition=transform.localPosition;baseRotation=transform.localRotation;baseFov=view.fieldOfView;
            Vector3 focus=boss.ShotFocus-transform.position;
            if(weight>0 && focus.sqrMagnitude>.01f && Vector3.Cross(Vector3.up,focus).sqrMagnitude>.0001f)
                transform.rotation=Quaternion.RotateTowards(transform.rotation,Quaternion.LookRotation(focus,Vector3.up),weight*12*framing);
            if(!view.orthographic)view.fieldOfView=Mathf.Clamp(baseFov+5*weight*framing,1,179);
            transform.position+=transform.rotation*(boss.Impact.CameraLocalPositionOffset*impact);
            transform.rotation*=Quaternion.Euler(boss.Impact.CameraLocalEulerOffset*impact);
            finalPosition=transform.localPosition;finalRotation=transform.localRotation;finalFov=view.fieldOfView;applied=true;
        }
    }
}
