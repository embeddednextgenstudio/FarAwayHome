using System.Collections;
using System.Collections.Generic;
using UnityEngine;
using TMPro;

namespace FarAwayHome.Gameplay
{
    internal sealed class CityDistrictAmenities : MonoBehaviour
    {
        static CityDistrictAmenities instance;
        readonly List<Material> materials = new();
        readonly List<Transform> markets = new();
        readonly List<FieldTerminal.Location> entries = new();
        Material lawn, leaves, trim, wood, paving, shell, lightStrip;

        internal static void Install(FreeRoamSession owner)
        {
            if(instance)return;
            var root=new GameObject("City parks and market pavilions");
            root.transform.SetParent(owner.transform,false);
            instance=root.AddComponent<CityDistrictAmenities>();
        }

        internal static Vector3 MeridianCommonsPosition =>
            instance && instance.meridianCommons ? instance.meridianCommons.position : CityStreet.ParkCenters[1];

        Transform meridianCommons;

        internal static bool NearMarket(Vector3 location)
        {
            if (!instance) return false;
            foreach (var market in instance.markets)
                if (market && market.gameObject.activeInHierarchy && (location - market.position).sqrMagnitude < 16f)
                    return true;
            return false;
        }

        IEnumerator Start()
        {
            yield return new WaitForSeconds(.6f);
            var shader=Shader.Find("Universal Render Pipeline/Lit");
            if(!shader)yield break;
            lawn=Paint(shader,"Irrigated park grass",new Color(.15f,.40f,.16f));
            leaves=Paint(shader,"Urban park leaves",new Color(.27f,.56f,.28f));
            trim=Paint(shader,"Titanium park trim",new Color(.17f,.25f,.33f));
            wood=Paint(shader,"Park wood",new Color(.45f,.29f,.17f));
            paving=Paint(shader,"Park paving",new Color(.50f,.59f,.61f));
            shell=Paint(shader,"Mineral pavilion shell",new Color(.48f,.60f,.67f));
            lightStrip=Paint(shader,"Pavilion cyan",new Color(.18f,.84f,.91f));
            lightStrip.EnableKeyword("_EMISSION");
            lightStrip.SetColor("_EmissionColor",new Color(.10f,.33f,.43f));
            BuildIntercitySigns();
            var exchange=GameObject.Find("Cinder Exchange District");
            if (exchange) exchange.AddComponent<HelixGardens>().PlantExchange();
            var helixGate=MeridianStadium.InstallHelix(gameObject.scene);
            if (helixGate)
                entries.Add(new FieldTerminal.Location { Name="Helix Stadium - Women's football", Point=helixGate });
            var sited = new bool[CityStreet.ParkCenters.Length];
            int pending = sited.Length, registered = 0;
            while (pending > 0 || registered < entries.Count)
            {
                for (int i = 0; i < sited.Length; i++)
                {
                    if (sited[i]) continue;
                    // An inactive sector has no road colliders and looks like empty land to the lot search.
                    var sector = i == 1 ? GameObject.Find("Glass Meridian World Sector") : null;
                    if (i == 1 && !sector) continue;
                    if (sector && sector.transform.Find("Meridian Stadium/South boulevard entrance") is { } gate)
                        entries.Add(new FieldTerminal.Location { Name="Meridian Stadium · Women's football", Point=gate });
                    Physics.SyncTransforms();
                    sited[i] = true;
                    pending--;
                    if (FindLot(CityStreet.ParkCenters[i], out var site))
                        Build(site, i == 0 ? "Helix Commons" : "Meridian Commons", sector ? sector.transform : transform);
                }
                var terminal = FieldTerminal.Instance;
                if (terminal && registered < entries.Count)
                {
                    var places = new List<FieldTerminal.Location>(terminal.Locations ?? System.Array.Empty<FieldTerminal.Location>());
                    while (registered < entries.Count) places.Add(entries[registered++]);
                    terminal.Locations = places.ToArray();
                }
                if (pending > 0 || registered < entries.Count) yield return new WaitForSecondsRealtime(.5f);
            }
        }

        void BuildIntercitySigns()
        {
            var tunnel = System.Array.Find(gameObject.scene.GetRootGameObjects(),
                root => root.name == "Meridional Ridge Tunnel");
            if (!tunnel) return;

            var markings = new List<Transform>();
            foreach (Transform child in tunnel.transform)
                if (child.name == "Center dash") markings.Add(child);
            if (markings.Count == 0) return;

            var signs = new GameObject("Intercity road signs").transform;
            signs.SetParent(tunnel.transform, false);
            PlaceSign(192f, 1, "GLASS MERIDIAN", "MERIDIONAL RIDGE ROUTE");
            PlaceSign(776f, -1, "HELIX CITY", "MERIDIONAL RIDGE ROUTE");
            foreach (float x in new[] { 340f, 500f, 660f })
            {
                PlaceSign(x, 1, "GLASS MERIDIAN", "STRAIGHT AHEAD");
                PlaceSign(x, -1, "HELIX CITY", "STRAIGHT AHEAD");
            }

            void PlaceSign(float x, int direction, string destination, string guidance)
            {
                var center = markings[0];
                foreach (var marking in markings)
                    if (Mathf.Abs(marking.position.x - x) < Mathf.Abs(center.position.x - x)) center = marking;

                var sign = new GameObject(destination + " wayfinding").transform;
                sign.SetParent(signs, false);
                sign.SetPositionAndRotation(center.position + new Vector3(0f, 0f, -5.15f * direction),
                    Quaternion.LookRotation(Vector3.right * direction));
                Part(sign, "Sign post", PrimitiveType.Cube, new Vector3(.8f, 1.65f, 0f),
                    new Vector3(.13f, 3.3f, .14f), trim);
                Part(sign, "Sign backing", PrimitiveType.Cube, new Vector3(0f, 3.45f, 0f),
                    new Vector3(4.55f, 1.05f, .14f), trim);
                Part(sign, "Cyan border", PrimitiveType.Cube, new Vector3(0f, 3.96f, -.075f),
                    new Vector3(4.55f, .06f, .035f), lightStrip);
                Label(sign, destination, new Vector3(0f, 3.59f, -.083f), 3.15f);
                Label(sign, guidance, new Vector3(0f, 3.25f, -.083f), 1.65f);
            }
        }

        static bool FindLot(Vector3 center,out Vector3 site)
        {
            for(int i=0;i<110;i++)
            {
                float t=i*2.399963f, r=Mathf.Sqrt(i)*5.1f;
                var point=center+new Vector3(Mathf.Sin(t)*r,0,Mathf.Cos(t)*r);
                if(!CityStreet.Ground(point,2.3f,out site))continue;
                if(Physics.CheckBox(site+Vector3.up*2.35f,new Vector3(10.4f,2.1f,8.4f),Quaternion.identity,
                       Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                if(Physics.Raycast(site+Vector3.up*.5f,Vector3.up,10,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))continue;
                bool overlapsStreet = false;
                foreach (var collider in Physics.OverlapBox(site, new Vector3(10.2f,.9f,8.4f),
                    Quaternion.identity, Physics.DefaultRaycastLayers, QueryTriggerInteraction.Ignore))
                {
                    if (!IsStreet(collider)) continue;
                    overlapsStreet = true;
                    break;
                }
                if (overlapsStreet) continue;
                bool level=true;
                for(int x=-1;x<=1;x++)for(int z=-1;z<=1;z++)
                {
                    var edge=site+new Vector3(x*8,0,z*7);
                    if(!Physics.Raycast(edge+Vector3.up*1.3f,Vector3.down,out var check,2.7f,
                            Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore) ||
                        Mathf.Abs(check.point.y-site.y)>.32f || check.normal.y<.9f ||
                        IsStreet(check.collider) ||
                        check.collider.name.Contains("Floor"))level=false;
                }
                if(level)return true;
            }
            site=default;
            return false;
        }

        static bool IsStreet(Collider collider) =>
            collider.TryGetComponent<CinderRoadSurface>(out _) ||
            collider.name.IndexOf("road", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            collider.name.IndexOf("carriageway", System.StringComparison.OrdinalIgnoreCase) >= 0 ||
            collider.name.IndexOf("sidewalk", System.StringComparison.OrdinalIgnoreCase) >= 0;

        void Build(Vector3 site,string label,Transform parent)
        {
            var park=new GameObject(label).transform;
            park.SetParent(parent,false);park.position=site;
            var lobby=new GameObject("Park arrival").transform;
            lobby.SetParent(park,false);lobby.localPosition=new Vector3(0,.1f,-7.3f);
            entries.Add(new FieldTerminal.Location{Name=label+" · Park and market",Point=lobby});
            if (label == "Meridian Commons") meridianCommons = lobby;
            Part(park,"Level park footing",PrimitiveType.Cube,new Vector3(0,-.09f,0),new Vector3(19,.25f,16),paving,true);
            Part(park,"Main garden path",PrimitiveType.Cube,new Vector3(0,.061f,-2.1f),new Vector3(2.2f,.038f,11.7f),paving);
            for(int side=-1;side<=1;side+=2)
            {
                Part(park,"Irrigated grass bed",PrimitiveType.Cube,new Vector3(side*5,.11f,-2),new Vector3(6.3f,.12f,10.7f),lawn);
                var grove=park.GetComponent<AtlantisValley>();
                if(!grove) grove=park.gameObject.AddComponent<AtlantisValley>();
                if(!grove.PlantGarden(side))
                for(int i=0;i<3;i++)
                {
                    Vector3 point=new Vector3(side*(4.7f+i%2*1.45f),.16f,-5f+i*3.35f);
                    Part(park,"Tree trunk",PrimitiveType.Cylinder,point+Vector3.up*.85f,new Vector3(.22f,.89f,.22f),wood);
                    Part(park,"Tree canopy",PrimitiveType.Sphere,point+Vector3.up*2f,new Vector3(2.1f,1.68f,1.8f),leaves);
                    Part(park,"Second canopy layer",PrimitiveType.Sphere,point+new Vector3(.37f,2.55f,.17f),new Vector3(1.32f,1.17f,1.23f),leaves);
                    for(int g=0;g<4;g++)Part(park,"Tall grass tuft",PrimitiveType.Sphere,
                        point+new Vector3(.23f*g-.32f,.05f,.72f),new Vector3(.23f,.30f+g*.06f,.23f),leaves);
                }
                Part(park,"Garden bench",PrimitiveType.Cube,new Vector3(side*2.09f,.45f,-2.8f),new Vector3(.60f,.23f,2.1f),wood,true);
                Part(park,"Park wayfinding light",PrimitiveType.Cube,new Vector3(side*1.3f,.72f,-6.9f),new Vector3(.12f,1.40f,.12f),lightStrip);
            }
            BuildPavilion(park,label);
            if (label=="Helix Commons") park.gameObject.AddComponent<HelixGardens>().PlantCommons();
        }

        void BuildPavilion(Transform park,string label)
        {
            var room=new GameObject("Market and orbital lounge").transform;
            room.SetParent(park,false);room.localPosition=new Vector3(0,0,4.65f);
            Part(room,"Pavilion floor",PrimitiveType.Cube,new Vector3(0,.028f,0),new Vector3(12.4f,.14f,6.6f),paving,true);
            Part(room,"Pavilion roof",PrimitiveType.Cube,new Vector3(0,3.0f,0),new Vector3(12.5f,.25f,6.6f),trim,true);
            Part(room,"Rear wall",PrimitiveType.Cube,new Vector3(0,1.48f,3.20f),new Vector3(12.45f,2.9f,.23f),shell,true);
            for(int side=-1;side<=1;side+=2)
                Part(room,"Side wall",PrimitiveType.Cube,new Vector3(side*6.07f,1.48f,0),new Vector3(.22f,2.9f,6.6f),shell,true);
            Part(room,"Room divider",PrimitiveType.Cube,new Vector3(0,1.42f,1.35f),new Vector3(.15f,2.8f,3.75f),shell,true);
            Part(room,"Market counter",PrimitiveType.Cube,new Vector3(-3,.55f,1.3f),new Vector3(4.1f,1.1f,1.05f),wood,true);
            Part(room,"Lounge sofa",PrimitiveType.Cube,new Vector3(3,.53f,1.85f),new Vector3(3.8f,.87f,1.3f),trim,true);
            Part(room,"Orbital lounge light",PrimitiveType.Cube,new Vector3(3,2.69f,.65f),new Vector3(4.3f,.08f,.18f),lightStrip);
            Part(room,"Market light",PrimitiveType.Cube,new Vector3(-3,2.69f,.65f),new Vector3(4.3f,.08f,.18f),lightStrip);
            Part(room,"Front sign backing",PrimitiveType.Cube,new Vector3(0,3.15f,-3.32f),new Vector3(8.9f,.52f,.14f),trim);
            Label(room,label.ToUpperInvariant(),new Vector3(0,3.15f,-3.41f),3.2f);
            Label(room,"MARKET  ·  OPEN INVENTORY",new Vector3(-3,2.40f,-3.34f),1.85f);
            Label(room,"ORBITAL LOUNGE",new Vector3(3,2.40f,-3.34f),1.85f);
            for (int side=-1;side<=1;side+=2)
                Part(room,"Entrance sign backing",PrimitiveType.Cube,new Vector3(side*3,2.40f,-3.26f),new Vector3(5.4f,.30f,.10f),trim);
            var market=new GameObject("Market counter access").transform;
            market.SetParent(room,false);market.localPosition=new Vector3(-3,.12f,.00f);
            markets.Add(market);
        }

        internal static void Label(Transform parent,string text,Vector3 position,float size)
        {
            var mesh=new GameObject(text).AddComponent<TextMeshPro>();
            mesh.transform.SetParent(parent,false);
            mesh.transform.localPosition=position;
            mesh.alignment=TextAlignmentOptions.Center;
            mesh.rectTransform.sizeDelta=new Vector2(12f,.6f);
            mesh.fontSize=size;
            mesh.color=new Color(.57f,.93f,.96f);
            mesh.text=text;
        }

        static void Part(Transform parent,string label,PrimitiveType shape,Vector3 at,Vector3 size,Material material,bool solid=false)
        {
            var part=GameObject.CreatePrimitive(shape);
            part.name=label;part.transform.SetParent(parent,false);
            part.transform.localPosition=at;part.transform.localScale=size;
            part.GetComponent<Renderer>().sharedMaterial=material;
            if(!solid)part.GetComponent<Collider>().enabled=false;
        }

        Material Paint(Shader shader,string name,Color color)
        {
            var material=new Material(shader){name=name,color=color};
            materials.Add(material);
            return material;
        }

        void OnDestroy()
        {
            foreach(var material in materials)if(material)Destroy(material);
            if(instance==this)instance=null;
        }
    }
}
