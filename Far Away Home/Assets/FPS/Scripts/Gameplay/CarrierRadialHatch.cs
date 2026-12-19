using Unity.FPS.Gameplay;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    public sealed class CarrierRadialHatch : MonoBehaviour
    {
        readonly Transform[] petals = new Transform[6];
        readonly Vector3[] travel = new Vector3[6];
        readonly Mesh[] meshes = new Mesh[6];
        BoxCollider seal;
        PlayerCharacterController player;
        AudioSource motor;
        float open,holdUntil;
        bool opening;

        internal void Build(Material alloy,Material dark,Material glow)
        {
            var vertices=new Vector3[]{new(-.95f,-1.55f,0),new(.95f,-1.55f,0),new(1.63f,0,0),new(.95f,1.55f,0),new(-.95f,1.55f,0),new(-1.63f,0,0)};
            for(int i=0;i<6;i++)
            {
                Vector3 a=vertices[i],b=vertices[(i+1)%6],mid=(a+b)*.5f;
                var part=new GameObject("Retracting pressure leaf "+(i+1));part.transform.SetParent(transform,false);
                var mesh=new Mesh{name="Original segmented pressure leaf"};
                mesh.vertices=new[]{Vector3.zero,a,b,Vector3.forward*.14f,a+Vector3.forward*.14f,b+Vector3.forward*.14f};
                mesh.triangles=new[]{0,2,1,3,4,5,0,1,4,0,4,3,1,2,5,1,5,4,2,0,3,2,3,5};mesh.RecalculateNormals();mesh.RecalculateBounds();meshes[i]=mesh;
                part.AddComponent<MeshFilter>().sharedMesh=mesh;part.AddComponent<MeshRenderer>().sharedMaterial=i%2==0?alloy:dark;
                petals[i]=part.transform;travel[i]=mid.normalized*1.72f;
                var direction=b-a;var rotation=Quaternion.Euler(0,0,Mathf.Atan2(direction.y,direction.x)*Mathf.Rad2Deg);
                Block("Reinforced hatch collar",mid,new Vector3(direction.magnitude+.15f,.23f,.40f),rotation,dark,false);
                Block("Status lighting",mid*1.045f-Vector3.forward*.23f,new Vector3(direction.magnitude,.047f,.045f),rotation,glow,false);
                Block("Leaf reinforcing rail",mid*.58f-Vector3.forward*.045f,new Vector3(.65f,.11f,.07f),rotation,alloy,false,part.transform);
            }
            // Fixed corner infill keeps the rectangular bulkhead fully sealed around the aperture.
            foreach(int side in new[]{-1,1}) foreach(int vertical in new[]{-1,1})
                Block("Hatch corner armor",new Vector3(side*1.43f,vertical*1.24f,0),new Vector3(.42f,.83f,.32f),Quaternion.identity,dark,true);
            seal=gameObject.AddComponent<BoxCollider>();seal.size=new Vector3(3.2f,3.2f,.25f);
            motor=CarrierSound.Emitter(gameObject,12f);
        }
        void Block(string name,Vector3 p,Vector3 size,Quaternion rotation,Material material,bool collision,Transform parent=null)
        {
            var obj=GameObject.CreatePrimitive(PrimitiveType.Cube);obj.name=name;obj.transform.SetParent(parent?parent:transform,false);obj.transform.localPosition=p;obj.transform.localRotation=rotation;obj.transform.localScale=size;
            obj.GetComponent<MeshRenderer>().sharedMaterial=material;obj.GetComponent<Collider>().enabled=collision;
        }
        void Update()
        {
            if(!seal)return;
            if(!player)player=FindAnyObjectByType<PlayerCharacterController>();
            if(player&&Near(player.transform.position))holdUntil=Time.time+1.1f;
            bool target=Time.time<holdUntil;
            if(target!=opening){opening=target;if(motor)motor.PlayOneShot(CarrierSound.Motor,.55f);}
            open=Mathf.MoveTowards(open,target?1:0,2.4f*Time.deltaTime);
            seal.enabled=open<.93f;
            for(int i=0;i<petals.Length;i++)
            {
                if(!petals[i])continue;
                petals[i].localPosition=travel[i]*Mathf.SmoothStep(0,1,open);
                petals[i].gameObject.SetActive(open<.98f);
            }
        }
        bool Near(Vector3 position)
        {
            var p=transform.InverseTransformPoint(position);return Mathf.Abs(p.x)<1.9f&&Mathf.Abs(p.z)<3f&&Mathf.Abs(p.y)<2.6f;
        }
        void OnDestroy(){foreach(var mesh in meshes)if(mesh){if(Application.isPlaying)Destroy(mesh);else DestroyImmediate(mesh);}}
    }
}
