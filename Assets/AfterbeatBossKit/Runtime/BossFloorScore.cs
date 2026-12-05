using UnityEngine;
using UnityEngine.Rendering;
namespace Afterbeat.BossKit
{
    internal sealed class BossFloorScore : MonoBehaviour
    {
        MeshRenderer face;
        Mesh quad;
        Material material;
        MaterialPropertyBlock props;
        float phase;
        static readonly int Score = Shader.PropertyToID("_Score"), Footprint = Shader.PropertyToID("_Footprint"), ThreatTint = Shader.PropertyToID("_ThreatTint");
        internal void Build(){
            var shader = Resources.Load<Shader>("AfterbeatBossKit/Score/EnemyAttackScore");
            if (!shader) throw new System.InvalidOperationException("The attack score ground shader is missing.");
            material = new Material(shader) { name = "CopperAttackScore_" + 2 };
            string scoreName="BellScore";
            var engraving=Resources.Load<Texture2D>("AfterbeatBossKit/Score/"+scoreName);
            if(!engraving)throw new System.InvalidOperationException("Missing ground score: "+scoreName);
            material.SetTexture("_Engraving",engraving);
            quad = new Mesh { name = "AttackScoreGroundCard" };
            const float half = 1.13f;
            quad.vertices = new[] {new Vector3(-half,0,-half),new Vector3(-half,0,half),
                new Vector3(half,0,half),new Vector3(half,0,-half)};
            quad.uv = new[] {Vector2.zero, Vector2.up, Vector2.one, Vector2.right};
            quad.triangles = new[] {0,1,2,0,2,3};
            quad.RecalculateBounds();
            var card = new GameObject("AttackScore_Ink",typeof(MeshFilter),typeof(MeshRenderer));
            card.transform.SetParent(transform,false);
            card.GetComponent<MeshFilter>().sharedMesh=quad;
            face=card.GetComponent<MeshRenderer>();
            face.sharedMaterial=material;
            face.shadowCastingMode=ShadowCastingMode.Off;
            face.receiveShadows=false;
            face.enabled=false;
            props=new MaterialPropertyBlock();

        }
        internal void Show(Vector3 point, float radius, float progress, float beatPhase){
            transform.position=point+Vector3.up*.035f;
            transform.rotation=Quaternion.identity;
            transform.localScale=new Vector3(radius,1,radius);
            phase=beatPhase;
            DrawLandingCircle(face,progress);
        }
        internal void Hide(){if(face)face.enabled=false;}
        internal static readonly Color RedThreat=new Color(1.95f,.16f,.06f,1);

        internal void DrawLandingCircle(MeshRenderer marker,float progress)
        {
            Paint(marker,Mathf.Clamp01(progress),0,true,0,RedThreat);
        }

        void Paint(MeshRenderer renderer,float progress,float angle,bool radial,float halfAngle,Color tint)
        {
            props.SetVector(Score,new Vector4(progress,Mathf.Exp(-Mathf.Clamp01(phase)*7),2,angle));
            props.SetVector(Footprint,new Vector4(radial?0:1,halfAngle,0,0));
            props.SetColor(ThreatTint,tint);
            renderer.SetPropertyBlock(props);
            renderer.enabled=true;
        }


        void OnDestroy(){if(material)Destroy(material);if(quad)Destroy(quad);}
    }
}