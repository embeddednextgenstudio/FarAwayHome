#if UNITY_EDITOR
using System.IO;
using UnityEditor;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.Rendering.Universal;

/// <summary>Renders the live Mars sky shader's weather states without entering Play Mode or saving a scene.</summary>
public static class FAHIndustrialSkyPreview
{
    [MenuItem("Tools/Far Away Home/World/Preview Industrial Weather Sky")]
    public static void RenderPreview()
    {
        var shader=AssetDatabase.LoadAssetAtPath<Shader>("Assets/FPS/Resources/AnimeMarsSky.shader");
        if(!shader||!shader.isSupported||ShaderUtil.ShaderHasError(shader))
        {Debug.LogError("The living weather sky shader is unavailable.");return;}
        const int width=640,height=360;
        var root=new GameObject("Temporary weather sky preview") { hideFlags=HideFlags.HideAndDontSave };
        var camera=root.AddComponent<Camera>();
        camera.enabled=false;
        camera.clearFlags=CameraClearFlags.Skybox;
        camera.cullingMask=0;
        camera.allowHDR=true;
        camera.farClipPlane=5000f;
        camera.fieldOfView=65f;
        camera.transform.rotation=Quaternion.Euler(-14f,0f,0f);
        var data=camera.GetUniversalAdditionalCameraData();
        data.renderPostProcessing=true;
        data.volumeLayerMask=0;
        var material=new Material(shader) { hideFlags=HideFlags.HideAndDontSave };
        root.AddComponent<Skybox>().material=material;
        var target=new RenderTexture(width,height,24,RenderTextureFormat.ARGB32);
        var panel=new Texture2D(width,height,TextureFormat.RGB24,false);
        var sheet=new Texture2D(width*4,height*2,TextureFormat.RGB24,false);
        var previous=RenderTexture.active;
        try
        {
            // Top row: sunny day, sunset, night, rain. Bottom row: snow, thunderstorm, lightning flash, dust storm.
            var states=new[] {
                new[]{1f,0f,0f,0f,0f},new[]{.82f,.12f,0f,0f,0f},new[]{0f,0f,0f,0f,0f},new[]{1f,.77f,0f,0f,0f},
                new[]{1f,.87f,.82f,0f,0f},new[]{1f,1f,0f,0f,0f},new[]{1f,1f,0f,0f,.9f},new[]{1f,0f,0f,.88f,0f}
            };
            for(int i=0;i<states.Length;i++)
            {
                var state=states[i];
                material.SetFloat("_Daylight",state[0]);material.SetFloat("_CloudCover",state[1]);
                material.SetFloat("_Snow",state[2]);material.SetFloat("_Dust",state[3]);material.SetFloat("_Lightning",state[4]);
                material.SetFloat("_Twilight",i==1?.88f:i==7?.18f:0f);
                material.SetVector("_SunDirection",i==2?new Vector4(.48f,-.5f,.85f,0):i==1?new Vector4(.48f,.10f,.85f,0):new Vector4(.48f,.44f,.85f,0));
                var request=new UniversalRenderPipeline.SingleCameraRequest { destination=target };
                if(!RenderPipeline.SupportsRenderRequest(camera,request)) throw new System.InvalidOperationException("URP camera render requests unavailable.");
                RenderPipeline.SubmitRenderRequest(camera,request);
                RenderTexture.active=target;
                panel.ReadPixels(new Rect(0,0,width,height),0,0);
                panel.Apply();
                sheet.SetPixels32((i%4)*width,(1-i/4)*height,width,height,panel.GetPixels32());
            }
            sheet.Apply();
            Directory.CreateDirectory("Logs");
            File.WriteAllBytes("Logs/IndustrialWeatherPreview.png",sheet.EncodeToPNG());
            Debug.Log("Rendered eight industrial weather states to Logs/IndustrialWeatherPreview.png");
        }
        finally
        {
            RenderTexture.active=previous;
            Object.DestroyImmediate(root);
            Object.DestroyImmediate(material);
            Object.DestroyImmediate(target);
            Object.DestroyImmediate(panel);
            Object.DestroyImmediate(sheet);
        }
    }
}
#endif
