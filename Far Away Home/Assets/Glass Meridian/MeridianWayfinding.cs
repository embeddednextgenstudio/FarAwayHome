using UnityEngine;
using UnityEngine.InputSystem;
using Unity.FPS.Gameplay;

public sealed class MeridianWayfinding : MonoBehaviour
{
    static readonly float[] Grid = {-108,-72,0,72,108};
    static readonly float[] OuterGrid = {-252,-180,-108,-72,0,72,108,180,252};
    public bool ExpandedCity;
    public bool LocalDistrictOnly;
    bool map;
    Transform player;
    GUIStyle label;
    void Start()
    {
        var controller=FindAnyObjectByType<PlayerCharacterController>();
        if(controller)player=controller.transform;
    }
    void Update()
    {
        if(Keyboard.current?.mKey.wasPressedThisFrame==true ||
           Gamepad.current?.selectButton.wasPressedThisFrame==true)map=!map;
    }
    void OnGUI()
    {
        if(!player)return;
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
        GUI.Label(new Rect(30,49,265,24),"M Map   ·   E / X Fixtures   ·   E / A Mount");
        if(!map)return;
        var box=new Rect(Screen.width*.5f-167,Screen.height*.5f-185,334,365);
        GUI.Box(box,GUIContent.none);
        GUI.Label(new Rect(box.x+15,box.y+10,304,24),"STREET MAP",label);
        var area=new Rect(box.x+30,box.y+52,274,274);
        float bound=ExpandedCity?264:120;
        float edge=ExpandedCity?252:108;
        float XY(float p)=>Mathf.InverseLerp(-bound,bound,p)*area.width;
        GUI.color=new Color(.18f,.24f,.29f,1);
        GUI.DrawTexture(area,Texture2D.whiteTexture);
        GUI.color=new Color(.61f,.67f,.72f,1);
        foreach(float line in ExpandedCity?OuterGrid:Grid)
        {
            GUI.DrawTexture(new Rect(area.x+XY(line)-3,area.y+XY(-edge),6,XY(edge)-XY(-edge)),Texture2D.whiteTexture);
            GUI.DrawTexture(new Rect(area.x+XY(-edge),area.y+XY(-line)-3,XY(edge)-XY(-edge),6),Texture2D.whiteTexture);
        }
        GUI.color=new Color(.24f,.93f,.77f,1);
        GUI.DrawTexture(new Rect(area.x+XY(-104),area.y+XY(-45)-2,XY(104)-XY(-104),4),Texture2D.whiteTexture);
        if(ExpandedCity)GUI.DrawTexture(new Rect(area.x+XY(112),area.y+XY(-146)-2,XY(248)-XY(112),4),Texture2D.whiteTexture);
        GUI.color=new Color(1,.57f,.22f,1);
        GUI.DrawTexture(new Rect(area.x+XY(-51),area.y+XY(72)-4,XY(-23)-XY(-51),8),Texture2D.whiteTexture);
        GUI.color=Color.white;
        GUI.DrawTexture(new Rect(area.x+XY(pos.x)-4,area.y+XY(-pos.z)-4,8,8),Texture2D.whiteTexture);
        GUI.Label(new Rect(box.x+29,box.y+331,280,23),"Teal   Viaducts      Amber   Kiln Tunnel");
        GUI.color=color;
    }
}
