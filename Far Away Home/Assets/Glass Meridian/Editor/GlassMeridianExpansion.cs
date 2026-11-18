using System.Collections.Generic;
using System.Linq;
using FarAwayHome.World;
using UnityEditor;
using UnityEditor.SceneManagement;
using UnityEngine;
using UnityEngine.Rendering;
using UnityEngine.SceneManagement;

internal static partial class GlassMeridianBuilder
{
    static readonly int[] OuterGrid={-252,-180,-108,-72,0,72,108,180,252};
    static readonly string[][] OuterNames=
    {
        new[]{"Ferrite Customs","Kestrel Yard","Oxbow Works","Copperhouse","Lode Atelier","Metric Forge","Tinvale Supply","Helix Assembly","Form Foundry","Gannet Station","Ferro Cooperative","Carbon Loom"},
        new[]{"Iris Tower","Spindle Hotel","Violet Transit","Darkwater Labs","Arclight Union","Cerulean Hall","Neon Archive","Prism Offices","Quartz Bank","Delta Studios","Vantage Plaza","Atlas House"},
        new[]{"Valve Diner","Transit Clinic","Orbit Works","Relay School","Mercury Baths","Nacre Court","Dusk Library","Pump Station","Basalt Market","Nocturne Hotel","Skyglass Cooperative","Porous Gardens"},
        new[]{"Cloud Terminal","Aperture Trade","Cinder Medical","Solstice Lodging","Quench Works","Drydock Logistics","Lighthouse Market","Mossline Suites","Palinode Records","Spectra Offices","Argon Studio","Kite Exchange"}
    };

    [MenuItem("Tools/Far Away Home/World/Expand Glass Meridian")]
    static void ExpandCity()
    {
        var s=SceneManager.GetActiveScene();
        if(s.path!=ScenePath||EditorApplication.isPlaying)
        {Debug.LogError("Open Glass Meridian in Edit mode.");return;}
        var city=GameObject.Find("GLASS MERIDIAN").transform;
        if(city.Find("Outer boroughs"))return;
        CreateMaterials();
        var outer=Group(city,"Outer boroughs",Vector3.zero);
        Undo.RegisterCreatedObjectUndo(outer.gameObject,"Expand Glass Meridian");
        Box(outer,"Outer foundations",new Vector3(0,-1.105f,0),new Vector3(534,2,534),black);
        var network=Group(outer,"Orbital street grid",Vector3.zero);
        for(int i=0;i<OuterGrid.Length;i++)
        for(int j=0;j<OuterGrid.Length;j++)
        {
            int x=OuterGrid[i],z=OuterGrid[j];
            if(!Central(x)||!Central(z))
            {
                SolidRoad(network,"Outer junction",new Vector3(x,-.101f,z),new Vector3(12,.28f,12));
                if((i+j)%2==0)
                {
                    Crossing(network,new Vector3(x,0,z-4.7f),false);
                    Crossing(network,new Vector3(x+4.7f,0,z),true);
                }
                if(i>0&&i<8&&j>0&&j<8&&(i+j)%2==0)
                {
                    Signal(network,new Vector3(x-7,0,z-7),0,false);
                    Signal(network,new Vector3(x+7,0,z-7),90,true);
                }
            }
            if(i<8&&(!Central(x)||!Central(OuterGrid[i+1])||!Central(z)))
            {
                float center=(x+OuterGrid[i+1])*.5f;
                RoadSegment(network,new Vector3(center,0,z),OuterGrid[i+1]-x-12,false);
                Streetlamp(network,new Vector3(center,.15f,z-7),Quaternion.Euler(0,90,0));
            }
            if(j<8&&(!Central(x)||!Central(z)||!Central(OuterGrid[j+1])))
            {
                float center=(z+OuterGrid[j+1])*.5f;
                RoadSegment(network,new Vector3(x,0,center),OuterGrid[j+1]-z-12,true);
                if(center!=144||x!=108&&x!=252)Streetlamp(network,new Vector3(x+7,.15f,center),Quaternion.identity);
            }
        }

        var boroughs=new Transform[4];
        string[] labels={"Tern Foundries","Prism Heights","Valve Gardens","Cloud Terminal"};
        for(int i=0;i<4;i++)boroughs[i]=Group(outer,labels[i],Vector3.zero);
        var parcel=new int[4];
        for(int z=0;z<8;z++)
        for(int x=0;x<8;x++)
        {
            if(x>=2&&x<6&&z>=2&&z<6)continue;
            float cx=(OuterGrid[x]+OuterGrid[x+1])*.5f, cz=(OuterGrid[z]+OuterGrid[z+1])*.5f;
            int quarter=(cz>0?2:0)+(cx>0?1:0);
            int id=parcel[quarter]++;
            bool freight=z==6&&x>=6;
            if(freight)cz=130;
            float width=OuterGrid[x+1]-OuterGrid[x]<40?22:34+(id*7)%13;
            float depth=freight?18:OuterGrid[z+1]-OuterGrid[z]<40?22:32+(id*5)%12;
            var accent=quarter==0?amber:quarter==1?pink:cyan;
            var parent=boroughs[quarter];
            Building(parent,OuterNames[quarter][id],new Vector3(cx,.16f,cz),width,depth,9+(id*7+quarter)%18,accent,id+quarter,OuterGrid[z]);
            var building=parent.GetChild(parent.childCount-1);
            RoofWorks(building,width,depth,9+(id*7+quarter)%18,id);
        }
        Bridge(outer,"Aerolith Freight Viaduct",180,146,68);
        foreach(var p in new[]{new Vector3(-92,0,-188),new Vector3(92,0,-188),new Vector3(-92,0,188),new Vector3(92,0,188)})
            DistrictMarker(outer,p,p.z<0?(p.x<0?labels[0]:labels[1]):p.x<0?labels[2]:labels[3]);
        var controller=GameObject.Find("Scene gameplay");
        controller.GetComponent<CinderExchangeInteraction>().DistrictRange=390;
        controller.GetComponent<MeridianWayfinding>().ExpandedCity=true;
        ExpandCityCamera();
        if(!AssetDatabase.IsValidFolder(Folder+"/Facade Batches"))AssetDatabase.CreateFolder(Folder,"Facade Batches");
        foreach(var borough in boroughs)
            foreach(Transform building in borough) BatchFacade(building);
        foreach(Transform building in city.Find("Four districts")) BatchFacade(building);
        AssetDatabase.SaveAssets();
        EditorSceneManager.MarkSceneDirty(s);
        Selection.activeGameObject=outer.gameObject;
    }

    static bool Central(int value)=>value>=-108&&value<=108;

    static void DistrictMarker(Transform city,Vector3 at,string name)
    {
        var p=Group(city,name+" gateway",at);
        Box(p,"District sign face",new Vector3(0,3.3f,0),new Vector3(8.5f,1.15f,.23f),black,false);
        foreach(int side in new[]{-1,1})
            Box(p,"Sign post",new Vector3(side*3.9f,1.65f,0),new Vector3(.17f,3.3f,.17f),steel);
        Sign(p,name.ToUpperInvariant(),new Vector3(0,3.3f,-.14f),Quaternion.identity,430,cyan);
    }

    static void RoofWorks(Transform root,float width,float depth,int levels,int variant)
    {
        float y=8.35f+levels*2.75f;
        for(int i=-1;i<=1;i++)
        {
            Box(root,"Roof plant",new Vector3(i*width*.10f,y,1),new Vector3(width*.073f,.95f,depth*.16f),steel,false);
            Box(root,"Louver bank",new Vector3(i*width*.10f,y,1-depth*.081f),new Vector3(width*.05f,.55f,.035f),black,false);
        }
        if(variant%3==0)
        {
            Box(root,"Antenna spine",new Vector3(0,y+2.4f,1.6f),new Vector3(.24f,4.8f,.24f),steel,false);
            Box(root,"Aircraft warning light",new Vector3(0,y+4.8f,1.6f),new Vector3(.24f,.18f,.24f),pink,false);
        }
        else
        {
            float signDepth=depth*(variant%3==0?.80f:.69f)*.5f;
            Box(root,"Illuminated crown",new Vector3(0,y+.20f,1.5f-signDepth),new Vector3(width*.58f,.16f,.24f),cyan,false);
        }
    }

    static void ExpandCityCamera()
    {
        foreach(var c in Object.FindObjectsByType<Camera>(FindObjectsInactive.Include))
            if(c.gameObject.scene==SceneManager.GetActiveScene())c.farClipPlane=Mathf.Max(660,c.farClipPlane);
        RenderSettings.fogDensity=.0030f;
    }

    static void BatchFacade(Transform building)
    {
        if(building.Find("Batched facade"))return;
        var parts=building.GetComponentsInChildren<MeshRenderer>().Where(r=>
            r.transform.parent==building&&r.GetComponent<MeshFilter>()&&
            (r.name=="Occupied window"||r.name=="Side window"||
             r.name=="Facade belt"||r.name=="Tower structural frame"||
             r.name=="Roof plant"||r.name=="Louver bank"||r.name=="Aircraft warning light"||
             r.name=="Antenna spine"||r.name=="Illuminated crown")).ToArray();
        if(parts.Length==0)return;
        var batch=Group(building,"Batched facade",Vector3.zero);
        foreach(var group in parts.GroupBy(r=>r.sharedMaterial))
        {
            if(!group.Key)continue;
            var mesh=new Mesh{name=building.name+" "+group.Key.name};
            mesh.CombineMeshes(group.Select(r=>new CombineInstance
            {
                mesh=r.GetComponent<MeshFilter>().sharedMesh,
                transform=batch.worldToLocalMatrix*r.localToWorldMatrix
            }).ToArray());
            AssetDatabase.CreateAsset(mesh,AssetDatabase.GenerateUniqueAssetPath(Folder+"/Facade Batches/"+mesh.name+".asset"));
            var combined=Group(batch,group.Key.name,Vector3.zero);
            combined.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            var renderer=combined.gameObject.AddComponent<MeshRenderer>();
            renderer.sharedMaterial=group.Key;renderer.shadowCastingMode=ShadowCastingMode.Off;
            combined.gameObject.isStatic=true;
            foreach(var r in group)r.gameObject.SetActive(false);
        }
    }
}
