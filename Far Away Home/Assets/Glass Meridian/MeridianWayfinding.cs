using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

public sealed class MeridianWayfinding : MonoBehaviour
{
    public bool ExpandedCity;
    public bool LocalDistrictOnly;
    Transform player;
    GUIStyle label;
    void Start()
    {
        var controller=FindAnyObjectByType<PlayerCharacterController>();
        if(controller)player=controller.transform;
    }
    void OnGUI()
    {
        if(!player || FarAwayHome.Gameplay.FreeRoamSession.HideMeridianWayfinding ||
            FarAwayHome.Gameplay.FieldTerminal.CapturesInput)return;
        label??=new GUIStyle(GUI.skin.label){fontSize=16,fontStyle=FontStyle.Bold};
        var pos=player.position-transform.position;
        if(LocalDistrictOnly && Mathf.Max(Mathf.Abs(pos.x),Mathf.Abs(pos.z))>278)return;
        string district=pos.z<0?(pos.x<0?"KILN QUARTER":"PORCELAIN WARD"):
            pos.x<0?"FATHOM ROW":"MERIDIAN YARD";
        if(ExpandedCity && Mathf.Max(Mathf.Abs(pos.x),Mathf.Abs(pos.z))>108)
            district=pos.z<0?(pos.x<0?"TERN FOUNDRIES":"PRISM HEIGHTS"):pos.x<0?"VALVE GARDENS":"CLOUD TERMINAL";
        var color=GUI.color;
        GUI.Box(new Rect(18,18,286,67),GUIContent.none);
        GUI.Label(new Rect(30,23,260,25),"GLASS MERIDIAN   /   "+district,label);
        GUI.Label(new Rect(30,49,265,24),"M / Menu Map   ·   E / X Fixtures");
        GUI.color=color;
    }
}
