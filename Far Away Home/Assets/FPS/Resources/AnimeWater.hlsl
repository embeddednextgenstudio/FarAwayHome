#ifndef FAH_ANIME_WATER
#define FAH_ANIME_WATER
half3 FAHAnimeWater(float2 world, float depth, half3 shallow, half3 deep, half3 background,
    half3 normal, half3 view, half3 lightColor, half spec, half wake, bool lake)
{
    half tintBand = .42 * smoothstep(.17,.37,depth) + .58 * smoothstep(1.25,2.1,depth);
    half3 seaGlass = lerp(shallow,half3(.065,.44,.43),.28);
    half3 blue = lerp(deep,half3(.018,.13,.24),.34);
    half3 tint = lerp(seaGlass,blue,tintBand);
    half matte = smoothstep(.27,.36,1 - abs(dot(view,normal)));
    tint = lerp(tint,half3(.105,.29,.37),matte * (lake ? .47 : .23));

    float time = _Time.y;
    float bends = sin(dot(world,float2(.47,-.31)) - time * .54);
    float strokes = sin(dot(world,float2(.24,1.21)) + bends * 1.02 - time * .79);
    float gaps = sin(dot(world,float2(1.07,-.36)) + bends * .7 + time * .31);
    float edge = max(.014,fwidth(strokes));
    half ink = smoothstep(.90-edge,.96+edge,strokes) * smoothstep(.05,.50,gaps);
    half sparkle = ink * (1 - smoothstep(4,7,depth)) * (.15 + saturate(lightColor.g)*.42);
    half shore = 1 - smoothstep(.05,lake ? .43 : .20,depth);
    half foam = saturate(shore * (.54 + gaps*.18) + wake);
    half3 water = lerp(tint,background,lake ? .12 : .27);
    water += sparkle * half3(.18,.37,.38) + spec * lightColor * .19;
    return lerp(water,half3(.63,.84,.81),foam * .72);
}
#endif
