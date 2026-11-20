using UnityEngine;
namespace FarAwayHome.Gameplay
{
    // Original procedural artwork, independent of platform emoji fonts and third-party media.
    internal static class PhoneEmojiIcons
    {
        internal static readonly string[] Names={"Smile","Laugh","Heart","Wink","Thumbs up","Wave"};
        static Texture2D[] icons;
        internal static Texture2D Get(int id)
        {
            if(icons==null)icons=new Texture2D[6];
            id=Mathf.Clamp(id,0,5);if(icons[id])return icons[id];
            const int n=64;var pixels=new Color[n*n];
            for(int y=0;y<n;y++)for(int x=0;x<n;x++)
            {
                float u=(x-31.5f)/29f,v=(y-31.5f)/29f;Color c=Color.clear;
                if(id==2){float a=u*u+v*v-.55f;if(a*a*a-u*u*v*v*v<0)c=new Color(1,.23f,.38f);}
                else if(id>=4)
                {
                    bool hand;
                    if(id==4)hand=u>-.45f&&u<.45f&&v>-.65f&&v<.25f||u>-.1f&&u<.18f&&v>=.25f&&v<.85f||u>-.75f&&u<=-.45f&&v>-.65f&&v<.15f;
                    else hand=u>-.4f&&u<.4f&&v>-.55f&&v<.25f||u>-.08f&&u<.08f&&v>.1f&&v<.9f||u>-.32f&&u<-.16f&&v>.1f&&v<.78f||u>.16f&&u<.32f&&v>.1f&&v<.78f||u>.4f&&u<.56f&&v>-.08f&&v<.6f||u>-.65f&&u<-.35f&&v>-.35f&&v<.05f;
                    if(hand)c=new Color(1,.78f,.23f);
                }
                else if(u*u+v*v<.92f)
                {
                    c=new Color(1,.78f,.23f);bool dark=false;
                    if(id==5){dark=Mathf.Abs(u)<.09f&&v>-.4f&&v<.5f||Mathf.Abs(v+.4f)<.09f&&u>-.3f&&u<.3f;}
                    else
                    {
                        dark=((u+.32f)*(u+.32f)+(v-.26f)*(v-.26f)<.018f);
                        dark|=id==3?Mathf.Abs(v-.26f)<.045f&&u>.16f&&u<.47f:(u-.32f)*(u-.32f)+(v-.26f)*(v-.26f)<.018f;
                        float smile=-.38f+.55f*u*u;
                        dark|=Mathf.Abs(u)<.5f&&Mathf.Abs(v-smile)<(id==1?.13f:.04f);
                        if(id==4)dark|=Mathf.Abs(u)<.055f&&v>.48f&&v<.72f;
                    }
                    if(dark)c=new Color(.18f,.11f,.13f);
                }
                pixels[y*n+x]=c;
            }
            var t=new Texture2D(n,n,TextureFormat.RGBA32,false){name="Phone emoji "+Names[id],hideFlags=HideFlags.HideAndDontSave};
            t.SetPixels(pixels);t.Apply(false,true);icons[id]=t;return t;
        }
    }
}
