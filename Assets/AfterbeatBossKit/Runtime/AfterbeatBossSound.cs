using UnityEngine;

namespace Afterbeat.BossKit
{
    [DisallowMultipleComponent]
    public sealed class AfterbeatBossSound : MonoBehaviour
    {
        public AudioClip phaseBell;
        AfterbeatBoss boss;
        AudioSource voice;
        AudioClip stone, wood, bell, perfect, release;
        void Awake(){
            var child=new GameObject("Boss impact audio");child.transform.SetParent(transform,false);
            voice=child.AddComponent<AudioSource>();voice.playOnAwake=false;
            stone=RhythmContactTones.StoneLanding();wood=RhythmContactTones.DryWood();
            bell=RhythmContactTones.Bell(false);perfect=RhythmContactTones.Bell(true);release=RhythmContactTones.PoiseRelease();
        }
        void OnEnable(){boss=GetComponent<AfterbeatBoss>();if(boss)boss.Cue+=Play;}
        void OnDisable(){if(boss)boss.Cue-=Play;if(voice)voice.Stop();}
        void OnDestroy(){
            if(voice)Destroy(voice.gameObject);
            foreach(var clip in new[]{stone,wood,bell,perfect,release})if(clip)Destroy(clip);
        }
        void Play(string cue){
            AudioClip clip=null;float volume=.65f;
            if(cue=="SlamImpact"||cue=="RushWallBrake")clip=stone;
            else if(cue=="PoiseBroken")clip=release;
            else if(cue=="PhaseTwo")clip=phaseBell?phaseBell:bell;
            else if(cue.EndsWith("_PerfectParry"))clip=perfect;
            else if(cue=="GuardContact"||cue.EndsWith("_Blocked"))clip=bell;
            else if(cue=="WhiffRecovery"||cue=="VolleyLand"){clip=wood;volume=.25f;}
            if(clip)voice.PlayOneShot(clip,volume);
        }
    }
}
