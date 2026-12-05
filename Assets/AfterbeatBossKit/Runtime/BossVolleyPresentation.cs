using UnityEngine;

namespace Afterbeat.BossKit
{
    // All three zones share one combat impact. The later blades and sparks are visual only.
    internal sealed class BossVolleyPresentation : MonoBehaviour
    {
        const int BladesPerZone = 3;
        SpriteRenderer[] rings, blades, trails, sparks;

        internal void Initialize(int zones, float radius)
        {
            Sprite ring=Load("01_Brass_Perimeter"), blade=Load("02_Butterfly_Dart");
            Sprite trail=Load("03_Candle_Trail"), spark=Load("04_Impact_Sparks");
            rings=new SpriteRenderer[zones];
            blades=new SpriteRenderer[zones*BladesPerZone];
            trails=new SpriteRenderer[blades.Length];
            sparks=new SpriteRenderer[blades.Length];
            for(int i=0;i<zones;i++)
            {
                rings[i]=AddSprite(ring,0);
                rings[i].transform.rotation=Quaternion.Euler(90,0,0);
                rings[i].transform.localScale=Vector3.one*radius;
            }
            for(int i=0;i<blades.Length;i++)
            {
                blades[i]=AddSprite(blade,2);
                trails[i]=AddSprite(trail,1);
                sparks[i]=AddSprite(spark,3);
            }
        }

        static Sprite Load(string name)
        {
            var sprite=Resources.Load<Sprite>("AfterbeatBossKit/BossVolley/"+name);
            if(!sprite)throw new System.InvalidOperationException("Missing volley sprite "+name);
            return sprite;
        }

        SpriteRenderer AddSprite(Sprite sprite,int order)
        {
            var renderer=new GameObject(sprite.name).AddComponent<SpriteRenderer>();
            renderer.transform.SetParent(transform,false);
            renderer.sprite=sprite;
            renderer.sortingOrder=order;
            renderer.enabled=false;
            return renderer;
        }

        internal void Draw(float age, bool[] visible, Vector3[] centres, Vector3[] sources, float radius, Camera camera)
        {
            for(int zone=0;zone<rings.Length;zone++)
            {
                var ring=rings[zone];
                ring.transform.position=centres[zone];
                ring.enabled=visible[zone] && age<3.36f;
                if(ring.enabled)ring.color=new Color(1,1,1,1-Mathf.InverseLerp(3,3.36f,age));
                for(int batch=0;batch<BladesPerZone;batch++)
                {
                    int index=zone*BladesPerZone+batch;
                    float release=2+batch*.16f;
                    float impact=3+batch*.08f;
                    bool flying=visible[zone] && age>=release && age<impact;
                    blades[index].enabled=trails[index].enabled=flying;
                    sparks[index].enabled=visible[zone] && age>=impact && age<impact+.44f;
                    if(!flying && !sparks[index].enabled)continue;
                    Vector3 offset=batch==0 ? Vector3.zero :
                        Quaternion.AngleAxis(zone*51+batch*151,Vector3.up)*Vector3.forward*(radius*.56f);
                    Vector3 contact=centres[zone]+offset;
                    if(flying)
                    {
                        float t=Mathf.InverseLerp(release,impact,age);
                        Vector3 tip=Vector3.Lerp(sources[zone],contact,t*(.62f+.38f*t));
                        Vector3 up=(sources[zone]-contact).normalized;
                        Vector3 normal=Vector3.ProjectOnPlane(tip-camera.transform.position,up);
                        if(normal.sqrMagnitude<.0001f)normal=Vector3.ProjectOnPlane(camera.transform.up,up);
                        Quaternion rotation=Quaternion.LookRotation(normal,up);
                        blades[index].transform.SetPositionAndRotation(tip,rotation);
                        trails[index].transform.SetPositionAndRotation(tip+up*.91f,rotation);
                        trails[index].transform.localScale=new Vector3(1,.6f+.55f*t,1);
                    }
                    else
                    {
                        float t=Mathf.InverseLerp(impact,impact+.44f,age);
                        var spark=sparks[index];
                        spark.transform.SetPositionAndRotation(contact,camera.transform.rotation);
                        spark.transform.localScale=Vector3.one*Mathf.Lerp(.62f,1.16f,t);
                        spark.color=new Color(1,1,1,1-t);
                    }
                }
            }
        }

        void OnDisable()
        {
            if(rings==null)return;
            foreach(var ring in rings)ring.enabled=false;
            for(int i=0;i<blades.Length;i++)
                blades[i].enabled=trails[i].enabled=sparks[i].enabled=false;
        }
    }
}
