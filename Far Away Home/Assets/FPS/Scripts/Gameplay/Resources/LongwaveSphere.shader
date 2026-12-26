Shader "Far Away Home/Longwave Sphere"
{
    Properties
    {
        [Enum(Happy,0,Sad,1,Crying,2,Snow,3)] _Mood("Expression", Float) = 0
        _Brightness("Screen brightness", Range(.1,2)) = 1
        _Pitch("LED rows", Range(100,480)) = 320
    }
    SubShader
    {
        Tags { "RenderPipeline"="UniversalPipeline" "RenderType"="Opaque" }
        Pass
        {
            Name "LED exterior"
            Tags { "LightMode"="UniversalForwardOnly" }
            HLSLPROGRAM
            #pragma target 3.5
            #pragma vertex Vert
            #pragma fragment Frag
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Core.hlsl"
            #include "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Lighting.hlsl"
            #include_with_pragmas "Packages/com.unity.render-pipelines.universal/ShaderLibrary/Fog.hlsl"

            CBUFFER_START(UnityPerMaterial)
            float _Mood, _Brightness, _Pitch;
            CBUFFER_END

            struct Varyings
            {
                float4 positionCS : SV_POSITION;
                float3 radial : TEXCOORD0;
                float3 world : TEXCOORD1;
                float fog : TEXCOORD2;
            };

            Varyings Vert(float3 position : POSITION)
            {
                Varyings o;
                o.radial = position;
                o.world = TransformObjectToWorld(position);
                o.positionCS = TransformWorldToHClip(o.world);
                o.fog = ComputeFogFactor(o.positionCS.z);
                return o;
            }

            float Mask(float distance)
            {
                float aa = max(fwidth(distance),.001);
                return 1-smoothstep(-aa,aa,distance);
            }

            float Oval(float2 p, float2 size)
            {
                return Mask(length(p/size)-1);
            }

            float Stroke(float2 p,float2 start,float2 end,float radius)
            {
                float2 d = end-start;
                return Mask(length(p-start-d*saturate(dot(p-start,d)/dot(d,d)))-radius);
            }

            float3 Face(float2 p)
            {
                bool sad = _Mood==1 || _Mood==2;
                bool crying = _Mood==2;
                bool snow = _Mood==3;
                float3 ink = float3(.014,.019,.027);
                float3 gold = lerp(float3(.82,.36,.027),float3(1,.76,.14),saturate(p.y*.75+.55));
                float3 color = sad ? lerp(float3(.55,.28,.08),float3(.88,.64,.18),saturate(.6+p.y)) : gold;
                if (snow) color = lerp(gold,float3(.48,.79,1),smoothstep(.35,.85,p.y));
                float signX = p.x<0 ? -1 : 1;
                float2 eye = float2(abs(p.x)-.295,p.y-.12);
                float blink = smoothstep(.99,.9995,cos(_Time.y*1.09));
                float eyeHeight = lerp(.18,.022,blink);
                float2 gaze = float2(.025*sin(_Time.y*.76)*signX,sad?-.025:.014);
                float white = Oval(eye,float2(.151,eyeHeight));
                float3 sclera = lerp(float3(.54,.63,.74),float3(.97,.98,1),saturate(.88-eye.y*2));
                color = lerp(color,sclera,white);
                float2 pupil = eye-gaze;
                float iris = Oval(pupil,float2(.097,.107))*white;
                float3 irisColor = lerp(float3(.045,.15,.23),ink,saturate(.57+pupil.y*5));
                color = lerp(color,irisColor,iris);
                color = lerp(color,ink,Oval(pupil,float2(.074,.084))*white);
                color = lerp(color,1.15,Oval(pupil-float2(-.028*signX,.043),.021.xx)*iris);
                float brow = Stroke(eye,float2(-.135,sad?.305:.245),float2(.134,sad?.205:.26),.023);
                color = lerp(color,ink,brow);
                float cheek = exp(-dot(float2(abs(p.x)-.49,p.y+.105),float2(abs(p.x)-.49,p.y+.105))*95);
                color = lerp(color,float3(1,.25,.13),cheek*(sad?.12:.28));

                float2 mouth = float2(p.x,p.y+.208);
                float curve = sad ? .025-1.6*mouth.x*mouth.x : -.075+1.65*mouth.x*mouth.x;
                float smile = Mask(length(float2(max(0,abs(mouth.x)-.216),mouth.y-curve))-.023);
                color = lerp(color,ink,crying?0:smile);
                if (crying)
                {
                    float2 tear = float2(abs(p.x)-.295,p.y+.05);
                    float stream = Mask(abs(tear.x)-.052)*smoothstep(-.57,-.5,tear.y)*(1-smoothstep(.03,.07,tear.y));
                    float drop = Oval(tear+float2(0,.09+frac(_Time.y*.53+signX*.13)*.45),float2(.072,.11));
                    color = lerp(color,float3(.04,.58,1.4),max(stream,drop));
                    color = lerp(color,float3(.7,1,1.6),stream*Mask(abs(tear.x+.02)-.009));
                    color = lerp(color,ink,Oval(float2(p.x,p.y+.29),float2(.14,.11)));
                }
                if (snow)
                {
                    float2 snowUV = p*5.2+float2(.23*sin(_Time.y),_Time.y*.52);
                    float2 cell = floor(snowUV);
                    float2 dotPos = frac(snowUV)-.5;
                    float flake = Mask(length(dotPos)-.073)*step(.48,frac(dot(cell,float2(.17,.69))));
                    color = lerp(color,float3(1.3,1.4,1.5),flake*smoothstep(.55,.77,length(p)));
                }
                return color;
            }

            half4 Frag(Varyings i) : SV_Target
            {
                float3 n = normalize(i.radial);
                float3 camera = TransformWorldToObject(GetCameraPositionWS());
                float3 front = normalize(float3(camera.x,max(camera.y,-length(camera.xz)*.42),camera.z)+float3(0,0,.001));
                float3 right = normalize(cross(float3(0,1,0),front)+float3(.0001,0,0));
                float3 up = cross(front,right);
                float2 p = float2(dot(n,right),dot(n,up));
                float3 face = Face(p);
                float visible = smoothstep(.14,.55,dot(n,front));
                float3 screen = lerp(float3(.85,.51,.06),face,visible);
                // The LEDs follow the shell, independent of the orientation of the face.
                float longitude = atan2(n.x,n.z)*.15915494;
                float latitude = asin(clamp(n.y,-1,1))*.31830989;
                float2 grid = float2(longitude*_Pitch*2,latitude*_Pitch);
                float2 cell = frac(grid)-.5;
                float footprint = max(length(ddx(grid)),length(ddy(grid)));
                // Fade the LED mask before the individual emitters become subpixel.
                float resolved = 1-smoothstep(.22,.62,footprint);
                float dotMask = 1-smoothstep(.27,.49,length(cell));
                float leds = 1+resolved*(dotMask-.45)*.44;
                float2 panel = grid/12;
                float2 edge = abs(frac(panel+.5)-.5);
                float seam = 1-smoothstep(.008,.045,min(edge.x,edge.y));
                float panelVariation = frac(52.982*frac(dot(floor(panel),float2(.06711,.005837))));
                float panelFade = 1-smoothstep(.045,.18,footprint/12);
                float3 worldNormal = TransformObjectToWorldNormal(n);
                Light sun = GetMainLight();
                float3 view = GetWorldSpaceNormalizeViewDir(i.world);
                float3 reflection = GlossyEnvironmentReflection(reflect(-view,worldNormal),i.world,.34,1);
                float fresnel = pow(1-saturate(dot(worldNormal,view)),3);
                float sunFacing = saturate(dot(worldNormal,sun.direction));
                float spec = pow(saturate(dot(worldNormal,normalize(sun.direction+view))),155);
                float shade = .44+.25*sunFacing+.25*saturate(worldNormal.y+.5);
                float3 color = screen*leds*shade*_Brightness;
                color *= lerp(.74,1,smoothstep(-1,-.58,n.y));
                color *= 1+panelFade*((panelVariation-.5)*.032-.095*seam);
                color += min(reflection,1.2)*(.06+.31*fresnel);
                color += sun.color*spec*.22;
                return half4(MixFog(color,i.fog),1);
            }
            ENDHLSL
        }
        UsePass "Universal Render Pipeline/Lit/ShadowCaster"
        UsePass "Universal Render Pipeline/Lit/DepthOnly"
        UsePass "Universal Render Pipeline/Lit/DepthNormals"
    }
}
