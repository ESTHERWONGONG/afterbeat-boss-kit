using UnityEngine;

namespace Afterbeat.BossKit
{
    public sealed class BossRushLanePresentation : MonoBehaviour
    {
        // The transparent PNG has side rails 673 pixels apart and a 2007-pixel long engraving.
        // Its pivot is centered on that engraving, and the arrows point toward the bottom.
        const float RailSpan = 673f / 762f;
        const float EngravedLength = 2007f / 2064f;
        SpriteRenderer lane;
        public bool Visible => lane && lane.enabled;

        public static BossRushLanePresentation Create(Transform owner)
        {
            var root=new GameObject("BossRush_GoldenScoreLane");
            root.transform.SetParent(owner,false);
            var result=root.AddComponent<BossRushLanePresentation>();
            result.lane=root.AddComponent<SpriteRenderer>();
            result.lane.sprite=Resources.Load<Sprite>("AfterbeatBossKit/BossRush/GoldenArrowLane");
            if(!result.lane.sprite)throw new System.InvalidOperationException("Missing golden arrow rush warning.");
            result.Hide();
            return result;
        }

        public void Show(Vector3 start,Vector3 direction,float distance,float halfWidth,float progress,float phase)
        {
            direction=Vector3.ProjectOnPlane(direction,Vector3.up).normalized;
            if(direction.sqrMagnitude<.001f){Hide();return;}
            transform.SetPositionAndRotation(start+direction*(distance*.5f)+Vector3.up*.04f,
                Quaternion.LookRotation(Vector3.down,-direction));
            Vector2 artSize=lane.sprite.rect.size/lane.sprite.pixelsPerUnit;
            transform.localScale=new Vector3(2*halfWidth/(artSize.x*RailSpan),
                (distance+2*halfWidth)/(artSize.y*EngravedLength),1);
            float pulse=progress>=.5f?1:Mathf.Exp(-Mathf.Clamp01(phase)*8);
            lane.color=new Color(1,1,1,.76f+.17f*Mathf.Clamp01(progress)+.07f*pulse);
            lane.enabled=true;
        }

        public void Hide(){if(lane)lane.enabled=false;}
        void OnDisable(){Hide();}
    }
}
