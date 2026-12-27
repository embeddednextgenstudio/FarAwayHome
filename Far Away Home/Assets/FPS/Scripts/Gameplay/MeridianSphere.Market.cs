using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed partial class MeridianSphere
    {
        [SerializeField] GameObject flamePrefab, fishPrefab;
        Material charred, pork, fishSkin;
        sealed class Passage
        {
            public Transform frame, destination, left, right;
            public float opening;
        }

        readonly List<Passage> doors = new();
        readonly List<Material> finishes = new();
        Material steel, brass, strip, fire;
        float nextCrossing;

        Material Finish(string label, Color tint, float metallic, float smoothness)
        {
            var material = new Material(Shader.Find("Universal Render Pipeline/Lit"));
            material.name = label;
            material.color = tint;
            material.SetFloat("_Metallic", metallic);
            material.SetFloat("_Smoothness", smoothness);
            finishes.Add(material);
            return material;
        }

        Transform Part(Transform parent, string label, Vector3 position, Vector3 size, Material finish,
            PrimitiveType shape = PrimitiveType.Cube, bool solid = false)
        {
            var item = GameObject.CreatePrimitive(shape);
            item.name = label;
            item.transform.SetParent(parent,false);
            item.transform.localPosition = position;
            item.transform.localScale = size;
            item.GetComponent<Renderer>().sharedMaterial = finish;
            if (!solid) item.GetComponent<Collider>().enabled = false;
            return item.transform;
        }

        static readonly List<Transform> foodWaste=new();
        readonly List<(Transform scrap,Vector3 start)> papers=new();

        internal static void SeekScraps(Vector3 center,float radius,ref Vector3 goal)
        {
            float best=radius*radius;
            foreach(var food in foodWaste)
            {
                if(!food || Mathf.Abs(food.position.y-center.y)>1.3f) continue;
                float distance=(food.position-center).sqrMagnitude;
                if(distance>=best) continue;
                goal=food.position;
                best=distance;
            }
        }

        void DressStreets()
        {
            foodWaste.RemoveAll(t=>!t);
            var paper=Finish("Faded receipts",new Color(.72f,.67f,.54f),0,.1f);
            var clay=Finish("Chipped terracotta",new Color(.43f,.24f,.16f),0,.08f);
            var ink=Finish("Oxide turquoise",new Color(.04f,.46f,.43f),0,.14f);
            int roles=0;
            var cast=GetComponent<LongwaveResidents>();
            foreach(var box in FindObjectsByType<BoxCollider>(FindObjectsSortMode.None))
            {
                var at=box.bounds.center;
                var rng=new System.Random(Mathf.RoundToInt(at.x*257+at.z*53));
                if(box.name=="Crown cap" && rng.Next(4)==0 && box.bounds.size.z>10)
                {
                    var roost=at-box.transform.forward*(box.transform.lossyScale.z*.5f-3);
                    if(box.Raycast(new Ray(roost+Vector3.up*3,Vector3.down),out var roofHit,5)
                        && !Physics.CheckSphere(roofHit.point+Vector3.up*1.1f,1,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                        DesertRatSpawner.Habitat(transform,roofHit.point,true);
                }
                if((box.name=="Street facade" || box.name=="Rear wall" || box.name=="Tunnel wall") && box.bounds.size.y>3 && box.bounds.center.y<3.6f && (box.name=="Tunnel wall" || rng.Next(3)==0))
                {
                    var normal=box.transform.forward*(box.name=="Street facade"?-1:
                        box.name=="Tunnel wall"?-Mathf.Sign(box.transform.localPosition.z):1);
                    if(!box.Raycast(new Ray(at+normal*2,-normal),out var hit,3)) continue;
                    var mark=new GameObject("Painted orbital sigil").transform;
                    mark.SetParent(transform,false);
                    mark.SetPositionAndRotation(hit.point+normal*.035f,Quaternion.LookRotation(normal));
                    mark.localScale=Vector3.one*1.52f;
                    int count=rng.Next(5,10);
                    for(int i=0;i<count;i++)
                    {
                        var q=Quaternion.Euler(0,0,i*360f/count);
                        Part(mark,"Paint",q*Vector3.up*.62f,new Vector3(1.34f*Mathf.Tan(Mathf.PI/count),.09f,.004f),ink).localRotation=q;
                    }
                    Part(mark,"Slash",Vector3.forward*.005f,new Vector3(2.4f,.12f,.004f),paper).localRotation=Quaternion.Euler(0,0,rng.Next(15,42));
                    for(int i=0;i<4;i++)
                        Part(mark,"Drip",new Vector3(i*.11f-.21f,-.65f,.002f),new Vector3(.018f,.12f+(float)rng.NextDouble()*.4f,.003f),ink);
                }
                if(!box.name.StartsWith("Sidewalk") || papers.Count>=28 || rng.Next(3)!=0) continue;
                var edge=at+box.transform.forward*.81f;
                if(!box.Raycast(new Ray(edge+Vector3.up,Vector3.down),out var top,2)) continue;
                var patch=new GameObject("Curb debris").transform;
                patch.SetParent(transform,false);
                patch.SetPositionAndRotation(top.point,box.transform.rotation);
                if(cast && roles<2 && !Physics.CheckBox(top.point+Vector3.up*1.1f-patch.forward*.7f,
                    new Vector3(.9f,.95f,.89f),patch.rotation,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore))
                    cast.StreetRole(patch,roles++==0,steel);
                for(int j=0;j<10;j++)
                {
                    float size=.045f+.14f*(float)rng.NextDouble();
                    var p=new Vector3((float)rng.NextDouble()*1.8f-.9f,size*.13f,(float)rng.NextDouble()*.44f-.22f);
                    var chip=Part(patch,j==0?"Discarded food":"Paver fragment",p,new Vector3(size,size*.32f,size*.61f),j==0?pork:clay,j==0?PrimitiveType.Sphere:PrimitiveType.Cube);
                    chip.localRotation=Quaternion.Euler(6,rng.Next(180),4);
                    if(j==0) foodWaste.Add(chip);
                }
                var sheet=Part(patch,"Receipt",new Vector3(0,.01f,-.4f),new Vector3(.19f,.003f,.12f),paper);
                papers.Add((sheet,sheet.localPosition));
            }
        }

        void Wind()
        {
            foreach(var (sheet,startAt) in papers)
            {
                if(!sheet || (sheet.position-player.transform.position).sqrMagnitude>1600) continue;
                float t=Time.time+sheet.parent.position.z;
                float gust=Mathf.Pow(Mathf.Max(0,Mathf.Sin(t*.61f)),4);
                sheet.localPosition=startAt+new Vector3(Mathf.Sin(t*.61f-1)*1.25f,.008f+gust*.15f,0);
                sheet.localRotation=Quaternion.Euler(20*gust,32*Mathf.Sin(t),gust*75*Mathf.Sin(t*5));
            }
        }

        void BuildMarket()
        {
            steel = Finish("Brushed lift alloy", new Color(.22f,.28f,.31f), .73f,.47f);
            brass = Finish("Burnished bronze", new Color(.62f,.34f,.13f), .77f,.39f);
            strip = Finish("Amber running lights", new Color(1,.66f,.28f), .1f,.5f);
            strip.EnableKeyword("_EMISSION");
            strip.SetColor("_EmissionColor", new Color(1,.42f,.11f)*1.6f);
            charred = Finish("Seared beef",new Color(.31f,.095f,.04f),0,.38f);
            pork = Finish("Roast pork",new Color(.69f,.31f,.14f),0,.49f);
            fishSkin = Finish("Silver bream",new Color(.47f,.56f,.54f),.34f,.47f);
            var wood = Finish("Oiled walnut",new Color(.29f,.126f,.065f),0,.46f);
            foreach (Transform booth in transform.Find("Food court"))
                if (booth.name=="Dining booth")
                    Part(booth,"Tabletop",new Vector3(0,.84f,0),new Vector3(1.72f,.016f,1.58f),wood,PrimitiveType.Cylinder);
            BuildGrill(transform.Find("Food court/Market grill"),new Vector3(-.74f,1.16f,-.21f));
            StartCoroutine(BeachMarkets());
            DressStreets();
            var shader=Resources.Load<Shader>("GrillHeat");
            if(shader && shader.isSupported){fire=new Material(shader);finishes.Add(fire);}
            if (transform.parent)
            {
                foreach (var name in new[]{"LONGWAVE CLINIC","Street canopy","Canopy light","Sign face"})
                {
                    var previous = transform.parent.Find(name);
                    if (previous) previous.gameObject.SetActive(false);
                }
            }
            foreach (Transform child in cabin)
            {
                if (child.name is "Lift platform" or "Cab roof" or "Back panel" or "Window sill")
                    child.GetComponent<Renderer>().sharedMaterial = steel;
            }
            var liftBase = cabin.localPosition;
            for (int side=-1; side<=1; side+=2)
            {
                var rail = liftBase + new Vector3(side*1.94f,15,1.52f);
                Part(transform,"Lift guide rail",rail,new Vector3(.24f,31,.32f),steel,solid:true);
                Part(transform,"Linear motor",rail+Vector3.back*.18f,new Vector3(.09f,31,.06f),brass);
                Part(cabin,"Guide carriage",new Vector3(side*1.81f,1.53f,1.5f),new Vector3(.41f,2.95f,.48f),steel);
                for (int i=0;i<3;i++)
                    Part(transform,"Landing marker",rail+new Vector3(0,i*13-13.5f,-.23f),new Vector3(.28f,.27f,.07f),strip);
            }
            Part(transform,"Drive housing",liftBase+Vector3.up*30.4f,new Vector3(4.24f,.68f,1.05f),steel);
            var south = transform.Find("Street/South");
            if (south)
            {
                Part(south,"Sealed clinic frontage",new Vector3(0,2.02f,.41f),new Vector3(5.8f,4.1f,.58f),steel,solid:true);
                Part(south,"South lintel",new Vector3(0,3.04f,-.34f),new Vector3(5.75f,.63f,.28f),steel);
            }
        }

        System.Collections.IEnumerator BeachMarkets()
        {
            MeshCollider beach=null;
            while(!beach)
            {
                yield return new WaitForSeconds(1);
                var resort=FindAnyObjectByType<LakeResortWorld>();
                var shore=resort ? resort.transform.Find("Sloping sand beach") : null;
                if(shore) beach=shore.GetComponent<MeshCollider>();
            }
            PlaceCart(beach,0);
            PlaceCart(beach,1);
        }

        void PlaceCart(MeshCollider beach,int index)
        {
            var facing=beach.transform.rotation*Quaternion.Euler(0,90,0);
            string label=index==0?"Beach BBQ fish":"Beach BBQ steak";
            for(int attempt=0;attempt<30;attempt++)
            {
                var location=beach.transform.TransformPoint(-124-attempt%6*2.7f,6,-12-index*19-attempt/6*3);
                if(!beach.Raycast(new Ray(location,Vector3.down),out var hit,9) ||
                   beach.transform.InverseTransformPoint(hit.point).y<.19f) continue;
                var ground=hit.point;
                if(Physics.CheckBox(ground+Vector3.up*1.45f,new Vector3(1.7f,1.27f,1.65f),
                        facing,Physics.DefaultRaycastLayers,QueryTriggerInteraction.Ignore)) continue;
                var cart=new GameObject(label).transform;
                cart.SetParent(transform,false);
                cart.SetPositionAndRotation(ground,facing);
                Part(cart,"Grill counter",Vector3.up*.51f,new Vector3(2.6f,1.02f,.87f),steel,solid:true);
                var enamel=Finish(label+" enamel",index==0?new Color(.045f,.29f,.31f):new Color(.42f,.095f,.04f),.28f,.42f);
                Part(cart,"Enamel apron",new Vector3(0,.61f,.452f),new Vector3(2.49f,.65f,.036f),enamel);
                Part(cart,"Brass counter rim",new Vector3(0,.995f,.45f),new Vector3(2.63f,.062f,.08f),brass);
                Part(cart,"Kick plate",new Vector3(0,.14f,.45f),new Vector3(2.47f,.14f,.036f),brass);
                for(int i=-5;i<=5;i++)
                    Part(cart,"Intake slot",new Vector3(i*.114f,.5f,.479f),new Vector3(.052f,.23f,.026f),steel);
                for(int i=0;i<3;i++)
                {
                    var jar=new Vector3(-1.12f+.135f*i,1.128f,-.21f);
                    Part(cart,"Seasoning",jar,new Vector3(.109f,.108f,.109f),i==0?brass:enamel,PrimitiveType.Cylinder);
                    Part(cart,"Shaker lid",jar+Vector3.up*.116f,new Vector3(.11f,.014f,.11f),steel,PrimitiveType.Cylinder);
                }
                Part(cart,"Extractor hood",Vector3.up*2.35f,new Vector3(2.84f,.22f,1.2f),brass);
                Part(cart,"Hood fascia",new Vector3(0,2.35f,.611f),new Vector3(2.81f,.207f,.045f),enamel);
                var sign=new GameObject("Menu").AddComponent<TextMesh>();
                sign.transform.SetParent(cart,false);
                sign.transform.SetLocalPositionAndRotation(new Vector3(0,2.35f,.645f),Quaternion.Euler(0,180,0));
                sign.anchor=TextAnchor.MiddleCenter;
                sign.fontSize=64;
                sign.characterSize=.019f;
                sign.color=new Color(1,.89f,.65f);
                sign.text=index==0?"TIDE   /   GRILLED BREAM     12 CR":"EMBER   /   BBQ STEAK     12 CR";
                Part(cart,"Task light",Vector3.up*2.21f,new Vector3(2.4f,.05f,.12f),strip);
                for(int side=-1;side<=1;side+=2)
                    Part(cart,"Post",new Vector3(1.23f*side,1.65f,-.36f),new Vector3(.08f,1.36f,.08f),steel);
                BuildGrill(cart,Vector3.up*1.02f,index);
                if (TryGetComponent<LongwaveResidents>(out var residents))
                    residents.StaffCart(cart,index);
                var counter=Part(cart,"Order",new Vector3(.96f,1.16f,.29f),new Vector3(.34f,.27f,.11f),brass);
                input.RegisterContextInteraction(this,counter,label+" · 12 credits",
                    2.8f,64,()=>Ready && FreeRoamEconomy.Instance,()=>Meal(12),true,true);
                break;
            }
        }

        void BuildGrill(Transform parent,Vector3 origin,int menu=-1)
        {
            Part(parent,"Firebox",origin+Vector3.up*.1f,new Vector3(1.55f,.2f,.56f),steel);
            var embers=Finish("Charcoal",new Color(.18f,.035f,.009f),0,.12f);
            embers.EnableKeyword("_EMISSION");
            embers.SetColor("_EmissionColor",new Color(.8f,.065f,.003f));
            Part(parent,"Coals",origin+Vector3.up*.21f,new Vector3(1.46f,.04f,.47f),embers);
            for(int i=-8;i<=8;i++)
                Part(parent,"Grate",origin+new Vector3(i*.088f,.27f,0),new Vector3(.027f,.033f,.54f),steel);
            if(fire)
            {
                for(int row=-1;row<=1;row++)
                {
                    var sheet=Part(parent,"Flame front",origin+new Vector3(0,.51f,row*.154f),
                        new Vector3(1.42f,.6f,1),fire,PrimitiveType.Quad);
                    sheet.localRotation=Quaternion.Euler(row*10,0,0);
                    sheet.GetComponent<Renderer>().shadowCastingMode=UnityEngine.Rendering.ShadowCastingMode.Off;
                }
            }
            else if(flamePrefab)
            {
                var flame=Instantiate(flamePrefab,parent,false);
                flame.transform.localPosition=origin+Vector3.up*.29f;
                flame.SetActive(true);
                foreach(var particles in flame.GetComponentsInChildren<ParticleSystem>(true))
                {
                    var main=particles.main;
                    main.loop=true;
                    particles.Play();
                }
            }
            for(int i=0;menu!=0 && i<2;i++)
            {
                var pos=origin+new Vector3(-.53f+i*.42f,.321f,0);
                Part(parent,i==0?"Steak":"Pork chop",pos,new Vector3(.36f,.104f,.4f),i==0?charred:pork,PrimitiveType.Sphere);
                for(int j=-2;j<=2;j++)
                    Part(parent,"Sear",pos+new Vector3(j*.05f,.05f-j*j*.002f,0),new Vector3(.014f,.007f,.21f),steel);
            }
            if (menu==1 || !fishPrefab) return;
            var fish=Instantiate(fishPrefab,parent,false);
            fish.transform.localPosition=origin+new Vector3(menu==0?0:.42f,.34f,0);
            fish.transform.localRotation=Quaternion.Euler(0,90,90);
            var skin=fish.GetComponentInChildren<Renderer>();
            if (!skin || skin.bounds.size.magnitude<.001f) return;
            skin.sharedMaterial=fishSkin;
            fish.transform.localScale*=.55f/skin.bounds.size.magnitude;
            fish.transform.position+=parent.TransformPoint(origin+new Vector3(menu==0?0:.42f,.35f,0))-skin.bounds.center;
        }

        void AddDoor(Transform frame, Transform destination)
        {
            var door = new Passage { frame=frame, destination=destination };
            Part(frame,"Airlock recess",new Vector3(0,1.33f,-.41f),new Vector3(3.56f,2.66f,.05f),steel);
            for(int i=-1;i<=1;i++)
                Part(frame,"Threshold guide",new Vector3(0,1.36f+i*.21f,-.45f),new Vector3(.55f-.12f*i,.026f,.018f),strip);
            foreach (Transform child in frame)
                if (child.name.StartsWith("Sign") && child.localPosition.y < 2) child.gameObject.SetActive(false);
            for (int side=-1;side<=1;side+=2)
            {
                var leaf = Part(frame,"Sliding leaf",new Vector3(side*.89f,1.33f,-.57f),new Vector3(1.78f,2.65f,.11f),steel);
                Part(leaf,"Edge light",new Vector3(-side*.46f,0,-.55f),new Vector3(.025f,.87f,.11f),strip);
                Part(leaf,"Inset",new Vector3(0,.15f,-.54f),new Vector3(.67f,.33f,.1f),brass);
                if (side<0) door.left=leaf;
                else door.right=leaf;
            }
            doors.Add(door);
        }

        void UpdateDoors()
        {
            Wind();
            if (!player) return;
            Passage nearest = null;
            float best = 4.5f;
            foreach (var door in doors)
            {
                var local = door.frame.InverseTransformPoint(player.transform.position);
                if (Mathf.Abs(local.y)>1.3f || Mathf.Abs(local.x)>1.78f || local.z>.35f) continue;
                float distance = -local.z + Mathf.Abs(local.x)*.6f;
                if (distance >= best) continue;
                best = distance;
                nearest = door;
            }
            foreach (var door in doors)
            {
                if (door!=nearest && door.opening==0) continue;
                door.opening=Mathf.MoveTowards(door.opening,door==nearest?1:0,Time.deltaTime*3);
                var offset=Vector3.right*(.89f+1.79f*Mathf.SmoothStep(0,1,door.opening));
                door.left.localPosition=new Vector3(0,1.33f,-.57f)-offset;
                door.right.localPosition=new Vector3(0,1.33f,-.57f)+offset;
            }
            if(nearest==null) return;
            var arrival=nearest.destination.Find("Arrival");
            var eye=nearest.frame.InverseTransformPoint(player.PlayerCamera.transform.position);
            if(Ready && Time.time>=nextCrossing && nearest.opening>.8f && -eye.z<1.26f && Mathf.Abs(eye.x)<1.38f)
            {
                BeginCrossing(arrival);
            }
        }

        float shade;
        void BeginCrossing(Transform arrival)
        {
            if(arrival && Ready && Time.time>=nextCrossing) StartCoroutine(Crossing(arrival));
        }

        System.Collections.IEnumerator Crossing(Transform arrival)
        {
            nextCrossing=Time.time+.85f;
            while(shade<1){shade=Mathf.MoveTowards(shade,1,Time.unscaledDeltaTime*8);yield return null;}
            Transfer(arrival);
            yield return null;
            while(shade>0){shade=Mathf.MoveTowards(shade,0,Time.unscaledDeltaTime*5);yield return null;}
        }

        void ReleaseMarket()
        {
            foodWaste.RemoveAll(t=>!t || t.IsChildOf(transform));
            foreach(var material in finishes) Destroy(material);
        }
    }
}
