using System;
using UnityEngine;

namespace Afterbeat.BossKit
{
    internal static class RhythmContactTones
    {
        const int Rate=44100;
        internal static AudioClip DryWood()
        {
            const float seconds=.09f;var pcm=new float[Mathf.CeilToInt(Rate*seconds)];
            var noise=new System.Random(731);float previous=0;
            for(int i=0;i<pcm.Length;i++)
            {
                float t=i/(float)Rate,fresh=(float)noise.NextDouble()*2-1,click=fresh-previous;previous=fresh;
                double body=Math.Sin(2*Math.PI*226*t)*Math.Exp(-t*72)+.30*Math.Sin(2*Math.PI*613*t)*Math.Exp(-t*102);
                pcm[i]=(float)(body*.46+click*.095*Math.Exp(-t*220))*Edge(t,seconds,.0012f,.009f);
            }
            return Clip("DryWood_NoRhythmReward",pcm);
        }
        internal static AudioClip StoneLanding()
        {
            const float seconds=.22f;
            var pcm=new float[Mathf.CeilToInt(Rate*seconds)];
            var grit=new System.Random(218);
            double phase=0;
            for(int i=0;i<pcm.Length;i++)
            {
                float t=i/(float)Rate;
                phase+=2*Math.PI*(64+78*Math.Exp(-t*31))/Rate;
                double thud=(Math.Sin(phase)+.32*Math.Sin(2*phase))*Math.Exp(-t*21);
                double gritAttack=(2*grit.NextDouble()-1)*Math.Exp(-t*155);
                pcm[i]=(float)(.55*thud+.18*gritAttack)*Edge(t,seconds,.002f,.02f);
            }
            return Clip("Boss_StoneLanding",pcm);
        }
        internal static AudioClip PoiseRelease()
        {
            const float seconds = .17f;
            var pcm = new float[Mathf.CeilToInt(Rate * seconds)];
            var noise = new System.Random(1049);
            double phase = 0;
            for (int i = 0; i < pcm.Length; i++)
            {
                float t = i / (float)Rate;
                // Two ratchet teeth release before a short, falling metal resonance.
                double tooth = Math.Exp(-t * 230) + .65 * Math.Exp(-Math.Abs(t - .029) * 225);
                double click = (noise.NextDouble() * 2 - 1) * tooth;
                phase += 2 * Math.PI * (260 + 330 * Math.Exp(-t * 30)) / Rate;
                double ring = (Math.Sin(phase) + .34 * Math.Sin(phase * 2.71)) * Math.Exp(-t * 25);
                pcm[i] = (float)(.31 * click + .38 * ring) * Edge(t, seconds, .001f, .014f);
            }
            return Clip("Boss_PoiseRelease", pcm);
        }

        internal static AudioClip Bell(bool perfect)
        {
            float seconds=perfect?.145f:.12f;var pcm=new float[Mathf.CeilToInt(Rate*seconds)];
            for(int i=0;i<pcm.Length;i++)
            {
                float t=i/(float)Rate;double hz=783.99;
                double bell=Math.Sin(2*Math.PI*hz*t)*Math.Exp(-t*32)+
                    .35*Math.Sin(2*Math.PI*hz*2.01*t)*Math.Exp(-t*48)+
                    .18*Math.Sin(2*Math.PI*hz*2.76*t)*Math.Exp(-t*61)+
                    .09*Math.Sin(2*Math.PI*hz*4.08*t)*Math.Exp(-t*90);
                if(perfect)bell+=.40*Math.Sin(2*Math.PI*hz*1.5*t)*Math.Exp(-t*34)+
                    .12*Math.Sin(2*Math.PI*hz*3*t)*Math.Exp(-t*53);
                // Bright short brass and a perfect fifth change timbre, rather than just gain.
                pcm[i]=(float)(bell*(perfect?.32:.39))*Edge(t,seconds,.0015f,.014f);
            }
            return Clip(perfect?"Perfect_BrassFifth":"OnBeat_BrassBell",pcm);
        }
        static float Edge(float t,float duration,float attack,float release)=>Mathf.Clamp01(t/attack)*Mathf.Clamp01((duration-t)/release);
        static AudioClip Clip(string name,float[] pcm)
        {
            // Explicit endpoint silence prevents a hard cut even when the last sample rounds up.
            if(pcm.Length>0)pcm[0]=pcm[pcm.Length-1]=0;
            var clip=AudioClip.Create(name,pcm.Length,1,Rate,false);clip.SetData(pcm,0);return clip;
        }
    }
}
