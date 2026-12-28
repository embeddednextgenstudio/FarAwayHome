Shader "FarAwayHome/Mission3/LunarApproach"
{
    Properties { _MainTex ("Lunar albedo", 2D) = "white" {} }
    SubShader
    {
        Cull Off ZTest Always ZWrite Off
        Pass
        {
            CGPROGRAM
            #pragma vertex vert_img
            #pragma fragment frag
            #include "UnityCG.cginc"
            sampler2D _MainTex;
            float _Elapsed, _Aspect;

            float hash(float2 p)
            {
                float3 q = frac(p.xyx * float3(.1031,.1030,.0973));
                q += dot(q, q.yzx + 33.33);
                return frac((q.x + q.y) * q.z);
            }

            // Oblique plan view. Sweep the wings and bank the formation together.
            float3 flyby(float3 scene, float2 p, float bank)
            {
                p.y -= p.x * bank;
                p.y *= 1.4 + abs(bank);
                float x = p.x, y = abs(p.y);
                float aa = max(fwidth(x), fwidth(y));
                float wing = max(max(x + 1.13*y - .51, -x - .62 + .18*y), y-.88);
                float hull = max(max(x + 3.8*y - 1, -x-.74), y-.28);
                float nacelle = max(abs(y-.255)-.091, abs(x+.24)-.58);
                float skin = min(hull,min(wing,nacelle));
                float edge = 1-smoothstep(0,aa,skin);
                float3 alloy = float3(.064,.094,.133) * (p.y>0 ? 1.6 : .54);
                if (wing<0 && frac((x+1.13*y)*7)<.065) alloy *= .3;
                if (y>.65 && y<.74) alloy = float3(.48,.12,.028);
                if (hull<0) alloy = float3(.16,.21,.26)*(.35+1.5*saturate(1-y*5));
                if (length(float2((x-.29)*.34,y))<.096) alloy=float3(.013,.05,.083);
                if (nacelle<0) alloy=float3(.08,.11,.15)*(1.3-abs(y-.255)*10);
                alloy += float3(.98,.77,.53)*(1-smoothstep(0,aa*1.6,abs(skin)))*saturate(x+.6);
                float jet = max(0,-x-.81);
                float glow = exp(-jet*2.9-abs(y-.255)*(16+18*jet))*smoothstep(.72,.83,-x);
                return lerp(scene,alloy,edge)+float3(.28,.79,1.35)*glow;
            }

            half4 frag(v2f_img input) : SV_Target
            {
                float2 uv = input.uv;
                float2 screen = (uv - .5) * float2(_Aspect,1);
                float2 grid = (screen + float2(_Elapsed * .002,0)) * 65;
                float seed = hash(floor(grid));
                float star = step(.93,seed) * (1-smoothstep(0,.085,length(frac(grid)-.5)));
                half3 sky = half3(.002,.005,.012) + star * seed * .65;
                float approach = 1-exp(-.045*_Elapsed);
                float2 p = (screen - float2(.23*_Aspect,.03)) / (.31 + .38*approach);
                float r = length(p);
                float3 n = float3(p, sqrt(saturate(1-dot(p,p))));
                float2 map = float2(.5 + atan2(n.x,n.z)/6.283185 + .001*_Elapsed,
                                    .5 + asin(clamp(n.y,-1,1))/3.141593);
                half3 rock = tex2D(_MainTex, map).rgb;
                float light = saturate(dot(n,normalize(float3(-.84,.5,.24))));
                half3 moon = rock * (.055 + 2.2 * light) * half3(.81,.91,1);
                float edge = max(fwidth(r),.0001);
                float3 scene = lerp(moon,sky,smoothstep(1-edge,1+edge,r));
                float t = _Elapsed;
                float2 pos = float2(_Aspect*(-.14+.24*sin(.137*t-.85)), .108+.044*sin(.31*t));
                float bank = .14+.16*cos(.32*t);
                float scale = .116+.033*cos(.245*t);
                float2 q = (screen-pos)/scale;
                scene = flyby(scene,(q+float2(1.81,1.06+.13*cos(.4*t)))*1.62,bank);
                scene = flyby(scene,(q+float2(1.39,-1.34+.1*sin(.5*t)))*1.86,bank);
                scene = flyby(scene,q,bank);
                float shade = (1-smoothstep(-.25,.04,screen.y))*(1-smoothstep(.02,.31,uv.x-.5));
                return half4(scene*(1-.89*shade),1);
            }
            ENDCG
        }
    }
}
