using UnityEngine;
using Unity.FPS.Gameplay;

public sealed class MeridianWayfinding : MonoBehaviour
{
    public bool ExpandedCity;
    public bool LocalDistrictOnly;
    Transform player;
    GUIStyle label;
    string previousDistrict;
    float enteredDistrictAt;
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
        if (LocalDistrictOnly && Mathf.Max(Mathf.Abs(pos.x), Mathf.Abs(pos.z)) > 278)
        {
            previousDistrict = null;
            return;
        }
        string district=pos.z<0?(pos.x<0?"KILN QUARTER":"PORCELAIN WARD"):
            pos.x<0?"FATHOM ROW":"MERIDIAN YARD";
        if(ExpandedCity && Mathf.Max(Mathf.Abs(pos.x),Mathf.Abs(pos.z))>108)
            district=pos.z<0?(pos.x<0?"TERN FOUNDRIES":"PRISM HEIGHTS"):pos.x<0?"VALVE GARDENS":"CLOUD TERMINAL";
        if (district != previousDistrict)
        {
            previousDistrict = district;
            enteredDistrictAt = Time.unscaledTime;
        }
        float opacity = Mathf.Clamp01(4f - (Time.unscaledTime - enteredDistrictAt));
        if (opacity <= 0f) return;
        var color = GUI.color;
        var rect = new Rect(30f, 27f, 280f, 25f);
        GUI.color = new Color(0f, 0f, 0f, opacity * .85f);
        GUI.Label(new Rect(rect.x + 1f, rect.y + 2f, rect.width, rect.height), district, label);
        GUI.color = new Color(.93f, .97f, 1f, opacity);
        GUI.Label(rect, district, label);
        GUI.color = color;
    }
}
