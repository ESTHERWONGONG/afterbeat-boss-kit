using System.Collections.Generic;
using UnityEngine;

namespace MidnightMusicRoom
{
    public sealed partial class CombatImpactPresentation
    {
        Mesh directionalSparks;
        void PrepareDirectionalSparks() => directionalSparks=MakeDirectionalSparkMesh();
        internal static Mesh MakeDirectionalSparkMesh()
        {
            var vertices=new List<Vector3>();var colors=new List<Color>();var triangles=new List<int>();
            float[] angles={-76,-47,-23,-3,21,48,79,151,215};
            float[] lengths={.46f,.72f,1.06f,1.38f,1.12f,.75f,.49f,.29f,.34f};
            for(int i=0;i<angles.Length;i++)
            {
                float a=angles[i]*Mathf.Deg2Rad;var d=new Vector3(Mathf.Cos(a),Mathf.Sin(a),0);
                var n=new Vector3(-d.y,d.x,0);float size=lengths[i],width=(i==3?.029f:.018f);
                // Fine outer feather, then a sharp thin core. All splinters originate at contact.
                for(int layer=1;layer>=0;layer--)
                {
                    float w=width*(layer==1?2.6f:1),opacity=layer==1?.13f:1;
                    int first=vertices.Count;Vector3 root=d*.022f, shoulder=d*(size*.25f), tip=d*size;
                    vertices.Add(root);vertices.Add(shoulder+n*w);vertices.Add(tip);vertices.Add(shoulder-n*w);
                    colors.Add(new Color(1,1,1,opacity*.85f));colors.Add(new Color(1,1,1,opacity));
                    colors.Add(new Color(1,1,1,opacity*.06f));colors.Add(new Color(1,1,1,opacity));
                    triangles.Add(first);triangles.Add(first+1);triangles.Add(first+2);
                    triangles.Add(first);triangles.Add(first+2);triangles.Add(first+3);
                }
            }
            var mesh=new Mesh{name="WarmGoldContactSplinters"};mesh.SetVertices(vertices);
            mesh.SetColors(colors);mesh.SetTriangles(triangles,0);
            mesh.uv=new Vector2[vertices.Count];mesh.RecalculateBounds();return mesh;
        }
        void EmitDirectionalSparks(Vector3 point,Vector3 incoming,float modelScale,bool heavy,bool accentHit,float gain=1)
        {
            if(!directionalSparks)return;
            // Existing transparent HDR ink and depth testing keep these in the lit game world.
            float size=modelScale*(accentHit?.64f:heavy?.55f:.36f);
            Emit(point,incoming,size,accentHit?.18f:heavy?.15f:.115f,
                new Color(2.10f,1.40f,.41f,accentHit?.94f:heavy?.88f:.78f),directionalSparks,gain);
        }
        void DisposeDirectionalSparks(){if(directionalSparks)Destroy(directionalSparks);}
    }
}
