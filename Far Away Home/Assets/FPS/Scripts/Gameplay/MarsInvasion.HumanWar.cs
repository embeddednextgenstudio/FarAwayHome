using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed partial class MarsInvasion
    {
        const float NewYorkSeconds = 5.4f;
        const float OpeningStreetAt = NewYorkSeconds + 5f;
        Transform newYork, strikeCloud, strikeStem, strikeCap, strikeRing;
        readonly List<Material> newYorkMaterials = new();
        bool strikeSound;
        CameraClearFlags approachClear;
        Color approachBackground;
        float approachFar, approachFov;

        Transform SelectDefenseTarget(int index, Transform companion)
        {
            if (defenders == null || defenders.Length == 0) return player.transform;
            if ((index == 0 || index == 3) && !player.IsDead && player.gameObject.activeInHierarchy)
                return player.transform;
            if (index == 1 && companion && (companion.position - raidCenter).sqrMagnitude < 40f * 40f)
                return companion;
            for (int i = 0; i < defenders.Length; i++)
            {
                var candidate = defenders[(index + i) % defenders.Length];
                if (candidate.Alive && candidate.Body.activeInHierarchy) return candidate.Body.transform;
            }
            return player.transform;
        }

        void HurtDefender(Transform target, Combatant source)
        {
            if (target == player.transform || defenders == null) return;
            foreach (var ally in defenders)
            {
                if (!ally.Alive || ally.Body.transform != target) continue;
                ally.Health.TakeDamage(source.Commander ? 34f : 18f, source.Body);
                FAHHumanCombatImpact.EmitBlood(ally.Aim, (ally.Aim - source.Aim).normalized, 4);
                return;
            }
        }

        void TickDefenders()
        {
            if (defenders == null) return;
            float now = Time.time;
            for (int i = 0; i < defenders.Length; i++)
            {
                var ally = defenders[i];
                if (!ally.Alive || !ally.Body.activeInHierarchy) continue;
                if (ally.Reactions && ally.Reactions.Interrupted) continue;
                Combatant target = null;
                float closest = float.PositiveInfinity;
                for (int offset = 0; offset < attackers.Length; offset++)
                {
                    var candidate = attackers[(i + offset) % attackers.Length];
                    if (!candidate.Alive || !candidate.Body.activeInHierarchy || candidate.Body.transform == escapeCommander) continue;
                    float distance = (candidate.Aim - ally.Aim).sqrMagnitude + offset * 13f;
                    if (distance < closest) { closest = distance; target = candidate; }
                }
                if (target == null) continue;
                Face(ally.Body.transform, target.Aim);
                AdvanceEnemy(ally, target.Body.transform.position, i);
                if (now < ally.NextShot) continue;
                ally.NextShot = now + (closest > 28f * 28f ? .55f : 1.25f + (i % 3) * .21f);
                var muzzle = ally.Aim + ally.Body.transform.forward * .42f;
                if (closest > 28f * 28f || !LineOfFire(muzzle, target.Aim, ally.Body.transform, target.Body.transform)) continue;
                if (++ally.BurstCount % 5 == 0)
                {
                    ally.Motion?.Reload();
                    ally.NextShot += .7f;
                    continue;
                }
                ally.Motion?.Fire();
                Beam(muzzle, target.Aim, true);
                if (target.Commander && phase == Phase.Battle)
                {
                    // The player's last burst triggers the commander’s existing pursuit sequence.
                    float damage = Mathf.Min(9f, Mathf.Max(0f, target.Health.CurrentHealth - target.Health.MaxHealth * .4f));
                    if (damage > 0f) target.Health.TakeDamage(damage, ally.Body);
                }
                else target.Health.TakeDamage(14f, ally.Body);
                FAHHumanCombatImpact.EmitBlood(target.Aim, (target.Aim - muzzle).normalized, 4);
            }
        }

        void ShowNewYorkStrike(float time)
        {
            if (!cinema) return;
            if (!newYork && !BuildNewYorkShot()) return;
            float flare = time < 1.58f ? 0f : Mathf.Exp(-(time - 1.58f) * 2.9f);
            float aftermath = Mathf.Max(0f, time - 1.58f);
            cinema.backgroundColor = Color.Lerp(new Color(.064f,.094f,.16f), new Color(1f,.79f,.57f), flare);
            float travel = Mathf.SmoothStep(0f, 1f, time / NewYorkSeconds);
            var eye = newYork.TransformPoint(new Vector3(-17f + travel * 14f, 5f + travel * 5f, -91f + travel * 9f));
            var focus = newYork.TransformPoint(new Vector3(2f, 14f, 21f));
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
            var shader = Shader.Find("Universal Render Pipeline/Unlit");
            if (!shader || !group) return false;
            newYork = new GameObject("New York opening · stylized city view").transform;
            newYork.SetParent(group.transform, false);
            newYork.position = new Vector3(4820f, 2650f, -1740f);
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
            var seed = new System.Random(11882);
            for (int row = 0; row < 3; row++)
            for (int block = -11; block <= 11; block++)
            {
                float h = 4f + (float)seed.NextDouble()*17f;
                float x = block * 6.3f + row * 1.1f;
                float z = 6f + row*14f + (float)seed.NextDouble()*3f;
                Part(newYork, "Skyline silhouette", PrimitiveType.Cube,new(x,h*.5f,z),new(4f+(float)seed.NextDouble()*1.8f,h,5.8f),silhouettes[(row + block + 12)%3]);
                if ((row + block) % 3 == 0)
                    Part(newYork,"Lit office rows",PrimitiveType.Cube,new(x,h*.63f,z-2.91f),new(.36f,h*.26f,.04f),window);
            }
            Part(newYork,"Tall tapered tower",PrimitiveType.Cube,new(-25f,17f,31f),new(6f,34f,7f),silhouettes[1]);
            Part(newYork,"Tower crown",PrimitiveType.Cube,new(-25f,35.3f,31f),new(4f,3f,4f),silhouettes[0]);
            Part(newYork,"Antenna",PrimitiveType.Cube,new(-25f,41f,31f),new(.38f,10f,.38f),window);
            Part(newYork,"Crowned tower",PrimitiveType.Cube,new(24f,14.5f,36f),new(9f,29f,7f),silhouettes[2]);
            Part(newYork,"Crown steps",PrimitiveType.Cube,new(24f,31f,36f),new(6f,4f,4f),silhouettes[1]);
            Part(newYork,"Crown spire",PrimitiveType.Cube,new(24f,35.5f,36f),new(1f,5f,1f),silhouettes[2]);
            Part(newYork,"Harbor bridge deck",PrimitiveType.Cube,new(21f,3.2f,-14f),new(119f,1f,3.4f),silhouettes[2]);
            foreach (int x in new[] {-18, 28, 71})
            {
                Part(newYork,"Bridge pier",PrimitiveType.Cube,new(x,7f,-14),new(2f,16f,4f),silhouettes[1]);
                for (int j = 1; j < 6; j++)
                {
                    float y = Mathf.Lerp(14f,4f,j/6f);
                    Part(newYork,"Suspension cable tie",PrimitiveType.Cube,new(x+j*3.2f,3.8f+y*.38f,-14),
                        new(.14f,y*.76f,.17f),silhouettes[2]);
                }
            }
            strikeCloud = new GameObject("Nuclear blast silhouette").transform;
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
            strikeCloud.gameObject.SetActive(false);
            return true;

            Material Palette(Color color)
            {
                var material = new Material(shader) { color = color };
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
