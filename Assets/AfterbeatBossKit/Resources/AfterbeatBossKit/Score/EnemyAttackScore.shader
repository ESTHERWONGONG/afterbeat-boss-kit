Shader "AfterbeatBossKit/EnemyAttackScore"
{
    Properties
    {
        _Engraving ("Impact score (copper, brass, blue, scattered light)", 2D) = "black" {}
        _Score ("Approach, downbeat, instrument, bearing", Vector) = (0,0,0,0)
        _Footprint ("Sector enabled, half angle radians", Vector) = (0,0,0,0)
        _ThreatTint ("Blockable gold / unblockable red", Color) = (1.6,1.02,.28,1)
    }
    SubShader
    {
        Tags { "RenderType"="Transparent" "Queue"="Transparent+2" "RenderPipeline"="UniversalPipeline" }
        Pass
        {
            Name "InstrumentWarningFilament"
            Tags { "LightMode"="SRPDefaultUnlit" }
            ZWrite Off ZTest LEqual Cull Off Blend One OneMinusSrcAlpha
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            struct Attributes { float4 positionOS : POSITION; float2 uv : TEXCOORD0; };
            struct Varyings { float4 positionCS : SV_POSITION; float2 uv : TEXCOORD0; };
            TEXTURE2D(_Engraving); SAMPLER(sampler_Engraving);
            CBUFFER_START(UnityPerMaterial)
                float4 _Score;
                float4 _Footprint;
                float4 _ThreatTint;
            CBUFFER_END
            Varyings Vert(Attributes i)
            {
                Varyings o;
                o.positionCS=TransformObjectToHClip(i.positionOS.xyz);
                o.uv=i.uv;
                return o;
            }
            float movingHead(float angle,float centre)
            {
                float d=frac(angle-centre+.5)-.5;
                float nose=max(d,0)/.017;
                float tail=min(d,0)/.055;
                return exp(-nose*nose-tail*tail);
            }
            half4 Frag(Varyings i) : SV_Target
            {
                float2 p=(i.uv-.5)*2.26;
                float radius=length(p);
                // Rotate the print in its own plane, leaving both the true centre and outer radius fixed.
                float s,c; sincos(_Score.w*TWO_PI,s,c);
                float2 aligned=float2(c*p.x-s*p.y,s*p.x+c*p.y);
                half4 mark=SAMPLE_TEXTURE2D(_Engraving,sampler_Engraving,aligned/2.26+.5);
                float t=saturate(_Score.x);
                float peak=smoothstep(.69,.92,t);
                float release=1;
                float power=(.81+.44*t+.76*peak+.10*_Score.y)*release;
                float angle=atan2(aligned.x,aligned.y)/TWO_PI;
                float head=.08+.76*t;
                float heads=movingHead(angle,head)+.8*movingHead(angle,head+.5);
                // Sample a slightly larger radius to put the simulated floor reflection inside the danger edge.
                float2 offset=aligned*min((radius+.039)/max(radius,.001),1.35);
                half scatter=SAMPLE_TEXTURE2D(_Engraving,sampler_Engraving,offset/2.26+.5).a;
                float reflectBand=(radius<1?1:0)*exp(-pow((radius-.947)/.087,2));
                half aura=(mark.a*.96+scatter*reflectBand*.83)*(.65+.50*t)*release;
                half copper=mark.r*power;
                half gold=mark.g*(.95+.68*peak)*release;
                half enamel=mark.b*.77*release;
                half sparkle=heads*(max(mark.r,mark.g*.88)+mark.a*.29)*(.92+.86*peak)*release;
                half3 rgb=half3(2.15,.55,.19)*copper+half3(2.04,1.34,.57)*gold
                    +half3(.30,.71,.94)*enamel+half3(1.16,.28,.105)*aura+half3(2.97,1.90,.87)*sparkle;
                // The painted outer border and angle are the same mathematical footprint used by damage.
                float arcAngle=abs(atan2(aligned.x,aligned.y));
                float sector=_Footprint.x>.5?1-smoothstep(_Footprint.y-.025,_Footprint.y,arcAngle):1;
                float spoke=_Footprint.x>.5?exp(-pow((arcAngle-_Footprint.y+.012)/.012,2))*smoothstep(.10,.22,radius):0;
                float outline=exp(-pow((radius-.985)/.012,2))*.46;
                half edge=(1-smoothstep(.989,1,radius))*sector;
                half filament=(spoke+outline)*(.60+.54*t+.26*_Score.y);
                rgb+=half3(2.1,1.55,.76)*filament;
                // Instrument engraving controls detail; attack affordance owns the hue.
                // Mixed blue/gold/copper channels must not disguise an unblockable strike.
                rgb=_ThreatTint.rgb*min(1.25,max(rgb.r,max(rgb.g,rgb.b))*.48);
                half alpha=saturate(.92*copper+.93*gold+.87*enamel+.41*aura+.36*sparkle+filament*.72)*edge;
                rgb*=edge;
                return half4(rgb,alpha);
            }
            ENDHLSL
        }
    }
}
