using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    /// <summary>One combined emissive mesh, reusable feedback, and close-range material detail. No extra realtime lights.</summary>
    public sealed class TrainingRangePresentation:MonoBehaviour
    {
        BotTrainingRange range;Material floorMaterial,wallMaterial,signalMaterial;Texture2D surface;
        AudioSource audioSource;AudioClip hitTone,readyTone;float lastTone=-10,flashUntil;
        readonly List<Mesh> meshes=new();readonly Dictionary<Renderer,Material> originals=new();
        readonly List<Material> owned=new();GameObject detail;GUIStyle hitStyle;
        void Start()
        {
            range=GetComponent<BotTrainingRange>();surface=BuildSurface();
            floorMaterial=Make("Training / machined deck",new Color(.23f,.29f,.32f),.55f,.3f);floorMaterial.mainTexture=surface;floorMaterial.mainTextureScale=new Vector2(10,12);
            wallMaterial=Make("Training / graphite panels",new Color(.27f,.34f,.38f),.65f,.32f);wallMaterial.mainTexture=surface;wallMaterial.mainTextureScale=new Vector2(8,2);
            foreach(var renderer in GetComponentsInChildren<MeshRenderer>())
                if(renderer.name=="Practice deck"||renderer.name=="Entrance apron"||renderer.name=="Backstop"||renderer.name=="West safety wall"||renderer.name=="East safety wall")
                {originals[renderer]=renderer.sharedMaterial;renderer.sharedMaterial=renderer.name.Contains("deck")||renderer.name.Contains("apron")?floorMaterial:wallMaterial;}
            signalMaterial=Make("Training / lane guidance",new Color(.12f,.7f,.66f),.2f,.4f);signalMaterial.EnableKeyword("_EMISSION");signalMaterial.SetColor("_EmissionColor",new Color(.12f,1.2f,1.05f));
            detail=new GameObject("Range calibration / combined trim");detail.transform.SetParent(transform,false);
            var vertices=new List<Vector3>();var triangles=new List<int>();
            void Quad(Vector3 a,Vector3 b,Vector3 c,Vector3 d){int index=vertices.Count;vertices.AddRange(new[]{a,b,c,d});triangles.AddRange(new[]{index,index+1,index+2,index,index+2,index+3});}
            for(int lane=0;lane<3;lane++)
            {
                float x=(lane-1)*8;
                // Floor marks stop before the entrance; guidance never obstructs movement.
                for(int z=-9;z<16;z+=3){Quad(new Vector3(x-2,.028f,z),new Vector3(x-2,.028f,z+1.2f),new Vector3(x-1.91f,.028f,z+1.2f),new Vector3(x-1.91f,.028f,z));Quad(new Vector3(x+1.91f,.028f,z),new Vector3(x+1.91f,.028f,z+1.2f),new Vector3(x+2,.028f,z+1.2f),new Vector3(x+2,.028f,z));}
                // Backstop: large readable lane silhouettes, not lights or transparent particles.
                Quad(new Vector3(x-3.4f,.6f,17.53f),new Vector3(x-3.4f,4.8f,17.53f),new Vector3(x-3.31f,4.8f,17.53f),new Vector3(x-3.31f,.6f,17.53f));
                Quad(new Vector3(x+3.31f,.6f,17.53f),new Vector3(x+3.31f,4.8f,17.53f),new Vector3(x+3.4f,4.8f,17.53f),new Vector3(x+3.4f,.6f,17.53f));
            }
            var mesh=new Mesh{name="Training guidance combined"};mesh.SetVertices(vertices);mesh.SetTriangles(triangles,0);mesh.RecalculateNormals();meshes.Add(mesh);
            detail.AddComponent<MeshFilter>().sharedMesh=mesh;detail.AddComponent<MeshRenderer>().sharedMaterial=signalMaterial;
            audioSource=gameObject.AddComponent<AudioSource>();audioSource.playOnAwake=false;audioSource.spatialBlend=0;audioSource.volume=.23f;
            hitTone=Tone("Training contact",900,.045f);readyTone=Tone("Training ready",520,.18f);
        }
        Material Make(string name,Color color,float metal,float smooth){var mat=new Material(Shader.Find("Universal Render Pipeline/Lit")){name=name,color=color};mat.SetFloat("_Metallic",metal);mat.SetFloat("_Smoothness",smooth);owned.Add(mat);return mat;}
        static Texture2D BuildSurface()
        {
            const int n=256;var pixels=new Color[n*n];for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {uint h=(uint)(x*374761393+y*668265263);h=(h^(h>>13))*1274126177;float grain=(h&255)/255f;float seam=x<3||y<3?.42f:1;float groove=y%32==0?.82f:1;float v=(.78f+grain*.16f)*seam*groove;pixels[y*n+x]=new Color(v,v,v,1);}
            var texture=new Texture2D(n,n,TextureFormat.RGB24,true){name="Original machined panel tile",anisoLevel=4,wrapMode=TextureWrapMode.Repeat};texture.SetPixels(pixels);texture.Apply(true,true);return texture;
        }
        static AudioClip Tone(string name,float hz,float duration)
        {
            const int rate=24000;var samples=new float[(int)(rate*duration)];for(int i=0;i<samples.Length;i++){float t=i/(float)rate;float envelope=Mathf.Sin(Mathf.PI*t/duration);samples[i]=.32f*envelope*envelope*(Mathf.Sin(t*hz*Mathf.PI*2)+.2f*Mathf.Sin(t*hz*Mathf.PI*4));}var clip=AudioClip.Create(name,samples.Length,1,rate,false);clip.SetData(samples,0);return clip;
        }
        public void Contact(bool destroyed)
        {
            flashUntil=Time.unscaledTime+(destroyed?.24f:.11f);
            if(audioSource&&Time.unscaledTime-lastTone>.065f){lastTone=Time.unscaledTime;audioSource.pitch=destroyed?1.35f:1;audioSource.PlayOneShot(hitTone);}
        }
        public void Ready(){if(audioSource&&readyTone){audioSource.pitch=1;audioSource.PlayOneShot(readyTone,.8f);}}
        void OnDisable(){if(detail)detail.SetActive(false);foreach(var pair in originals)if(pair.Key)pair.Key.sharedMaterial=pair.Value;if(audioSource)audioSource.Stop();}
        void OnEnable(){if(detail)detail.SetActive(true);foreach(var pair in originals)if(pair.Key)pair.Key.sharedMaterial=pair.Key.name.Contains("deck")||pair.Key.name.Contains("apron")?floorMaterial:wallMaterial;}
        void OnGUI()
        {
            if(Time.unscaledTime>flashUntil||PhotoMode.IsActive||FieldTerminal.CapturesInput||Event.current.type!=EventType.Repaint)return;
            hitStyle??=new GUIStyle(GUI.skin.label){fontSize=28,alignment=TextAnchor.MiddleCenter};hitStyle.normal.textColor=new Color(.4f,1,.83f);
            GUI.Label(new Rect(Screen.width*.5f-20,Screen.height*.5f-20,40,40),"×",hitStyle);
        }
        void OnDestroy(){foreach(var pair in originals)if(pair.Key)pair.Key.sharedMaterial=pair.Value;foreach(var mat in owned)if(mat)Destroy(mat);foreach(var mesh in meshes)if(mesh)Destroy(mesh);if(surface)Destroy(surface);if(hitTone)Destroy(hitTone);if(readyTone)Destroy(readyTone);if(detail)Destroy(detail);}
    }
}
