Shader "Far Away Home/Lake Waves"
{
    Properties
    {
        _Shallow("Shallow water",Color)=(0.05,0.30,0.34,0.65)
        _Amplitude("Wave strength",Float)=1
        _Lake("Lake center and radii",Vector)=(1450,0,105,75)
        _Deep("Deep water",Color)=(0.015,0.09,0.14,0.85)
        _Turquoise("Shallow turquoise",Color)=(0.10,0.55,0.55,1)
        _Abyss("Open water",Color)=(0.02,0.19,0.30,1)
        _Clarity("Visible depth in metres",Range(0.3,8))=2.2
        _Ripple("Ripple strength",Range(0,1))=0.35
        _Foam("Shore foam",Range(0,1.5))=1
        _Sand("Pale sand colour",Color)=(0.80,0.66,0.45,1)
        _PaleSand("Pale sand amount",Range(0,1))=0.8
    }
    SubShader
    {
        Tags{"RenderPipeline"="UniversalPipeline" "RenderType"="Transparent" "Queue"="Transparent"}
        HLSLINCLUDE
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareOpaqueTexture.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/DeclareDepthTexture.hlsl"
                        TEXTURE2D(_Mirror);
            SAMPLER(sampler_Mirror);
            CBUFFER_START(UnityPerMaterial)
            float4x4 _MirrorVP;
            float _Live;
            half4 _Shallow;half4 _Deep;float4 _Lake;float _Amplitude;float4 _Wake0,_Wake1,_Wake2,_Wake3;half4 _Turquoise,_Abyss;float _Clarity,_Ripple,_Foam;half4 _Sand;float _PaleSand;
            CBUFFER_END
            struct A {float4 positionOS:POSITION;};
            struct V {float4 positionCS:SV_POSITION;float3 positionWS:TEXCOORD0;half fog:TEXCOORD1;};
            float Noise(float2 p)
            {
                float2 i=floor(p),f=frac(p);f=f*f*(3-2*f);
                float4 h=frac(sin(float4(dot(i,float2(127.1,311.7)),dot(i+float2(1,0),float2(127.1,311.7)),dot(i+float2(0,1),float2(127.1,311.7)),dot(i+1,float2(127.1,311.7))))*43758.5453);
                return lerp(lerp(h.x,h.y,f.x),lerp(h.z,h.w,f.x),f.y);
            }
            float Fade(float2 p){return 1-smoothstep(.82,1,length((p-_Lake.xy)/_Lake.zw));}
            float Height(float2 p){float t=_Time.y;return Fade(p)*_Amplitude*(sin(dot(p,float2(.94,.342))*.314159-t*1.080)*.28+sin(dot(p,float2(-.6,.8))*.571199-t*1.456)*.16+sin(dot(p,float2(.242,.9703))*1.256637-t*2.159)*.08);}
            float Wake(float2 p,float4 w){float2 d=float2(sin(w.z),cos(w.z));float2 q=p-w.xy;float behind=-dot(q,d);float side=abs(dot(q,float2(d.y,-d.x)));float wakeEdge=abs(side-behind*.21);return w.w*saturate(1-wakeEdge/.32)*smoothstep(0,.8,behind)*(1-smoothstep(7,14,behind));}
            float Ripples(float2 p)
            {
                float t=_Time.y;
                return Noise(p*.55+float2(t*.22,t*.13))*.55+Noise(p*1.4+float2(-t*.31,t*.27))*.30+Noise(p*3.7+float2(t*.45,-t*.52))*.15;
            }
            V Vert(A a)
            {
                V o;
                o.positionWS=TransformObjectToWorld(a.positionOS.xyz);
                float2 p=o.positionWS.xz;
                float swash=sin(_Time.y*.9+Noise(p*.08)*6.28)*.06+sin(_Time.y*1.7+p.x*.21+p.y*.17)*.02;
                o.positionWS.y+=Height(p)+swash*(1-Fade(p));
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            float3 SceneWorld(float2 uv)
            {
                float d=SampleSceneDepth(uv);
                #if !UNITY_REVERSED_Z
                d=lerp(UNITY_NEAR_CLIP_VALUE,1,d);
                #endif
                return ComputeWorldSpacePosition(uv,d,UNITY_MATRIX_I_VP);
            }
            // Keeps the ground's own light and shadow, but swaps rust for pale sand.
            half3 Beach(half3 ground)
            {
                half lum=dot(ground,half3(.2126,.7152,.0722));
                half rust=smoothstep(1.4,2.3,ground.r/(ground.b+.002)); // leaves feet, docks and hulls alone
                return lerp(ground,_Sand.rgb*saturate(lum*3.2),_PaleSand*rust);
            }
            half4 Frag(V i):SV_Target
            {
                float2 p=i.positionWS.xz;
                float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
                float3 toEye=_WorldSpaceCameraPos-i.positionWS;
                float3 view=normalize(toEye);
                float distanceFade=saturate(1-length(toEye)/140);

                // Large waves plus small moving ripples, calmer far away to avoid shimmer.
                float3 n=float3(Height(p-float2(.2,0))-Height(p+float2(.2,0)),.4,Height(p-float2(0,.2))-Height(p+float2(0,.2)));
                n=normalize(n);
                float r=Ripples(p);
                n.xz+=float2(r-Ripples(p+float2(.12,0)),r-Ripples(p+float2(0,.12)))*(_Ripple*7)*(.2+.8*distanceFade);
                n=normalize(n);

                float depth=max(0,i.positionWS.y-SceneWorld(uv).y);
                float2 bent=clamp(uv+n.xz*.03*saturate(depth),.002,.998);
                if(SceneWorld(bent).y>i.positionWS.y)bent=uv; // never refract things above the water
                half3 bed=SampleSceneColor(bent);
                bed=lerp(Beach(bed),bed,smoothstep(.4,1.4,depth));

                // Light is absorbed with depth: clear, then turquoise, then deep blue.
                half3 water=lerp(_Turquoise.rgb,_Abyss.rgb,saturate((depth-_Clarity*.5)/(_Clarity*2)));
                Light light=GetMainLight();
                half sun=saturate(light.direction.y*.8+.35);
                water*=sun*light.color+SampleSH(float3(0,1,0))*.35;
                half3 color=lerp(bed*lerp(half3(1,1,1),half3(.6,.93,.9),saturate(depth*2)),water,1-exp(-depth*2.2/_Clarity));

                float fresnel=.02+.98*pow(1-saturate(dot(n,view)),5);
                float3 bounce=reflect(-view,n);bounce.y=abs(bounce.y);
                half3 sky=GlossyEnvironmentReflection(bounce,.08,1);
                sky=lerp(sky,dot(sky,half3(.2126,.7152,.0722))*half3(.8,.95,1.1),.7);
                if (_Live > .5)
                {
                    float4 clip = mul(_MirrorVP,float4(i.positionWS,1));
                    float2 mirrorUV = clip.xy/max(.001,clip.w)*.5+.5+n.xz*.032;
                    float2 edge = saturate(min(mirrorUV,1-mirrorUV)*24);
                    sky = lerp(sky,SAMPLE_TEXTURE2D(_Mirror,sampler_Mirror,mirrorUV).rgb,edge.x*edge.y*.85);
                }
                color=lerp(color,sky,saturate(fresnel));

                float glint=pow(saturate(dot(n,SafeNormalize(light.direction+view))),350);
                color+=light.color*glint*2.5;

                // Foam: a ragged lip at the waterline and thin bands washing towards shore.
                float churn=Noise(p*2.6+_Time.y*.35)*.6+Noise(p*7-_Time.y*.5)*.4;
                float lip=1-smoothstep(.006,.016+churn*.03,depth);
                float bubbles=lerp(.75,smoothstep(.25,.65,Noise(p*24+churn*3+_Time.y*.4)),saturate(1-length(toEye)/25));
                float band=smoothstep(.9,.99,sin(depth*30+_Time.y*1.8+Noise(p*.45)*5));
                float bands=band*(1-smoothstep(.05,.3,depth))*smoothstep(.35,.7,churn);
                float wake=saturate(Wake(p,_Wake0)+Wake(p,_Wake1)+Wake(p,_Wake2)+Wake(p,_Wake3))*smoothstep(.25,.7,churn+.2);
                float foam=saturate((lip*(.5+churn*.5)+bands*.6)*(.35+.75*bubbles)*_Foam+wake);
                half3 white=half3(.85,.89,.9)*(sun*light.color+SampleSH(float3(0,1,0))*.5);
                color=lerp(color,white,foam);

                color=MixFog(color,i.fog);
                return half4(color,smoothstep(0,.012,depth));
            }
            
            V VertBeach(A a)
            {
                V o;
                o.positionWS=TransformObjectToWorld(a.positionOS.xyz);
                o.positionWS.y+=.45; // a cover just above the sand, used to repaint what is under it
                o.positionCS=TransformWorldToHClip(o.positionWS);
                o.fog=ComputeFogFactor(o.positionCS.z);
                return o;
            }
            half4 FragBeach(V i):SV_Target
            {
                float2 uv=GetNormalizedScreenSpaceUV(i.positionCS);
                float3 ground=SceneWorld(uv);
                float level=i.positionWS.y-.45;
                float h=ground.y-level;
                if(h<0||h>.36)discard;
                float radius=length((ground.xz-_Lake.xy)/_Lake.zw);
                float fade=(1-smoothstep(.22,.36,h))*(1-smoothstep(.965,.998,radius));

                half3 color=Beach(SampleSceneColor(uv));
                float edge=.07+Noise(ground.xz*.8)*.06+sin(_Time.y*.9)*.015;
                float wet=1-smoothstep(edge*.6,edge,h);
                float3 view=normalize(_WorldSpaceCameraPos-ground);
                half3 sheen=GlossyEnvironmentReflection(reflect(-view,float3(0,1,0)),.25,1);
                sheen=lerp(sheen,dot(sheen,half3(.2126,.7152,.0722)).xxx,.6);
                color=lerp(color,color*.55+sheen*(.04+.5*pow(1-saturate(view.y),5)),wet);
                return half4(MixFog(color,i.fog),fade);
            }
        ENDHLSL
        Pass
        {
            Tags{"LightMode"="SRPDefaultUnlit"}
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex VertBeach
            #pragma fragment FragBeach
            #pragma multi_compile_fog
            ENDHLSL
        }
        Pass
        {
            Tags{"LightMode"="UniversalForward"}
            Blend SrcAlpha OneMinusSrcAlpha
            ZWrite Off
            Cull Off
            HLSLPROGRAM
            #pragma vertex Vert
            #pragma fragment Frag
            #pragma multi_compile_fog
            ENDHLSL
        }
    }
}
