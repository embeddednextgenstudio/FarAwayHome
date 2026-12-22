using System.Collections.Generic;
using TMPro;
using Unity.FPS.Gameplay;
using UnityEngine;
using UnityEngine.InputSystem;
using UnityEngine.SceneManagement;
using Batch = FarAwayHome.Gameplay.MeridianClothingStore.Batch;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianStadium : MonoBehaviour
    {
        const float Deck = 8.5f;
        readonly List<Object> owned = new();
        readonly List<Transform> seats = new();
        Material steel, ice, coral, white, turf, alternate, navy, gold;
        Batch geometry;
        Transform street, lift, seat, ball;
        PlayerCharacterController player;
        PlayerInputHandler input;
        GameObject weapon;
        string prompt;
        TextMeshPro board;
        internal Vector3 Aisle => transform.TransformPoint(new Vector3(seat ? seat.localPosition.x : 0,Deck+.1f,-50));

        [RuntimeInitializeOnLoadMethod(RuntimeInitializeLoadType.BeforeSceneLoad)]
        static void Register()
        {
            SceneManager.sceneLoaded -= Install;
            SceneManager.sceneLoaded += Install;
        }

        static void Install(Scene scene, LoadSceneMode mode)
        {
            if (scene.path!="Assets/Main_Scene.unity") return;
            foreach (var root in scene.GetRootGameObjects())
            {
                if (root.name!="Glass Meridian Integration") continue;
                var city=root.transform.Find("Glass Meridian World Sector");
                if (!city || city.Find("Meridian Stadium")) return;
                var arena=new GameObject("Meridian Stadium").transform;
                arena.SetParent(city,false);
                arena.localPosition=new Vector3(0,38,-329);
                arena.localRotation=Quaternion.Euler(0,180,0);
                var stadium=arena.gameObject.AddComponent<MeridianStadium>();
                stadium.street=stadium.Node("South boulevard entrance",new(0,-37.86f,-65));
                return;
            }
        }

        internal static Transform InstallHelix(Scene scene)
        {
            if (scene.path!="Assets/Main_Scene.unity") return null;
            foreach (var root in scene.GetRootGameObjects())
                if (root.name=="Helix Stadium") return root.transform.Find("South boulevard entrance");

            // Find a clear 150 x 118 m lot on the outskirts, away from buildings,
            // before creating any stadium geometry. The entrance faces the city.
            Physics.SyncTransforms();
            var surfaces=FindObjectsByType<MeshRenderer>();
            Vector3 center=CityStreet.Centers[0];
            for (float distance=175;distance<=385;distance+=25)
            for (int direction=0;direction<8;direction++)
            {
                float angle=direction*45f;
                Quaternion rotation=Quaternion.Euler(0,angle,0);
                Vector3 forward=rotation*Vector3.forward;
                Vector3 site=center+forward*distance;
                Vector3 entrance=site-forward*65;
                if (!Physics.Raycast(entrance+Vector3.up*170,Vector3.down,out var ground,350,~0,QueryTriggerInteraction.Ignore) ||
                    ground.normal.y<.72f || ground.collider.attachedRigidbody) continue;
                site.y=ground.point.y+37.86f;
                bool clear=true;
                for (int x=-2;x<=2 && clear;x++)
                for (int z=-2;z<=2;z++)
                {
                    Vector3 sample=site+rotation*new Vector3(x*39,0,z*29.5f);
                    if (!Physics.Raycast(sample+Vector3.up*170,Vector3.down,out var hit,350,~0,QueryTriggerInteraction.Ignore) ||
                        hit.point.y>site.y-1 || hit.point.y<site.y-60)
                    { clear=false; break; }
                }
                if (!clear) continue;
                float horizontal=direction%2==0?80:101;
                var volume=new Bounds(site-Vector3.up*8,new Vector3(horizontal*2,66,horizontal*2));
                foreach (var renderer in surfaces)
                {
                    if (!renderer.enabled || !renderer.gameObject.activeInHierarchy || renderer.bounds.size.y<3) continue;
                    string label=renderer.name.ToLowerInvariant();
                    if (label.Contains("mountain ring") || label.Contains("atmospheric shield") ||
                        label.Contains("plateau") || label.Contains("sky") || label.Contains("terrain")) continue;
                    if (renderer.bounds.Intersects(volume)) { clear=false; break; }
                }
                if (!clear) continue;

                var root=new GameObject("Helix Stadium");
                SceneManager.MoveGameObjectToScene(root,scene);
                root.transform.SetPositionAndRotation(site,rotation);
                var stadium=root.AddComponent<MeridianStadium>();
                stadium.helix=true;
                stadium.street=stadium.Node("South boulevard entrance",new(0,-37.86f,-65));
                return stadium.street;
            }
            Debug.LogWarning("No unobstructed Helix Stadium lot found.");
            return null;
        }

        bool helix;
        string CityName => helix ? "HELIX" : "MERIDIAN";

        Transform Node(string label, Vector3 pos)
        {
            var t=new GameObject(label).transform;
            t.SetParent(transform,false);
            t.localPosition=pos;
            return t;
        }

        Material Finish(string label, Color color, float emission=0)
        {
            var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")) {name=label,color=color};
            mat.SetFloat("_Smoothness",.19f);
            if (emission>0)
            {
                mat.EnableKeyword("_EMISSION");
                mat.SetColor("_EmissionColor",color*emission);
            }
            owned.Add(mat);
            return mat;
        }

        void Block(Vector3 center, Vector3 size)
        {
            var box=gameObject.AddComponent<BoxCollider>();
            box.center=center;
            box.size=size;
        }

        TextMeshPro Sign(string text, Vector3 pos, float size, float yaw=0)
        {
            var t=Node("Arena display",pos);
            t.localRotation=Quaternion.Euler(0,yaw,0);
            var label=t.gameObject.AddComponent<TextMeshPro>();
            label.text=text;
            label.fontSize=size;
            label.alignment=TextAlignmentOptions.Center;
            label.rectTransform.sizeDelta=new Vector2(70,10);
            label.textWrappingMode=TextWrappingModes.NoWrap;
            return label;
        }

        void Build()
        {
            geometry=new Batch(transform,owned);
            steel=Finish("Titanium",new Color(.23f,.3f,.39f));
            navy=Finish("Midnight",new Color(.028f,.055f,.11f));
            ice=Finish("Meridian",new Color(.03f,.78f,.98f),.65f);
            coral=Finish("Aurora",new Color(1,.125f,.075f),.5f);
            white=Finish("Chalk",new Color(.97f,.98f,1),.35f);
            gold=Finish("Wayfinding",new Color(1,.66f,.05f),1);
            turf=Finish("Ryegrass",new Color(.14f,.29f,.08f));
            alternate=Finish("Fescue",new Color(.17f,.35f,.10f));
            var grass = Resources.Load<Texture2D>("StadiumTurf");
            var grassNormal = Resources.Load<Texture2D>("StadiumTurfNormal");
            foreach (var material in new[] { turf, alternate })
            {
                material.SetFloat("_Smoothness", .04f);
                if (!grass) continue;
                // The texture contains the grass colour. Keep the two mowing
                // directions distinct without overexposing the sunlit surface.
                material.color = material == turf ? new Color(.80f,.88f,.76f) : new Color(.98f,1f,.91f);
                material.SetTexture("_BaseMap", grass);
                material.SetTextureScale("_BaseMap", new Vector2(3.25f,38f));
                if (grassNormal)
                {
                    material.SetTexture("_BumpMap", grassNormal);
                    material.SetTextureScale("_BumpMap", new Vector2(3.25f,38f));
                    material.SetFloat("_BumpScale", .72f);
                    material.EnableKeyword("_NORMALMAP");
                }
            }
            // The plateau climbs toward the north. Sink a solid podium into the slope.
            float foundation=helix?62f:40f;
            geometry.Box(navy,new(0,-foundation*.5f-.1f,0),new(150,foundation,118));
            Block(new(0,-foundation*.5f-.05f,0),new(150,foundation+.1f,118));
            for(int i=-12;i<=12;i++)
            {
                geometry.Box(steel,new(i*6,-19,-59),new(1.2f,38,.7f));
                geometry.Box(i<0?ice:coral,new(i*6,-18,-59.38f),new(.16f,34,.1f));
            }
            geometry.Box(steel,new(0,-15,-60),new(15,48,2));
            geometry.Box(navy,new(0,-32,-61.1f),new(13,11,.4f));
            geometry.Box(ice,new(0,-36,-61.45f),new(5,4,.2f));
            geometry.Box(navy,new(0,-36,-61.6f),new(4.6f,3.8f,.2f));
            Block(new(0,-15,-60),new(15,48,2));

            geometry.Box(steel,new(0,-38.26f,-64),new(14,.8f,7));
            Block(new(0,-38.26f,-64),new(14,.8f,7));
            Sign(CityName+"   /   STADIUM",new(0,-30,-61.5f),7);
            Sign("WOMEN'S PREMIER LEAGUE     •     LIFT  01",new(0,-32,-61.5f),4);
            Sign(CityName+"     /     S T A D I U M",new(0,-8,-61.2f),19);
            Sign("↑    STADIUM     /     SOUTH BOULEVARD",new(0,-31, -94),6);
            geometry.Box(navy,new(0,-31,-93.8f),new(18,1.8f,.25f));
            foreach(int d in new[]{-1,1})
                geometry.Box(steel,new(8*d,-34.6f,-94),new(.18f,7.2f,.18f));
            Pitch();
            Stands();
            geometry.Flush("Stadium bowl");
            lift=Node("Concourse lift",new(0,Deck,-53));
            CreateMatchBall();
        }

        void CreateMatchBall()
        {
            // A rounded truncated icosahedron: 12 pentagons and 20 hexagons.
            // The orange core shows through the narrow gaps between the blue panels.
            ball=GameObject.CreatePrimitive(PrimitiveType.Sphere).transform;
            ball.name="Meridian cyber match ball";
            ball.SetParent(transform,false);
            ball.localScale=Vector3.one*.225f;
            ball.localPosition=new(0,.12f,0);
            ball.GetComponent<Collider>().enabled=false;
            var seam=Finish("Ball illuminated seams",new Color(.85f,.22f,.035f),1.1f);
            seam.SetFloat("_Smoothness",.48f);
            var core=ball.GetComponent<Renderer>();
            core.sharedMaterial=seam;
            var coreVisual=new GameObject("Panel shell");
            coreVisual.transform.SetParent(ball,false);
            var dark=Finish("Ball navy composite",new Color(.025f,.075f,.15f));
            var blue=Finish("Ball blue composite",new Color(.035f,.25f,.48f));
            var cyan=Finish("Ball cyan composite",new Color(.025f,.51f,.72f));
            foreach(var material in new[]{dark,blue,cyan})
            {
                material.SetFloat("_Metallic",.23f);
                material.SetFloat("_Smoothness",.66f);
            }
            float phi=(1+Mathf.Sqrt(5))*.5f;
            Vector3[] corners={
                new(-1,phi,0),new(1,phi,0),new(-1,-phi,0),new(1,-phi,0),
                new(0,-1,phi),new(0,1,phi),new(0,-1,-phi),new(0,1,-phi),
                new(phi,0,-1),new(phi,0,1),new(-phi,0,-1),new(-phi,0,1)
            };
            bool Edge(int i,int j)=>Mathf.Abs((corners[i]-corners[j]).sqrMagnitude-4)<.01f;
            Vector3 Cut(int i,int j)=>Vector3.Lerp(corners[i],corners[j],1f/3);
            var vertices=new List<Vector3>();
            var normals=new List<Vector3>();
            var triangles=new[]{new List<int>(),new List<int>(),new List<int>()};

            void Panel(List<Vector3> boundary,int surface)
            {
                Vector3 center=Vector3.zero;
                foreach(var v in boundary) center+=v.normalized;
                center=center.normalized;
                const int divisions=6;
                for(int edge=0;edge<boundary.Count;edge++)
                {
                    Vector3 a=Vector3.Lerp(center,boundary[edge].normalized,.94f).normalized;
                    Vector3 b=Vector3.Lerp(center,boundary[(edge+1)%boundary.Count].normalized,.94f).normalized;
                    if(Vector3.Dot(Vector3.Cross(a-center,b-center),center)<0) (a,b)=(b,a);
                    int start=vertices.Count;
                    int Index(int row,int column)=>start+row*(row+1)/2+column;
                    for(int row=0;row<=divisions;row++)
                    for(int col=0;col<=row;col++)
                    {
                        Vector3 n=(center*(divisions-row)+a*(row-col)+b*col).normalized;
                        // Slight bevel toward the seam, proud of the spherical core.
                        float radius=.51f-.006f*Mathf.Pow(row/(float)divisions,6);
                        vertices.Add(n*radius);
                        normals.Add(n);
                    }
                    var list=triangles[surface];
                    for(int row=0;row<divisions;row++)
                    for(int col=0;col<=row;col++)
                    {
                        list.Add(Index(row,col)); list.Add(Index(row+1,col)); list.Add(Index(row+1,col+1));
                        if(col<row)
                        {
                            list.Add(Index(row,col)); list.Add(Index(row+1,col+1)); list.Add(Index(row,col+1));
                        }
                    }
                }
            }

            for(int i=0;i<corners.Length;i++)
            {
                Vector3 axis=corners[i].normalized;
                Vector3 tangent=Vector3.Cross(axis,Mathf.Abs(axis.y)>.9f?Vector3.right:Vector3.up).normalized;
                Vector3 bitangent=Vector3.Cross(axis,tangent);
                var ring=new List<Vector3>();
                for(int j=0;j<corners.Length;j++) if(Edge(i,j)) ring.Add(Cut(i,j));
                ring.Sort((a,b)=>Mathf.Atan2(Vector3.Dot(a,bitangent),Vector3.Dot(a,tangent))
                    .CompareTo(Mathf.Atan2(Vector3.Dot(b,bitangent),Vector3.Dot(b,tangent))));
                Panel(ring,0);
            }
            int face=0;
            for(int i=0;i<corners.Length;i++)
            for(int j=i+1;j<corners.Length;j++)
            for(int k=j+1;k<corners.Length;k++)
                if(Edge(i,j)&&Edge(j,k)&&Edge(k,i))
                    Panel(new List<Vector3>{Cut(i,j),Cut(j,i),Cut(j,k),Cut(k,j),Cut(k,i),Cut(i,k)},++face%3==0?2:1);
            var mesh=new Mesh{name="Rounded 32-panel football"};
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.subMeshCount=3;
            for(int i=0;i<3;i++) mesh.SetTriangles(triangles[i],i);
            mesh.RecalculateBounds();
            owned.Add(mesh);
            coreVisual.AddComponent<MeshFilter>().sharedMesh=mesh;
            coreVisual.AddComponent<MeshRenderer>().sharedMaterials=new[]{dark,blue,cyan};
        }

        void Line(float x,float z,float width,float depth) =>
            geometry.Box(white,new(x,.02f,z),new(width,.02f,depth));

        void Arc(float x,float z,float r,float start,float end)
        {
            Vector3 At(float a)=>new(x+Mathf.Cos(a)*r,.035f,z+Mathf.Sin(a)*r);
            for (int i=0;i<64;i++)
            {
                Vector3 a=At(Mathf.Lerp(start,end,i/64f)), b=At(Mathf.Lerp(start,end,(i+1)/64f));
                geometry.Box(white,(a+b)*.5f,new(.14f,.014f,(a-b).magnitude+.01f),Quaternion.LookRotation(b-a));
            }
        }

        void Pitch()
        {
            for(int i=0;i<18;i++) geometry.Box(i%2==0?turf:alternate,new(i*6.5f-55.25f,-.05f,0),new(6.5f,.1f,76));
            Line(0,0,.14f,68);
            Arc(0,0,9.15f,0,2*Mathf.PI);
            Line(0,0,.34f,.34f);
            foreach(int d in new[]{-1,1})
            {
                Line(0,34*d,105,.14f);
                Line(52.5f*d,0,.14f,68);
                Line(41.5f*d,0,.32f,.32f);
                float mid=d==1?Mathf.PI:0;
                Arc(41.5f*d,0,9.15f,mid-.925f,mid+.925f);
                Line(36*d,0,.14f,40.32f);
                Line(47*d,0,.14f,18.32f);
                geometry.Box(white,new(d*52.5f,2.44f,0),new(.12f,.12f,7.44f));
                for(int i=-18;i<=18;i++)
                {
                    geometry.Box(white,new(d*54.5f,1.22f,i*.2f),new(.018f,2.44f,.018f));
                    geometry.Box(white,new(d*53.5f,2.44f,i*.2f),new(2,.018f,.018f));
                }
                for(int i=1;i<=12;i++) geometry.Box(white,new(d*54.5f,i*.2f,0),new(.018f,.018f,7.32f));
                foreach(int side in new[]{-1,1})
                {
                    Line(44.25f*d,side*20.16f,16.5f,.14f);
                    Line(49.75f*d,side*9.16f,5.5f,.14f);
                    geometry.Box(white,new(d*52.5f,1.22f,side*3.66f),new(.12f,2.44f,.12f));
                    for(int i=0;i<=12;i++) geometry.Box(white,new(d*53.5f,i*.2f,side*3.66f),new(2,.018f,.018f));
                    geometry.Box(white,new(d*52.5f,.8f,side*34),new(.044f,1.6f,.044f));
                    geometry.Box(gold,new(d*52.7f,1.47f,side*34),new(.4f,.26f,.035f));
                }
            }
        }

        void Stands()
        {
            for(int side=0;side<4;side++)
            {
                Quaternion turn=Quaternion.Euler(0,side*90,0);
                Vector3 At(float x,float y,float depth)=>turn*new Vector3(x,y,-depth);
                float edge=side%2==0?39:59;
                int width=side%2==0?116:76;
                var accent=side<2?ice:coral;
                geometry.Box(navy,At(0,9,edge+18),new(width+2,18,.8f),turn);
                geometry.Box(steel,At(0,18,edge+11),new(width+4,.3f,17),turn);
                geometry.Box(accent,At(0,17.78f,edge+2.55f),new(width+4,.22f,.24f),turn);
                for(int x=-width/2;x<=width/2;x+=8)
                {
                    geometry.Box(steel,At(x,10,edge+16),new(.45f,18,.45f),turn);
                    geometry.Box(white,At(x,17.6f,edge+4),new(4,.25f,.6f),turn);
                    geometry.Box(steel,At(x,18.3f,edge+10),new(.26f,.5f,15),turn);
                }
                for(int row=0;row<14;row++)
                {
                    float depth=edge+row*1.11f, y=1+row*.88f;
                    if (side==0 && row>=9) continue;
                    geometry.Box(row%2==0?steel:navy,At(0,y*.5f,depth),new(width,y,1.12f),turn);
                    if (side==0 || side==2) Block(At(0,y*.5f,depth),new(width,y,1.12f));
                    else Block(At(0,y*.5f,depth),new(1.12f,y,width));
                    for(int i=-width/2+1;i<width/2;i++)
                    {
                        if (i%12==0 && !(side==0 && row==8)) continue;
                        Vector3 p=At(i,y,depth);
                        bool vip=side==0 && row==8;
                        if(vip && (i%3!=0 || Mathf.Abs(i)>33)) continue;
                        var chair=vip?gold:(i/12+row/4)%3==0?accent:navy;
                        geometry.Box(chair,p+turn*new Vector3(0,.44f,0),new(.66f,.12f,.54f),turn);
                        geometry.Box(chair,p+turn*new Vector3(0,.71f,-.27f),new(.66f,.58f,.1f),turn);
                        geometry.Box(steel,p+Vector3.up*.21f,new(.22f,.42f,.26f),turn);
                        if(vip)
                        {
                            seats.Add(Node("Reserved seat",p-Vector3.up*.45f));
                            continue;
                        }
                    }
                }
            }
            geometry.Box(steel,new(0,Deck-.25f,-52.5f),new(116,.5f,10));
            Block(new(0,Deck-.25f,-52.5f),new(116,.5f,10));
            geometry.Box(gold,new(0,Deck+.012f,-49),new(112,.02f,.12f));
            Block(new(0,Deck+1,-56.5f),new(116,2,1));
            geometry.Box(ice,new(0,Deck+1.6f,-56),new(4,3.2f,.4f));
            geometry.Box(navy,new(0,Deck+1.6f,-55.7f),new(3.7f,3.1f,.4f));
            Sign("STREET   ↓",new(0,Deck+2,-55.45f),5,180);
            geometry.Box(navy,new(0,15,43),new(32,5,.5f));
            board=Sign("MERIDIAN     0 — 0     AURORA",new(0,15,42.68f),12);
        }

        void Update()
        {
            prompt=null;
            if (!player) player=FindAnyObjectByType<PlayerCharacterController>();
            if (!player || !player.isActiveAndEnabled || player.IsDead) { StopCrowd(); RestoreOutsideAmbience(); Stand(); return; }
            Vector3 p=player.transform.position;
            float rangeSquared=(p-transform.position).sqrMagnitude;
            if (geometry==null)
            {
                if (rangeSquared>440*440) return;
                Build();
            }
            UpdateOutsideAmbience(p);
            if (rangeSquared<130*130) PlayMatch();
            else StopCrowd();
            if (Time.timeScale<=0 || player.IsSwimming || PhotoMode.CapturesInput || FieldTerminal.CapturesInput) return;
            if (!input) input=player.GetComponent<PlayerInputHandler>();
            if (!input || !input.CanProcessInput() || input.ActivityCapturesInput) return;
            bool use=Keyboard.current?.eKey.wasPressedThisFrame==true || Gamepad.current?.buttonWest.wasPressedThisFrame==true;
            if (seat)
            {
                prompt="E / X    Stand up";
                if (use || player.PickupSeat!=seat) Stand();
                return;
            }
            if (player.PickupSeat) return;
            bool below=(street.position-p).sqrMagnitude<12;
            if (below || (lift.position-p).sqrMagnitude<6)
            {
                prompt=below?"E / X    Stadium   •   Main stand":"E / X    Return to street";
                if (use && player.TryGetComponent<CharacterController>(out var body) && body.enabled)
                {
                    body.enabled=false;
                    player.transform.SetPositionAndRotation(below?Aisle:street.position+Vector3.up*.15f,transform.rotation*Quaternion.Euler(0,below?0:180,0));
                    player.CharacterVelocity=Vector3.zero;
                    body.enabled=true;
                }
                return;
            }
            Transform nearest=null;
            float best=10;
            foreach(var t in seats)
            {
                float distance=(p-t.position).sqrMagnitude;
                if(distance<best) { best=distance; nearest=t; }
            }
            if (!nearest) return;
            prompt="E / X    Sit and watch   •   " + CityName + " vs Aurora";
            if (!use || !player.EnterPickupSeat(nearest,false)) return;
            seat=nearest;
            if (player.TryGetComponent<PlayerWeaponsManager>(out var gear) && gear.WeaponParentSocket && gear.WeaponParentSocket.gameObject.activeSelf)
            {
                weapon=gear.WeaponParentSocket.gameObject;
                weapon.SetActive(false);
            }
        }

        void Stand()
        {
            if (seat && player && player.PickupSeat==seat) player.LeavePickupSeat(Aisle);
            if (weapon) weapon.SetActive(true);
            weapon=null;
            seat=null;
        }

        void OnGUI()
        {
            if (prompt==null) return;
            GUI.Box(new Rect(Screen.width*.5f-180,Screen.height*.8f,360,29),prompt);
            if (seat) GUI.Box(new Rect(Screen.width*.5f-175,60,350,28),Score());
        }

        void OnDisable() { StopCrowd(); RestoreOutsideAmbience(); Stand(); }
        void OnDestroy()
        {
            foreach(var animation in animations) animation?.Dispose();
            foreach(var item in owned)
                if (item)
                {
                    if (Application.isPlaying) Destroy(item);
                    else DestroyImmediate(item);
                }
        }
    }
}
