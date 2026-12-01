using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public static class InvasionCinematicPresentation
    {
        public static bool NewYorkActive => MarsInvasion.NewYorkCinematicActive;
    }

    internal sealed partial class MarsInvasion
    {
        const float NewYorkSeconds = 5.4f;
        const float OpeningStreetAt = NewYorkSeconds + 5f;
        Transform newYork, strikeCloud, strikeStem, strikeCap, strikeRing;
        readonly List<Material> newYorkMaterials = new();
        bool strikeSound;
        internal static bool NewYorkCinematicActive { get; private set; }
        Texture2D newYorkSmokeTexture;
        float nextResidentAlarm;

        readonly System.Collections.Generic.List<Vector3> residentAlarmOrigins = new(10);

        void RaiseResidentAlarm()
        {
            if (Time.time < nextResidentAlarm) return;
            nextResidentAlarm = Time.time + 1.35f;
            residentAlarmOrigins.Clear();
            if (attackers != null)
                foreach (var attacker in attackers)
                    if (attacker.Alive && attacker.Body.activeInHierarchy)
                        residentAlarmOrigins.Add(attacker.Body.transform.position);
            if (residentAlarmOrigins.Count > 0) CivilianEvacuation.RaiseAlarm(residentAlarmOrigins, 54f);
        }
        CameraClearFlags approachClear;
        Color approachBackground;
        float approachFar, approachFov;

        void ShowNewYorkStrike(float time)
        {
            if (!cinema) return;
            if (!newYork && !BuildNewYorkShot()) return;
            float flare = time < 1.58f ? 0f : Mathf.Exp(-(time - 1.58f) * 2.9f);
            float aftermath = Mathf.Max(0f, time - 1.58f);
            cinema.backgroundColor = Color.Lerp(new Color(.064f,.094f,.16f), new Color(1f,.79f,.57f), flare);
            float travel = Mathf.SmoothStep(0f, 1f, time / NewYorkSeconds);
            var eye = newYork.TransformPoint(new Vector3(0f, 1.72f, -49f + travel * 2f));
            var focus = newYork.TransformPoint(new Vector3(0f, Mathf.Lerp(2.1f, 43f, Mathf.SmoothStep(0f,1f,aftermath/3.5f)), 29f));
            if (aftermath > 0f)
                eye += new Vector3(Mathf.Sin(aftermath*23f), Mathf.Sin(aftermath*31f) * .75f, 0f) *
                    Mathf.Max(0f, .56f - aftermath * .13f);
            cinema.transform.SetPositionAndRotation(eye, Quaternion.LookRotation(focus - eye));
            if (aftermath <= 0f) return;
            if (!strikeSound)
            {
                strikeSound = true;
                strikeCloud.gameObject.SetActive(true);
                PlayEnemySound(FAHArmoryPresentation.CombatReport(false), eye, .8f, .56f, 0f);
                PlayEnemySound(SciFiSoundBank.Get(SciFiSoundBank.Cue.Flyby), eye, .35f, .62f, 0f);
            }
            float rise = Mathf.SmoothStep(0f, 1f, aftermath / 3.75f);
            strikeStem.localScale = new Vector3(13f + 15f*rise, 5f + 53f*rise, 12f + 17f*rise);
            strikeStem.localPosition = Vector3.up * (4f + 22f*rise);
            strikeCap.localPosition = Vector3.up * (10f + 48f*rise);
            strikeCap.localScale = new Vector3(19f + 39f*rise, 10f + 15f*rise, 15f + 42f*rise);
            strikeRing.localScale = new Vector3(8f + 136f*rise, .8f + 4*rise, 8f + 136f*rise);
        }

        bool BuildNewYorkShot()
        {
            var shader = Shader.Find("Universal Render Pipeline/Lit") ?? Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader || !group) return false;
            newYork = new GameObject("New York opening · cinematic city view").transform;
            newYork.SetParent(group.transform, false);
            newYork.position = new Vector3(4820f, 2650f, -1740f);
            NewYorkCinematicActive = true;
            strikeSound = false;
            int layer = orbitalView ? OrbitalLayer : 0;
            approachClear = cinema.clearFlags; approachBackground = cinema.backgroundColor;
            approachFar = cinema.farClipPlane; approachFov = cinema.fieldOfView;
            cinema.clearFlags = CameraClearFlags.SolidColor;
            cinema.farClipPlane = 275f;
            cinema.fieldOfView = 54f;
            var water = Palette(new Color(.030f,.075f,.127f));
            var silhouettes = new[] { Palette(new Color(.075f,.09f,.125f)), Palette(new Color(.095f,.12f,.16f)), Palette(new Color(.14f,.16f,.20f)) };
            var window = Palette(new Color(.86f,.60f,.38f));
            var ground = Palette(new Color(.043f,.052f,.075f));
            Part(newYork,"Harbor",PrimitiveType.Cube,new(0,-1.3f,0),new(230f,1f,250f),water);
            Part(newYork,"City island",PrimitiveType.Cube,new(0,-.65f,35f),new(150f,1f,72f),ground);
            var key = new GameObject("Cinematic dusk key");
            key.transform.SetParent(newYork, false);
            key.transform.localPosition = new Vector3(-35f, 65f, -30f);
            var keyLight = key.AddComponent<Light>();
            keyLight.type = LightType.Point;
            keyLight.range = 190f;
            keyLight.intensity = 5f;
            keyLight.color = new Color(.57f,.72f,1f);
            keyLight.cullingMask = 1 << layer;
            var asphalt = Palette(new Color(.075f,.083f,.09f));
            var pavement = Palette(new Color(.24f,.25f,.27f));
            var paint = Palette(new Color(.72f,.73f,.70f));
            var yellow = Palette(new Color(.65f,.48f,.12f));
            Part(newYork,"Street asphalt",PrimitiveType.Cube,new(0,-.08f,-18f),new(18f,.15f,100f),asphalt);
            foreach (int side in new[]{-1,1})
            {
                Part(newYork,"Sidewalk",PrimitiveType.Cube,new(side*11f,.08f,-18f),new(4f,.3f,100f),pavement);
                Part(newYork,"Center road marking",PrimitiveType.Cube,new(side*.18f,.008f,-18f),new(.09f,.015f,100f),yellow);
                for(int block=0;block<7;block++)
                {
                    float z=-48f+block*13f;
                    float h=20f+(block*7%17);
                    var facade=silhouettes[block%3];
                    if (ImportedTower(new Vector3(side*19f,0,z),h)) continue;
                    Part(newYork,"Street tower",PrimitiveType.Cube,new(side*19f,h*.5f,z),new(12f,h,11f),facade);
                    for(int floor=1;floor<h/2f;floor++)
                    for(int bay=-2;bay<=2;bay++)
                        Part(newYork,"Street facade window",PrimitiveType.Cube,new(side*12.98f,floor*2f,z+bay*1.9f),new(.04f,.85f,.9f),(floor+bay+block)%4==0?window:ground);
                }
            }
            for(int stripe=-6;stripe<=6;stripe++)
                Part(newYork,"Crosswalk stripe",PrimitiveType.Cube,new(stripe*1.2f,.012f,-42f),new(.62f,.018f,2.4f),paint);
            var seed = new System.Random(11882);
            for (int row = 0; row < 3; row++)
            for (int block = -11; block <= 11; block++)
            {
                float h = 4f + (float)seed.NextDouble()*17f;
                float x = block * 6.3f + row * 1.1f;
                float z = 6f + row*14f + (float)seed.NextDouble()*3f;
                float width = 4f+(float)seed.NextDouble()*1.8f;
                var facade = silhouettes[(row + block + 12)%3];
                Part(newYork, "Skyline facade", PrimitiveType.Cube,new(x,h*.5f,z),new(width,h,5.8f),facade);
                Part(newYork, "Roof parapet", PrimitiveType.Cube,new(x,h+.12f,z),new(width+.12f,.24f,5.92f),facade);
                for (int floor=1; floor<h/1.5f; floor++)
                for (int column=-1; column<=1; column++)
                {
                    if(seed.NextDouble()>.43) continue;
                    Part(newYork,"Office window",PrimitiveType.Cube,new(x+column*width*.27f,floor*1.5f,z-2.925f),new(width*.17f,.52f,.045f),window);
                }
            }
            Part(newYork,"Tall tapered tower",PrimitiveType.Cube,new(-25f,17f,31f),new(6f,34f,7f),silhouettes[1]);
            Part(newYork,"Tower crown",PrimitiveType.Cube,new(-25f,35.3f,31f),new(4f,3f,4f),silhouettes[0]);
            Part(newYork,"Antenna",PrimitiveType.Cube,new(-25f,41f,31f),new(.38f,10f,.38f),window);
            Part(newYork,"Crowned tower",PrimitiveType.Cube,new(24f,14.5f,36f),new(9f,29f,7f),silhouettes[2]);
            Part(newYork,"Crown steps",PrimitiveType.Cube,new(24f,31f,36f),new(6f,4f,4f),silhouettes[1]);
            Part(newYork,"Crown spire",PrimitiveType.Cube,new(24f,35.5f,36f),new(1f,5f,1f),silhouettes[2]);
            Part(newYork,"Harbor bridge deck",PrimitiveType.Cube,new(21f,3.2f,58f),new(119f,1f,3.4f),silhouettes[2]);
            foreach (int x in new[] {-18, 28, 71})
            {
                Part(newYork,"Bridge pier",PrimitiveType.Cube,new(x,7f,58f),new(2f,16f,4f),silhouettes[1]);
                for (int j = 1; j < 6; j++)
                {
                    float y = Mathf.Lerp(14f,4f,j/6f);
                    Part(newYork,"Suspension cable tie",PrimitiveType.Cube,new(x+j*3.2f,3.8f+y*.38f,58f),
                        new(.14f,y*.76f,.17f),silhouettes[2]);
                }
            }
            strikeCloud = new GameObject("Cinematic disaster cloud").transform;
            strikeCloud.gameObject.layer = layer;
            strikeCloud.SetParent(newYork,false);
            strikeCloud.localPosition = new Vector3(4f,0,29f);
            var rose = Palette(new Color(.66f,.18f,.11f));
            var light = Palette(new Color(.94f,.34f,.15f));
            var dark = Palette(new Color(.21f,.078f,.094f));
            strikeStem = Part(strikeCloud,"Rising blast column",PrimitiveType.Sphere,Vector3.up*4f,Vector3.one,rose);
            strikeCap = Part(strikeCloud,"Blast cloud cap",PrimitiveType.Sphere,Vector3.up*10f,Vector3.one,rose);
            strikeRing = Part(strikeCloud,"Expanding impact cloud",PrimitiveType.Sphere,Vector3.up*1.8f,Vector3.one,dark);
            for(int i=0; i<11; i++)
            {
                float angle = i * Mathf.PI * 2f / 11f;
                var offset = new Vector3(Mathf.Cos(angle) * .34f, .12f + .12f * Mathf.Sin(i*5f), Mathf.Sin(angle)*.35f);
                Part(strikeCap,"Cloud lobe",PrimitiveType.Sphere,offset,new(.47f,.62f,.48f),i%3==0?light:rose);
            }
            for (int i=0; i<36; i++)
            {
                float angle = (float)seed.NextDouble()*Mathf.PI*2f;
                float radius = .22f+(float)seed.NextDouble()*.24f;
                float size = .18f+(float)seed.NextDouble()*.24f;
                Part(strikeCap,"Layered smoke billow",PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(angle)*radius,((float)seed.NextDouble()-.35f)*.65f,Mathf.Sin(angle)*radius),
                    new Vector3(size,size*.85f,size),i%5==0?light:i%3==0?dark:rose);
            }
            for (int i=0;i<18;i++)
            {
                float angle=i*2.39996f;
                Part(strikeStem,"Column smoke detail",PrimitiveType.Sphere,
                    new Vector3(Mathf.Cos(angle)*.29f,-.42f+i*.049f,Mathf.Sin(angle)*.29f),
                    new Vector3(.38f,.19f,.38f),i%4==0?dark:rose);
            }
            // Hide the solid prototype meshes; retain their transforms as effect anchors.
            foreach (var renderer in strikeCloud.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = false;
            var smokeShader = Shader.Find("Universal Render Pipeline/Particles/Unlit");
            if (smokeShader)
            {
                newYorkSmokeTexture = new Texture2D(128,128,TextureFormat.RGBA32,false);
                for(int y=0;y<128;y++) for(int x=0;x<128;x++)
                {
                    float u=x/127f, v=y/127f;
                    float edge=Mathf.Clamp01(1f-new Vector2(u-.5f,v-.5f).magnitude*2f);
                    float noise=Mathf.PerlinNoise(u*9f,v*9f)*.65f+Mathf.PerlinNoise(u*23f,v*23f)*.35f;
                    newYorkSmokeTexture.SetPixel(x,y,new Color(1,1,1,Mathf.SmoothStep(0,1,edge)*noise));
                }
                newYorkSmokeTexture.Apply();
                var smoke = new Material(smokeShader);
                newYorkMaterials.Add(smoke);
                smoke.SetTexture("_BaseMap",newYorkSmokeTexture);
                smoke.SetFloat("_Surface",1);
                smoke.SetFloat("_ZWrite",0);
                smoke.SetFloat("_SrcBlend",5);
                smoke.SetFloat("_DstBlend",10);
                smoke.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");
                smoke.renderQueue=3000;
                CloudParticles(strikeCap,smoke,100,new Color(.42f,.34f,.30f,.85f));
                CloudParticles(strikeStem,smoke,65,new Color(.30f,.27f,.25f,.8f));
            }
            else foreach (var renderer in strikeCloud.GetComponentsInChildren<MeshRenderer>(true)) renderer.enabled = true;
            strikeCloud.gameObject.SetActive(false);
            return true;

            bool ImportedTower(Vector3 point,float height)
            {
                var prefab=Resources.Load<GameObject>("WorldAdditions/modern-night-building-game-ready");
                if(!prefab)return false;
                var model=Instantiate(prefab,newYork);
                var renderers=model.GetComponentsInChildren<Renderer>();
                if(renderers.Length==0){Destroy(model);return false;}
                var bounds=renderers[0].bounds;
                foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                if(bounds.size.y<.01f){Destroy(model);return false;}
                model.transform.localScale*=Mathf.Min(height/bounds.size.y,11f/Mathf.Max(.01f,Mathf.Max(bounds.size.x,bounds.size.z)));
                bounds=renderers[0].bounds;
                foreach(var renderer in renderers) bounds.Encapsulate(renderer.bounds);
                model.transform.position+=newYork.TransformPoint(point)-new Vector3(bounds.center.x,bounds.min.y,bounds.center.z);
                foreach(var child in model.GetComponentsInChildren<Transform>(true))child.gameObject.layer=layer;
                foreach(var collider in model.GetComponentsInChildren<Collider>(true))collider.enabled=false;
                return true;
            }
            void CloudParticles(Transform anchor,Material material,int count,Color color)
            {
                var go=new GameObject("Soft textured smoke");
                go.layer=layer;
                go.transform.SetParent(anchor,false);
                var ps=go.AddComponent<ParticleSystem>();
                ps.Stop(true,ParticleSystemStopBehavior.StopEmittingAndClear);
                var main=ps.main;
                main.loop=false;
                main.duration=5f;
                main.startLifetime=6f;
                main.startSpeed=.025f;
                main.startSize=new ParticleSystem.MinMaxCurve(.25f,.55f);
                main.startColor=color;
                main.maxParticles=count;
                main.scalingMode=ParticleSystemScalingMode.Hierarchy;
                main.startRotation=new ParticleSystem.MinMaxCurve(0,6.28f);
                var shape=ps.shape;
                shape.shapeType=ParticleSystemShapeType.Sphere;
                shape.radius=.43f;
                var emission=ps.emission;
                emission.rateOverTime=0;
                emission.SetBursts(new[]{new ParticleSystem.Burst(0f,(short)count)});
                go.GetComponent<ParticleSystemRenderer>().sharedMaterial=material;
            }
            Material Palette(Color color)
            {
                var material = new Material(shader) { color = color };
                if(material.HasProperty("_Smoothness")) material.SetFloat("_Smoothness", color.b > color.r ? .42f : .12f);
                if(material.HasProperty("_EmissionColor"))
                {
                    material.EnableKeyword("_EMISSION");
                    material.SetColor("_EmissionColor", color * (color.r > .8f ? 1.4f : .22f));
                }
                newYorkMaterials.Add(material);
                return material;
            }
            Transform Part(Transform parent, string label, PrimitiveType shape, Vector3 point, Vector3 size, Material material)
            {
                var piece = GameObject.CreatePrimitive(shape);
                piece.name = label; piece.layer = layer;
                piece.transform.SetParent(parent, false);
                piece.transform.localPosition = point;
                piece.transform.localScale = size;
                piece.GetComponent<Collider>().enabled = false;
                piece.GetComponent<Renderer>().sharedMaterial = material;
                return piece.transform;
            }
        }

        void EndNewYorkShot()
        {
            NewYorkCinematicActive = false;
            if (newYorkSmokeTexture) Destroy(newYorkSmokeTexture);
            newYorkSmokeTexture = null;
            if (!newYork) return;
            newYork.gameObject.SetActive(false);
            Destroy(newYork.gameObject);
            newYork = null;
            if (!cinema) return;
            cinema.clearFlags = approachClear; cinema.backgroundColor = approachBackground;
            cinema.farClipPlane = approachFar; cinema.fieldOfView = approachFov;
        }
    }
}
