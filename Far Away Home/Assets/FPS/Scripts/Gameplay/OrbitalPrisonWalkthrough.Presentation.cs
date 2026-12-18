using System.Collections.Generic;
using System.Collections;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class OrbitalPrisonWalkthrough
    {
        readonly List<Renderer> guidance = new();
        Material guidanceMaterial, securityMetal, securityGlass;
        MaterialPropertyBlock guidanceProperties;
        Material satelliteSolar, satelliteHull;

        void BuildPrisonGuidance()
        {
            guidanceMaterial = PrisonMaterial("Animated directional guidance", new Color(.15f,.7f,1f), true);
            guidanceProperties = new MaterialPropertyBlock();
            var paths = new[] {
                new[]{new Vector3(.55f,0,-23),new Vector3(.55f,0,9),new Vector3(.55f,0,19),new Vector3(.55f,-4,32.2f),new Vector3(.55f,-4,46.5f)},
                new[]{new Vector3(3.75f,0,10.5f),new Vector3(3.75f,4,20.5f),new Vector3(3.75f,4,21.75f),new Vector3(6.7f,4,21.75f),new Vector3(6.7f,4,34.15f)}
            };
            foreach(var path in paths)for(int i=1;i<path.Length;i++)
            {
                Vector3 delta=path[i]-path[i-1];
                int count=Mathf.Max(1,Mathf.CeilToInt(delta.magnitude/.85f));
                for(int n=0;n<count;n++)
                {
                    Vector3 local=Vector3.Lerp(path[i-1],path[i],(n+.5f)/count);
                    Vector3 world=PrisonPoint(local);
                    if(CityStreet.LocalGround(prisonObjects,world,.38f,.55f,out var floor)) local.y=floor.y-missionOrigin.y;
                    var strip=PrisonShape(prisonObjects,"Addressable deck lighting",PrimitiveType.Cube,
                        local+Vector3.up*.034f,new Vector3(.10f,.022f,.62f),guidanceMaterial);
                    strip.rotation=Quaternion.LookRotation(delta.normalized);
                    guidance.Add(strip.GetComponent<Renderer>());
                }
            }
        }

        void TickPrisonGuidance()
        {
            if(guidanceProperties==null || !prisonObjects)return;
            bool rescue=extractionReady;
            bool alarm=Time.time<alarmUntil;
            float time=Time.unscaledTime;
            foreach(var segment in guidance)
            {
                if(!segment)continue;
                float coordinate=segment.transform.position.z-missionOrigin.z;
                float wave=Mathf.Pow(.5f+.5f*Mathf.Sin(coordinate*.47f+(rescue?3.5f:-2.2f)*time),3f);
                Color color=rescue?new Color(.12f,.85f,.55f):alarm?new Color(1f,.09f,.035f):new Color(.08f,.52f,1f);
                float intensity=alarm?1.9f+wave*3.1f:.3f+wave*(rescue?3.8f:1.75f);
                guidanceProperties.SetColor("_BaseColor",color*.65f);
                guidanceProperties.SetColor("_EmissionColor",color*intensity);
                segment.SetPropertyBlock(guidanceProperties);
            }
        }

        void DisposePrisonGuidance()
        {
            if(guidanceMaterial)Destroy(guidanceMaterial);
            if(securityMetal)Destroy(securityMetal);
            if(securityGlass)Destroy(securityGlass);
            if(satelliteSolar)Destroy(satelliteSolar);
            if(satelliteHull)Destroy(satelliteHull);
        }

        void BuildOrbitalTraffic(Transform stage, Transform earth, Transform moon, bool distantOnly=false)
        {
            if(!satelliteSolar)
            {
                satelliteSolar=PrisonMaterial("Orbital photovoltaic glass",new Color(.06f,.19f,.43f));
                satelliteHull=PrisonMaterial("Orbital satellite alloy",new Color(.70f,.75f,.78f));
            }
            var fighter=PlayerJet.LoadPrefab();
            int slot=0;
            foreach(var planet in new[]{earth,moon})
            {
                if(!planet)continue;
                float planetRadius=planet.lossyScale.x*.5f;
                for(int i=0;i<(distantOnly?2:5);i++)
                {
                    var satellite=PrisonObject("Orbital communications satellite",stage,Vector3.zero);
                    float scale=Mathf.Max(.22f,planetRadius*.022f);
                    PrisonShape(satellite,"Satellite core",PrimitiveType.Cube,Vector3.zero,new Vector3(.65f,.5f,.95f)*scale,satelliteHull);
                    foreach(float side in new[]{-1f,1f})
                    {
                        PrisonShape(satellite,"Solar array",PrimitiveType.Cube,Vector3.right*side*scale,
                            new Vector3(1.38f,.06f,.78f)*scale,satelliteSolar);
                        for(int cell=0;cell<3;cell++)
                            PrisonShape(satellite,"Array divider",PrimitiveType.Cube,new Vector3(side*scale,.04f*scale,(cell-1)*.23f*scale),
                                new Vector3(1.36f,.023f,.015f)*scale,satelliteHull);
                    }
                    satellite.gameObject.AddComponent<PrisonOrbitalTraffic>().Bind(planet,planetRadius*(1.16f+i*.055f),slot++*1.41f,4f+i*1.4f,18f+i*21f,0f);
                }
                if(!fighter)continue;
                for(int i=0;i<(distantOnly?1:4);i++)
                {
                    var shuttle=Instantiate(fighter,stage,false);
                    shuttle.name=i%2==0?"Outbound orbital flight":"Inbound orbital flight";
                    PreparePrisonFilmModel(shuttle);
                    if(MarsInvasion.TryGetModelBounds(shuttle.transform,out var bounds))
                        shuttle.transform.localScale*=Mathf.Max(.65f,planetRadius*.025f)/Mathf.Max(.01f,bounds.size.z);
                    shuttle.AddComponent<PrisonOrbitalTraffic>().Bind(planet,planetRadius*(1.36f+i*.06f),slot++*1.65f,
                        i%2==0?13f:-11f,35f+i*23f,planetRadius*.31f);
                }
            }
        }

        IEnumerator PrisonFormationFlight(Transform jet, Vector3 from, Vector3 to, float duration, float phase)
        {
            float elapsed=0;
            while(jet&&elapsed<duration&&!skipArrival)
            {
                elapsed+=Time.unscaledDeltaTime;float t=Mathf.Clamp01(elapsed/duration);
                Vector3 curve=new Vector3(Mathf.Sin(t*6.28f+phase)*7f,Mathf.Sin(t*4.8f+phase)*3.2f,0);
                Vector3 next=Vector3.Lerp(from,to,t)+curve;
                Vector3 heading=(to-from)/duration+new Vector3(Mathf.Cos(t*6.28f+phase)*44f/duration,Mathf.Cos(t*4.8f+phase)*15f/duration,0);
                jet.SetPositionAndRotation(next,Quaternion.LookRotation(heading)*Quaternion.Euler(0,0,Mathf.Sin(t*6.28f+phase)*-29f));
                yield return null;
            }
        }

        void DressSecurityHousing(Transform body, bool camera)
        {
            if(!securityMetal)
            {
                securityMetal=PrisonMaterial("Brushed security alloy",new Color(.32f,.38f,.42f));
                securityMetal.SetFloat("_Metallic",.72f);securityMetal.SetFloat("_Smoothness",.68f);
                securityGlass=PrisonMaterial("Dark optical coating",new Color(.022f,.06f,.085f));
                securityGlass.SetFloat("_Smoothness",.91f);
            }
            Transform Cylinder(string title,Vector3 at,Vector3 size,Material material)
            {
                var part=PrisonShape(body,title,PrimitiveType.Cylinder,at,size,material);
                part.localRotation=Quaternion.Euler(90,0,0);return part;
            }
            if(camera)
            {
                Cylinder("Gimbal bearing",new Vector3(0,.18f,-.21f),new Vector3(.28f,.09f,.28f),securityMetal);
                Cylinder("Recessed lens casing",new Vector3(0,0,.29f),new Vector3(.235f,.055f,.235f),securityMetal);
                Cylinder("Focus ring",new Vector3(0,0,.35f),new Vector3(.19f,.021f,.19f),bars);
                PrisonShape(body,"Optical glass",PrimitiveType.Sphere,new Vector3(0,0,.37f),new Vector3(.138f,.138f,.055f),securityGlass);
                for(int i=0;i<5;i++)
                    PrisonShape(body,"Cooling fins",PrimitiveType.Cube,new Vector3(0,.154f,-.12f+i*.05f),new Vector3(.31f,.026f,.018f),securityMetal);
            }
            else
            {
                Cylinder("Armored center pivot",new Vector3(0,0,.22f),new Vector3(.33f,.07f,.33f),securityMetal);
                foreach(float x in new[]{-.14f,.14f})
                {
                    for(int i=0;i<4;i++)Cylinder("Barrel cooling collar",new Vector3(x,0,.36f+i*.075f),new Vector3(.132f,.025f,.132f),securityMetal);
                    Cylinder("Recessed muzzle",new Vector3(x,0,.68f),new Vector3(.085f,.02f,.085f),securityGlass);
                    PrisonShape(body,"Servo actuator armor",PrimitiveType.Cube,new Vector3(x,.13f,.06f),new Vector3(.18f,.18f,.38f),securityMetal);
                }
            }
            foreach(float x in new[]{-.145f,.145f})foreach(float y in new[]{-.085f,.085f})
                Cylinder("Captive fastener",new Vector3(x,y,-.235f),new Vector3(.032f,.012f,.032f),securityMetal);
        }
    }
}
