using System;
using System.Collections.Generic;
using System.Reflection;
using UnityEngine;
public sealed class StudioAvatar : MonoBehaviour
{
    GameObject avatar;
    Component dca;
    Camera cameraView;
    RenderTexture texture;
    float angle, distance = 3.4f;
    public RenderTexture Texture => texture;
    public bool Available => dca != null;
    void Awake()
    {
        texture = new RenderTexture(1024,1024,24);
        var c = new GameObject("Studio camera"); c.transform.SetParent(transform);
        cameraView = c.AddComponent<Camera>(); cameraView.targetTexture = texture;
        cameraView.clearFlags = CameraClearFlags.SolidColor; cameraView.backgroundColor = new Color(.13f,.17f,.22f);
        cameraView.fieldOfView = 40;
        var light = new GameObject("Studio key light"); light.transform.SetParent(transform);
        light.transform.rotation = Quaternion.Euler(35,-35,0); var l = light.AddComponent<Light>(); l.type=LightType.Directional; l.intensity=1.5f;
        Frame();
    }
    public void Open(StudioCharacter character)
    {
        if(avatar) { avatar.SetActive(false); Destroy(avatar); }
        dca=null;
        var prefab=Resources.Load<GameObject>("StudioAvatar");
        if(!prefab) { Debug.LogWarning("Run Studio/Install UMA from game before building."); return; }
        avatar=Instantiate(prefab, Vector3.zero, Quaternion.identity);
        foreach(var c in avatar.GetComponentsInChildren<Component>(true))
            if(c && c.GetType().FullName=="UMA.CharacterSystem.DynamicCharacterAvatar") { dca=c; break; }
        if(!Available) return;
        try {
            Call("ChangeRace",character.race,true);
            if(!string.IsNullOrEmpty(character.umaDefinition)) Call("LoadAvatarDefinition",character.umaDefinition,false,true,true,true,false);
            Call("BuildCharacter",true,false,true,true);
        } catch(Exception e) { Debug.LogException(e); }
    }
    object Call(string name, params object[] args)
    {
        if(!Available) return null;
        foreach(var m in dca.GetType().GetMethods(BindingFlags.Public|BindingFlags.Instance))
        {
            if(m.Name!=name) continue;
            var p=m.GetParameters(); if(p.Length!=args.Length) continue;
            bool ok=true; for(int i=0;i<p.Length;i++) if(args[i]!=null && !p[i].ParameterType.IsInstanceOfType(args[i])) ok=false;
            if(ok) return m.Invoke(dca,args);
        }
        throw new MissingMethodException(name);
    }
    public Dictionary<string,float> DNA() { try { return Call("GetDNAValues",new object[]{null}) as Dictionary<string,float>; } catch { return null; } }
    public void SetDNA(string key,float value) { try { Call("SetDNA",key,value,true); } catch(Exception e) { Debug.LogException(e); } }
    public string Definition() => Call("GetAvatarDefinitionString",false,false) as string ?? "";
    public void Orbit(float delta) { angle+=delta*.5f; Frame(); }
    public void Zoom(float delta) { distance=Mathf.Clamp(distance+delta*.025f,1.3f,6f); Frame(); }
    void Frame() { var target=Vector3.up*.95f; cameraView.transform.position=target+Quaternion.Euler(0,angle,0)*new Vector3(0,.15f,-distance); cameraView.transform.LookAt(target); }
    void OnDestroy() { if(avatar) Destroy(avatar); if(texture) { texture.Release(); Destroy(texture); } }
}
