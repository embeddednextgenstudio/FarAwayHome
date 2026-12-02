using Unity.FPS.Game;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

namespace FarAwayHome.Gameplay
{
    public sealed partial class FieldTerminal
    {
        const int PreviewLayer=31;
        string detailItem, builtItem;
        WeaponController detailWeapon, builtWeapon;
        Camera detailCamera;
        RenderTexture detailTarget;
        Transform detailAnchor, detailVisual;
        Material detailMain, detailAccent;
        float nextDetailFrame;

        void UpdateItemDetail()
        {
            if (page is not (Page.Inventory or Page.WeaponShop) || string.IsNullOrEmpty(detailItem))
            {
                if(detailAnchor)detailAnchor.gameObject.SetActive(false);
                return;
            }
            if(!detailAnchor)CreateItemStage();
            detailAnchor.gameObject.SetActive(true);
            if(builtItem!=detailItem||builtWeapon!=detailWeapon)BuildItemDetail();
            if(Time.unscaledTime<nextDetailFrame)return;
            nextDetailFrame=Time.unscaledTime+.085f;
            detailVisual.localRotation=Quaternion.Euler(9f,28f+Time.unscaledTime*24f,0);
            var request=new UniversalRenderPipeline.SingleCameraRequest{destination=detailTarget};
            RenderPipeline.SubmitRenderRequest(detailCamera,request);
        }

        void CreateItemStage()
        {
            detailAnchor=new GameObject("Commlink inventory display studio").transform;
            detailAnchor.SetParent(transform,true);
            detailAnchor.position=new Vector3(0,-50000,0);
            var cameraObject=new GameObject("Inventory item view");
            cameraObject.transform.SetParent(detailAnchor,false);
            cameraObject.transform.localPosition=new Vector3(0f,.42f,-3.2f);
            cameraObject.transform.localRotation=Quaternion.Euler(7.5f,0f,0f);
            detailCamera=cameraObject.AddComponent<Camera>();
            detailCamera.enabled=false;
            detailCamera.cullingMask=1<<PreviewLayer;
            detailCamera.clearFlags=CameraClearFlags.SolidColor;
            detailCamera.backgroundColor=new Color(.028f,.065f,.093f);
            detailCamera.nearClipPlane=.15f;
            detailCamera.farClipPlane=6f;
            detailCamera.orthographic=true;
            detailCamera.orthographicSize=.91f;
            detailTarget=new RenderTexture(320,216,16,RenderTextureFormat.ARGB32){name="Commlink 3D item preview"};
            detailTarget.Create();
            var shader=Shader.Find("Universal Render Pipeline/Unlit");
            if(shader)
            {
                detailMain=new Material(shader){color=new Color(.30f,.56f,.64f)};
                detailAccent=new Material(shader){color=new Color(.76f,.94f,.98f)};
            }
        }

        void BuildItemDetail()
        {
            if(detailVisual)Destroy(detailVisual.gameObject);
            detailVisual=new GameObject("Inventory display turntable").transform;
            detailVisual.SetParent(detailAnchor,false);
            var model=new GameObject("Selected object").transform;
            model.SetParent(detailVisual,false);
            builtItem=detailItem;builtWeapon=detailWeapon;
            if (detailWeapon && detailWeapon.UsesCleanPresentation)
            {
                model.gameObject.layer = PreviewLayer;
                FAHArmoryPresentation.Build(model, detailWeapon.WeaponName);
                return;
            }
            if(detailWeapon&&CopyWeaponVisual(model,detailWeapon.transform))return;
            if(!detailMain)return;
            bool garment=detailItem.StartsWith("wear-")||detailItem==Jacket||detailItem=="swim-bikini";
            if(detailItem=="wear-glasses")
            {
                Shape(model,PrimitiveType.Cube,new Vector3(-.32f,0,0),new Vector3(.54f,.35f,.045f),detailMain);
                Shape(model,PrimitiveType.Cube,new Vector3(.32f,0,0),new Vector3(.54f,.35f,.045f),detailMain);
                Shape(model,PrimitiveType.Cube,Vector3.zero,new Vector3(.22f,.06f,.08f),detailAccent);
                for(int i=-1;i<=1;i+=2)Shape(model,PrimitiveType.Cube,new Vector3(i*.57f,.08f,.26f),new Vector3(.055f,.065f,.56f),detailAccent);
            }
            else if(detailItem=="wear-shoes")
            {
                for(int i=-1;i<=1;i+=2)
                {
                    Shape(model,PrimitiveType.Sphere,new Vector3(i*.29f,.01f,0),new Vector3(.43f,.31f,.93f),detailMain);
                    Shape(model,PrimitiveType.Cube,new Vector3(i*.29f,-.10f,.05f),new Vector3(.40f,.09f,.72f),detailAccent);
                }
            }
            else if(garment)
            {
                bool twoPiece=detailItem=="swim-bikini"||detailItem=="wear-base";
                if(twoPiece)
                {
                    for(int i=-1;i<=1;i+=2)Shape(model,PrimitiveType.Sphere,new Vector3(i*.23f,.35f,0),new Vector3(.46f,.31f,.14f),detailMain);
                    Shape(model,PrimitiveType.Cube,new Vector3(0,-.30f,.0f),new Vector3(.78f,.33f,.11f),detailMain);
                    Shape(model,PrimitiveType.Cube,new Vector3(0,-.16f,.0f),new Vector3(.80f,.055f,.12f),detailAccent);
                }
                else
                {
                    Shape(model,PrimitiveType.Cube,Vector3.zero,new Vector3(.86f,1.05f,.19f),detailMain);
                    Shape(model,PrimitiveType.Cube,new Vector3(0,.12f,-.106f),new Vector3(.03f,.58f,.022f),detailAccent);
                }
            }
            else if(detailItem==Water||detailItem==FreeRoamEconomy.Milk)
            {
                Shape(model,PrimitiveType.Cylinder,new Vector3(0,-.053f,0),new Vector3(.57f,.49f,.57f),detailMain);
                Shape(model,PrimitiveType.Cylinder,new Vector3(0,.52f,0),new Vector3(.29f,.095f,.29f),detailAccent);
            }
            else
            {
                Shape(model,PrimitiveType.Cube,Vector3.zero,new Vector3(.91f,.60f,.25f),detailMain);
                Shape(model,PrimitiveType.Cube,new Vector3(0,.06f,-.13f),new Vector3(.66f,.16f,.025f),detailAccent);
            }
        }

        bool CopyWeaponVisual(Transform model,Transform source)
        {
            bool found=false;
            var bounds=new Bounds();
            foreach(var part in source.GetComponentsInChildren<MeshFilter>(true))
            {
                if(!part.sharedMesh||!part.TryGetComponent<MeshRenderer>(out var renderer)||!renderer.enabled||
                    part.name.ToLowerInvariant().Contains("arm"))continue;
                var relative=source.worldToLocalMatrix*part.transform.localToWorldMatrix;
                var meshObject=new GameObject("Inventory display weapon");
                meshObject.layer=PreviewLayer;
                meshObject.transform.SetParent(model,false);
                meshObject.transform.SetLocalPositionAndRotation(relative.GetColumn(3),relative.rotation);
                meshObject.transform.localScale=relative.lossyScale;
                meshObject.AddComponent<MeshFilter>().sharedMesh=part.sharedMesh;
                var copy=meshObject.AddComponent<MeshRenderer>();
                copy.sharedMaterials=renderer.sharedMaterials;
                if(!found){bounds=copy.bounds;found=true;}else bounds.Encapsulate(copy.bounds);
            }
            if(!found)return false;
            Vector3 center=detailVisual.InverseTransformPoint(bounds.center);
            float scale=1.66f/Mathf.Max(.05f,Mathf.Max(bounds.size.x,bounds.size.y,bounds.size.z));
            model.localScale=Vector3.one*scale;
            model.localPosition=-center*scale;
            return true;
        }

        static void Shape(Transform parent,PrimitiveType kind,Vector3 at,Vector3 size,Material paint)
        {
            var shape=GameObject.CreatePrimitive(kind);
            shape.name="Inventory display item";
            shape.layer=PreviewLayer;
            shape.transform.SetParent(parent,false);
            shape.transform.localPosition=at;
            shape.transform.localScale=size;
            shape.GetComponent<Collider>().enabled=false;
            shape.GetComponent<Renderer>().sharedMaterial=paint;
        }

        void DisposeItemDetail()
        {
            if(detailAnchor)Destroy(detailAnchor.gameObject);
            if(detailTarget){detailTarget.Release();Destroy(detailTarget);}
            if(detailMain)Destroy(detailMain);
            if(detailAccent)Destroy(detailAccent);
        }
    }
}
