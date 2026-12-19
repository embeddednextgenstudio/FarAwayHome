#ifndef FAH_LIVING_SKY_INCLUDED
#define FAH_LIVING_SKY_INCLUDED

float FAHSkyHash(float2 p)
{
    p = frac(p * float2(.1031, .11369));
    p += dot(p, p.yx + 19.19);
    return frac(p.x * p.y);
}

float FAHSkyNoise(float2 p)
{
    float2 i = floor(p);
    float2 f = frac(p);
    f = f * f * (3.0 - 2.0 * f);
    return lerp(lerp(FAHSkyHash(i), FAHSkyHash(i + float2(1,0)), f.x),
        lerp(FAHSkyHash(i + float2(0,1)), FAHSkyHash(i + 1), f.x), f.y);
}

float FAHCloudNoise(float2 p)
{
    return .52 * FAHSkyNoise(p) + .25 * FAHSkyNoise(p * 2.03 + 11.7) +
        .13 * FAHSkyNoise(p * 4.12 - 4.8) + .065 * FAHSkyNoise(p * 8.19) +
        .035 * FAHSkyNoise(p * 16.4 + 8.5);
}

float3 FAHLivingSky(float3 ray, float3 sunDirection, float daylight, float twilight,
    float overcast, float dust, float snow, float lightning, float earth)
{
    ray = normalize(ray);
    sunDirection = normalize(sunDirection);
    float altitude = saturate(ray.y);
    float horizonAmount = 1 - smoothstep(.015,.43,altitude);
    float3 horizon = lerp(float3(.60,.42,.29),float3(.65,.72,.76),earth);
    float3 zenith = lerp(float3(.18,.30,.42),float3(.13,.29,.45),earth);
    horizon = lerp(horizon,float3(.91,.42,.19),twilight * .72);
    zenith = lerp(zenith,float3(.29,.25,.32),twilight * .48);
    float3 daySky = lerp(zenith,horizon,horizonAmount);
    // Low cloud replaces the warm horizon with cool atmospheric scattering;
    // snow fronts are brighter and whiter than the slate-grey thunderclouds.
    float3 wetHorizon = lerp(float3(.29,.34,.39),float3(.61,.65,.68),snow);
    float3 wetZenith = lerp(float3(.075,.105,.15),float3(.38,.45,.52),snow);
    daySky = lerp(daySky,lerp(wetZenith,wetHorizon,horizonAmount),saturate(overcast * 1.18));
    float3 nightSky = lerp(float3(.009,.015,.031),float3(.075,.085,.12),horizonAmount);
    float3 sky = lerp(nightSky, daySky, daylight);

    // Two wind-driven cloud decks with lit edges and denser, darker undersides.
    float2 wind = _Time.y * float2(.018,.009) * lerp(1,3.8,overcast);
    float2 uv = ray.xz / max(.19, ray.y + .22) * 1.9 + wind + float2(14.2,6.1);
    float density = FAHCloudNoise(uv);
    float edge = FAHCloudNoise(uv + normalize(sunDirection.xz + .001) * .17);
    float cutoff = lerp(.62,.33,overcast);
    float cloud = smoothstep(cutoff - .055,cutoff + .12,density) * smoothstep(.015,.15,altitude);
    float litEdge = saturate((density - edge) * 4.5 + .31);
    float3 whiteCloud = lerp(float3(.32,.38,.43),float3(.96,.91,.80),litEdge);
    whiteCloud = lerp(whiteCloud,float3(.89,.50,.29),twilight * .43);
    float3 stormCloud = lerp(float3(.09,.115,.145),float3(.36,.39,.42),litEdge);
    stormCloud = lerp(stormCloud,float3(.48,.54,.59) * (.8 + litEdge * .2),snow);
    float3 cloudColor = lerp(whiteCloud,stormCloud,overcast);
    float3 nightCloud = lerp(float3(.015,.022,.039),float3(.075,.09,.13),litEdge);
    sky = lerp(sky,lerp(nightCloud,cloudColor,daylight),cloud * lerp(.86,.99,overcast));
    float highCloud = smoothstep(.58,.75,FAHCloudNoise(uv * .52 - wind * .55 + 42)) *
        smoothstep(.14,.37,altitude) * (1 - overcast) * .30;
    sky = lerp(sky,lerp(float3(.03,.04,.06),float3(.69,.73,.75),daylight),highCloud);

    float sunDot = saturate(dot(ray,sunDirection));
    float sunlight = pow(sunDot,18) * .18 + smoothstep(.99935,.99970,sunDot) * 1.8;
    sky += float3(1,.82,.59) * sunlight * daylight * (1-cloud*.93) * (1-overcast*.85);

    // The night remains visibly separate even when cloud cover is high.
    float2 starUV = float2(atan2(ray.z,ray.x) * 73, asin(clamp(ray.y,-1,1)) * 94);
    float seed = FAHSkyHash(floor(starUV));
    float star = step(.993,seed) * (1-smoothstep(.03,.20,length(frac(starUV)-.5)));
    sky += star * float3(.63,.72,.95) * (1-daylight) * (1-cloud) * smoothstep(.01,.17,altitude);
    float3 moon = normalize(float3(-sunDirection.x,abs(sunDirection.y)*.65+.24,-sunDirection.z));
    float moonDot = saturate(dot(ray,moon));
    sky += float3(.59,.66,.74) * (smoothstep(.9988,.9993,moonDot)*.66 + pow(moonDot,90)*.045) * (1-daylight) * (1-cloud);

    float3 dustColor = lerp(float3(.23,.18,.16),float3(.55,.35,.23),horizonAmount);
    sky = lerp(sky,dustColor * lerp(.20,1,daylight),dust*.82);
    sky += float3(.42,.54,.79) * lightning * (.07 + cloud*.38);
    return max(0,sky);
}
#endif
