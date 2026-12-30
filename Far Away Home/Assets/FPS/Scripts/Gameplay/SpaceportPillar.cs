using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    // The structural spine stays in place. Each shell section has its own collision and damage.
    internal sealed class SpaceportPillar : MonoBehaviour
    {
        sealed class Section
        {
            public Transform shell;
            public float remaining = 36f;
        }

        struct Fragment
        {
            public Transform piece;
            public Vector3 velocity, spin;
            public float age;
        }

        readonly Section[] sections = new Section[3];
        readonly List<Fragment> fragments = new();
        readonly List<Transform> marks = new();
        Material metal, scorch;
        ParticleSystem dust;
        float floor;
        internal float Speed = 1f;
        internal int Broken { get; private set; }
        internal int Flying => fragments.Count;

        internal void Build(Material armor, Material frame, Material warning, Material soot, Material vapor)
        {
            metal = armor;
            scorch = soot;
            floor = transform.position.y;
            if (vapor)
            {
                dust = new GameObject("Ceramic dust").AddComponent<ParticleSystem>();
                dust.transform.SetParent(transform, false);
                dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
                var main = dust.main;
                main.loop = false;
                main.playOnAwake = false;
                main.simulationSpace = ParticleSystemSimulationSpace.World;
                main.startLifetime = new ParticleSystem.MinMaxCurve(.25f, .55f);
                main.startSpeed = new ParticleSystem.MinMaxCurve(.3f, .85f);
                main.startSize = new ParticleSystem.MinMaxCurve(.18f, .45f);
                main.startColor = new Color(.45f, .53f, .62f, .14f);
                main.maxParticles = 12;
                var shape = dust.shape;
                shape.shapeType = ParticleSystemShapeType.Cone;
                shape.radius = .08f;
                shape.angle = 40f;
                var emission = dust.emission;
                emission.rateOverTime = 0;
                var fade = dust.colorOverLifetime;
                fade.enabled = true;
                var ramp = new Gradient();
                ramp.SetKeys(new[] { new GradientColorKey(Color.white, 0), new GradientColorKey(Color.white, 1) },
                    new[] { new GradientAlphaKey(1, 0), new GradientAlphaKey(0, 1) });
                fade.color = ramp;
                dust.GetComponent<ParticleSystemRenderer>().sharedMaterial = vapor;
            }
            Part(transform,"Load-bearing spine",new Vector3(0,1.55f,0),new Vector3(.46f,3.1f,.42f),frame,true);
            for (int i=0;i<3;i++)
            {
                var shell=Part(transform,"Fracture panel",new Vector3(0,.52f+i*1.03f,0),
                    new Vector3(1.42f,1.015f,.92f),armor,true);
                sections[i]=new Section {shell=shell};
                foreach (int side in new[]{-1,1})
                {
                    Part(shell,"Edge guard",new Vector3(side*.45f,0,0),new Vector3(.1f,1.01f,1.025f),frame);
                    Part(shell,"Fastener",new Vector3(side*.32f,.36f,.51f),new Vector3(.045f,.06f,.045f),frame);
                    Part(shell,"Fastener",new Vector3(side*.32f,-.36f,.51f),new Vector3(.045f,.06f,.045f),frame);
                    Part(transform,"Exposed conduit",new Vector3(side*.32f,.52f+i*1.03f,0),
                        new Vector3(.095f,.98f,.15f),warning);
                }
                Part(shell,"Armor seam",new Vector3(0,-.45f,0),new Vector3(1.01f,.045f,1.015f),frame);
                if(i==2) Part(shell,"Warning strip",new Vector3(0,.34f,0),new Vector3(1.025f,.058f,1.025f),warning);
            }
        }

        static Transform Part(Transform parent,string label,Vector3 position,Vector3 size,Material material,bool solid=false)
        {
            var part=GameObject.CreatePrimitive(PrimitiveType.Cube);
            part.name=label;
            part.transform.SetParent(parent,false);
            part.transform.localPosition=position;
            part.transform.localScale=size;
            part.GetComponent<Renderer>().sharedMaterial=material;
            if (!solid) part.GetComponent<Collider>().enabled=false;
            return part.transform;
        }

        internal void Impact(Vector3 point, Vector3 normal, float damage)
        {
            int index=Mathf.Clamp(Mathf.FloorToInt((point.y-floor)/1.03f),0,2);
            var section=sections[index];
            if (section==null || !section.shell.gameObject.activeSelf) return;
            section.remaining-=Mathf.Max(0,damage);
            bool fracture=section.remaining<=0;
            FAHProceduralCombatFX.EmitSparks(point,normal,FAHArmoryPresentation.ShotSparkColor,
                fracture?30:10,7f,streaks:true,playbackSpeed:Speed);
            if (dust)
            {
                dust.transform.SetPositionAndRotation(point + normal * .14f, Quaternion.LookRotation(normal));
                dust.Play();
                dust.Emit(fracture ? 10 : 4);
            }
            var mark=Part(transform,"Bullet scar",Vector3.zero,new Vector3(.12f,.1f,.009f),scorch);
            mark.SetPositionAndRotation(point+normal*.006f,Quaternion.LookRotation(normal));
            marks.Add(mark);
            if (marks.Count>12) { Destroy(marks[0].gameObject); marks.RemoveAt(0); }
            if (fracture)
            {
                section.shell.gameObject.SetActive(false);
                Broken++;
            }
            int count=fracture?14:3;
            for(int i=0;i<count && fragments.Count<26;i++)
            {
                float size=Random.Range(.035f,fracture?.19f:.075f);
                var chip=Part(transform,"Armor fragment",Vector3.zero,new Vector3(size,size*.6f,size*.36f),
                    i%3==0?scorch:metal);
                chip.position=point+normal*.07f+Random.insideUnitSphere*.1f;
                chip.rotation=Random.rotation;
                fragments.Add(new Fragment {
                    piece=chip, velocity=normal*Random.Range(1.4f,5.5f)+Random.insideUnitSphere*2f+Vector3.up*1.65f,
                    spin=Random.insideUnitSphere*500f
                });
            }
        }

        internal void FinishShot()
        {
            Speed = 1f;
            if (dust) dust.Stop(true, ParticleSystemStopBehavior.StopEmittingAndClear);
        }

        void Update()
        {
            float step=Time.deltaTime*Speed;
            for(int i=fragments.Count-1;i>=0;i--)
            {
                var item=fragments[i];
                item.age+=step;
                item.velocity+=Physics.gravity*step;
                var position=item.piece.position+item.velocity*step;
                if(position.y<floor+.045f)
                {
                    position.y=floor+.045f;
                    item.velocity.y=Mathf.Abs(item.velocity.y)*.26f;
                    item.velocity*=.57f;
                    item.spin*=.48f;
                }
                item.piece.position=position;
                item.piece.Rotate(item.spin*step);
                if(item.age>2f || item.velocity.sqrMagnitude<.05f)
                {
                    fragments.RemoveAt(i);
                    if (item.piece.localScale.x<.08f) Destroy(item.piece.gameObject);
                }
                else fragments[i]=item;
            }
        }
    }
}
