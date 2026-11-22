using System;
using System.IO;
using System.Linq;
using System.Collections.Generic;
using UnityEngine;
using UnityEditor;
using FarAwayHome.Gameplay;
namespace FarAwayHome.Editor
{
    public static class GameplayAllyInstaller
    {
        const string Root="Assets/ThirdParty/CommunityCharacters/";
        [Serializable] class Metadata {public string label;public bool development;public Surface[] materials;}
        [Serializable] class Surface {public string name;public bool alphaFromBase;}
        static string Safe(string value)=>string.Concat(value.Select(c=>char.IsLetterOrDigit(c)||c=='_'||c=='-'?c:'_'));
        public static string Prepare(string slug)
        {
            string folder=Root+slug;
            NativeCompanionRigInstaller.Install(slug,false,true);
            var candidate=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Native.prefab");
            var avatar=candidate.GetComponent<Animator>();
            if(avatar.humanScale<.45f||avatar.humanScale>1.6f)throw new Exception("Native humanoid unit scale is unsafe for shared animations: "+avatar.humanScale);
            var data=JsonUtility.FromJson<Metadata>(File.ReadAllText(folder+"/Native.json"));
            foreach(var surface in data.materials)
            {
                var material=AssetDatabase.LoadAssetAtPath<Material>(folder+"/Materials/"+Safe(surface.name)+".mat");if(!material)continue;
                if(surface.name.IndexOf("Skin",StringComparison.OrdinalIgnoreCase)>=0)material.SetFloat("_Smoothness",Mathf.Min(.32f,material.GetFloat("_Smoothness")));
                if(surface.alphaFromBase){material.SetFloat("_AlphaClip",1);material.SetFloat("_Cutoff",.35f);material.SetFloat("_Cull",0);material.EnableKeyword("_ALPHATEST_ON");material.renderQueue=2450;}
                // Corneal/tear overlays must not become opaque white plates over the eyes.
                if(surface.name.IndexOf("Cornea",StringComparison.OrdinalIgnoreCase)>=0||surface.name.IndexOf("Tearline",StringComparison.OrdinalIgnoreCase)>=0)
                {var color=material.GetColor("_BaseColor");color.a=0;material.SetColor("_BaseColor",color);material.SetFloat("_Surface",1);material.SetFloat("_AlphaClip",0);material.DisableKeyword("_ALPHATEST_ON");material.SetFloat("_SrcBlend",5);material.SetFloat("_DstBlend",10);material.SetFloat("_ZWrite",0);material.SetFloat("_SpecularHighlights",0);material.SetFloat("_EnvironmentReflections",0);material.EnableKeyword("_SPECULARHIGHLIGHTS_OFF");material.EnableKeyword("_ENVIRONMENTREFLECTIONS_OFF");material.EnableKeyword("_SURFACE_TYPE_TRANSPARENT");material.renderQueue=3000;}
                EditorUtility.SetDirty(material);
            }
            AssetDatabase.SaveAssets();return data.label+": original native humanoid prepared for visual review; catalog untouched.";
        }
        static CompanionDialogue.DialogueTopic Topic(string title,string opening,string question,string reply)=>new CompanionDialogue.DialogueTopic{Title=title,OpeningLine=opening,Choices=new[]{new CompanionDialogue.DialogueChoice{PlayerLine=question,CompanionReply=reply}}};
        public static string Promote(string slug)
        {
            string folder=Root+slug;if(!File.Exists(folder+"/OriginalMeshApproved.txt"))throw new Exception("Original-mesh deformation review required.");
            var data=JsonUtility.FromJson<Metadata>(File.ReadAllText(folder+"/Native.json"));
            var prefab=AssetDatabase.LoadAssetAtPath<GameObject>(folder+"/Native.prefab");var animator=prefab?prefab.GetComponent<Animator>():null;
            if(!animator||!animator.avatar||!animator.avatar.isValid||!animator.avatar.isHuman)throw new Exception("Native humanoid avatar invalid.");
            string resource="CommunityCharacters/"+slug+"_Original";
            var options=Resources.Load<HomeCompanionImports>("CompanionDesigner/Imported Options");var list=new List<HomeCompanionImports.Character>(options.Characters);
            var entry=list.FirstOrDefault(c=>c!=null&&(c.ResourceName==resource||(c.Label==data.label&&string.IsNullOrEmpty(c.ResourceName))));
            if(entry==null){entry=new HomeCompanionImports.Character{ResourceName=resource};list.Add(entry);}
            var instance=UnityEngine.Object.Instantiate(prefab);
            try
            {
                instance.name=data.label;var body=instance.GetComponent<Animator>();body.applyRootMotion=false;
                body.runtimeAnimatorController=UnityEngine.Object.FindObjectsByType<HomeCompanionComputer>().SelectMany(c=>c.Models??Array.Empty<HomeCompanionComputer.ModelPreset>()).Select(p=>p.Controller).First(c=>c);
                foreach(var marker in instance.GetComponentsInChildren<PoseAwareResident>(true))UnityEngine.Object.DestroyImmediate(marker);
                PrefabUtility.SaveAsPrefabAsset(instance,Root+"Resources/"+resource+".prefab");
            }
            finally{UnityEngine.Object.DestroyImmediate(instance);}
            entry.Model=null;entry.DevelopmentOnly=entry.DevelopmentOnly||data.development;entry.Label=data.label+" · animated"+(entry.DevelopmentOnly?" (dev)":"");
            entry.ResourceName=resource;
            entry.Stationary=false;entry.Seated=false;entry.PreviewOnly=false;
            if(slug=="alina-ip-realistic-asian-woman-animated"){entry.Top="Spaghetti_strap_Top";entry.Bottom="Denim_shorts";entry.Hair="TMDesign_Casual_Hair_55194_Shape";}
            else if(slug=="yuki"){entry.Bottom="DancingWorld_C2_Pants_B";entry.Hair="RL_G6_Hair";}
            else if(slug=="chubby-hot-cute-mother"){entry.Bottom="Underwear_Bottoms";entry.Hair="Side_swept_Bob";}
            else if(slug=="topless-sexy-girl-with-heels")entry.Bottom="Underwear_Bottoms";
            else if(slug=="dahlia")entry.Bottom="Underwear_Bottoms";
            string profilePath=folder+"/Dialogue.asset";var profile=entry.DialogueProfile?entry.DialogueProfile:AssetDatabase.LoadAssetAtPath<CompanionDialogueProfile>(profilePath);
            if(!profile)
            {
                profile=ScriptableObject.CreateInstance<CompanionDialogueProfile>();
                string greeting=data.label switch{"Alina"=>"Alina. Good to meet you. I prefer seeing the city from the street.","Isabella"=>"Isabella. I was hoping we'd get out and see something new.","Camila"=>"I'm Camila. Let's make time for something other than rushing around.","Dahlia"=>"Dahlia. This city has a few surprises left for us.","Valentina"=>"Valentina. Pick a direction. I'm ready to explore.",_=>"I'm "+data.label+". Where are we heading?"};
                string destination=data.label switch{"Alina"=>"A walk by the lake sounds good. We can head home afterward.","Isabella"=>"The nightclub, if you're up for dancing.","Camila"=>"Dinner first. Adventures are better when nobody's hungry.","Dahlia"=>"Let's find a view of the skyline and take a photo.","Valentina"=>"The lake. I'd like to see the jet skis.",_=>"Let's take a look around."};
                profile.Topics=new[]{Topic("Let's talk",greeting,"Want to come along?","Yes. Set the pace; I'll stay close."),Topic("Around the city","We should leave some time to explore.","Where should we go?",destination),Topic("At home","It's good to have somewhere to unwind.","Need a break?","A little rest would help. Call me when you're ready."),Topic("Watch our backs","I'll stay alert.","Are you ready?","Ready. Let's keep each other out of trouble.")};
                AssetDatabase.CreateAsset(profile,profilePath);
            }
            entry.DialogueProfile=profile;options.Characters=list.ToArray();EditorUtility.SetDirty(options);AssetDatabase.SaveAssets();
            return data.label+": registered in companion creator; original native mesh, shared follower/home/phone flow and own dialogue profile. Dev-only="+entry.DevelopmentOnly;
        }
    }
}
