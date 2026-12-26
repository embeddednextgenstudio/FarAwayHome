using System.Collections.Generic;
using UnityEngine;

namespace FarAwayHome.Gameplay
{
    internal sealed class MeridianArchitecture
    {
        readonly List<Vector3> vertices = new List<Vector3>();
        readonly List<int> indices = new List<int>();
        readonly List<Color> colors = new List<Color>();
        readonly List<Vector2> panels = new List<Vector2>();
        readonly Color dark = new Color(.028f,.039f,.056f);
        readonly Color steel = new Color(.15f,.19f,.24f);
        Color glass, neon, trim;
        float width, depth, height;
        int style;

        public UnityEngine.Mesh Build(Bounds bounds)
        {
            width = bounds.extents.x;
            depth = bounds.extents.z;
            height = bounds.extents.y;
            int seed = Mathf.RoundToInt(bounds.center.x)*17 + Mathf.RoundToInt(bounds.center.z)*31;
            style = Mathf.Abs(seed/37 + seed/113)%6;
            Color[] accents = {
                new Color(.07f,.79f,1f), new Color(1f,.12f,.46f), new Color(1f,.56f,.08f),
                new Color(.42f,.24f,1f), new Color(.08f,1f,.61f), new Color(1f,.24f,.09f)
            };
            neon = accents[style];
            neon.a = .7f;
            trim = style==1 || style==4 ? new Color(.39f,.46f,.53f) : steel;
            glass = Color.Lerp(new Color(.025f,.055f,.09f),neon,.12f);
            glass.a = .33f;
            float floor = -height+.3f;
            float top = height+.45f;
            Box(Vector3.zero,new Vector3(width*2+.48f,height*2+.22f,depth*2+.48f),glass);
            for(int side=-1;side<=1;side+=2)
            {
                float front = side*(depth+.42f);
                float edge = side*(width+.44f);
                if(style==0 || style==3 || style==5)
                {
                    for(int i=-2;i<=2;i++)
                    {
                        float z=i*depth*.38f;
                        Box(new Vector3(edge,0,z),new Vector3(.75f,height*2,.55f),trim);
                        if(i==0 || style==3)
                            Box(new Vector3(edge+side*.4f,0,z),new Vector3(.1f,height*2,.18f),neon);
                    }
                }
                else
                {
                    for(int i=0;i<5;i++)
                    {
                        float y=Mathf.Lerp(floor,top,i*.25f);
                        Box(new Vector3(edge,y,0),new Vector3(1.05f,.52f,depth*2),trim);
                        Box(new Vector3(edge+side*.54f,y,0),new Vector3(.1f,.14f,depth*1.95f),neon);
                    }
                }
                for(int corner=-1;corner<=1;corner+=2)
                    Box(new Vector3(corner*(width-.16f),0,front),new Vector3(.74f,height*2,.68f),trim);
                switch(style)
                {
                    case 0:
                        for(int i=-3;i<=3;i++)
                        {
                            float x=i*width/3.5f;
                            float extra=5f-Mathf.Abs(i)*1.3f;
                            Box(new Vector3(x,extra*.5f,front),new Vector3(.46f,2*height+extra,1.3f),trim);
                            if(i%3==0) Box(new Vector3(x,extra*.5f,front+side*.69f),new Vector3(.15f,2*height+extra,.1f),neon);
                        }
                        break;
                    case 1:
                        for(int i=0;i<5;i++)
                        {
                            float y=Mathf.Lerp(floor,top,i*.25f);
                            Box(new Vector3(0,y,front),new Vector3(width*2+.9f,.85f,1.55f),trim);
                            Box(new Vector3(0,y-.44f,front+side*.79f),new Vector3(width*2,.12f,.12f),neon);
                        }
                        break;
                    case 2:
                        for(int i=0;i<4;i++)
                        {
                            float y=Mathf.Lerp(floor,top,(i+.5f)*.25f);
                            for(int sign=-1;sign<=1;sign+=2)
                            {
                                float span=width*1.84f;
                                float rise=height*.5f;
                                float angle=Mathf.Atan2(rise,span)*Mathf.Rad2Deg*sign;
                                Box(new Vector3(0,y,front),new Vector3(Mathf.Sqrt(span*span+rise*rise),.78f,.7f),steel,angle);
                                Box(new Vector3(0,y,front+side*.39f),new Vector3(Mathf.Sqrt(span*span+rise*rise),.13f,.08f),neon,angle);
                            }
                        }
                        break;
                    case 3:
                        for(int i=0;i<4;i++)
                        {
                            float x=(i-1.5f)*width*.48f;
                            float extra=3+i*2.7f;
                            Box(new Vector3(x,extra*.5f,front),new Vector3(width*.37f,2*height+extra,1.7f),dark);
                            Box(new Vector3(x,extra*.5f,front+side*.9f),new Vector3(width*.29f,2*height+extra,.16f),glass);
                            Box(new Vector3(x-width*.17f,extra*.5f,front+side*.94f),new Vector3(.16f,2*height+extra,.07f),neon);
                        }
                        break;
                    case 4:
                        for(int i=0;i<6;i++)
                        {
                            float y=Mathf.Lerp(floor,top,(i+.5f)/6);
                            float offset=(i%2==0?1:-1)*width*.21f;
                            Box(new Vector3(offset,y,front),new Vector3(width*1.43f,.62f,2.1f),trim);
                            Box(new Vector3(offset,y+.61f,front+side*.94f),new Vector3(width*1.39f,.64f,.12f),glass);
                            Box(new Vector3(offset,y-.31f,front+side*1.06f),new Vector3(width*1.41f,.12f,.1f),neon);
                        }
                        break;
                    default:
                        for(int i=0;i<3;i++)
                        {
                            float y=height*(i-1)*.63f;
                            Box(new Vector3(0,y,front),new Vector3(width*2+.8f,2.1f,1.4f),dark);
                            for(int j=0;j<4;j++)
                                Box(new Vector3(0,y-.65f+j*.43f,front+side*.73f),new Vector3(width*1.9f,.16f,.12f),j==0?neon:steel);
                        }
                        break;
                }
                if(style==1 || style==5) Sign(front,side,seed);
                else
                {
                    float y=height*.58f;
                    Box(new Vector3(edge+side*.4f,y,0),new Vector3(.36f,3.3f,depth*1.54f),dark);
                    Box(new Vector3(edge+side*.61f,y,0),new Vector3(.08f,.18f,depth*1.45f),neon);
                }
            }
            Crown(top);
            var mesh = new UnityEngine.Mesh { name="Meridian architecture" };
            mesh.SetVertices(vertices);
            mesh.SetColors(colors);
            mesh.SetUVs(0,panels);
            mesh.SetTriangles(indices,0);
            mesh.RecalculateNormals();
            return mesh;
        }

        void Crown(float top)
        {
            int steps = style==0 || style==3 ? 3 : 1;
            for(int i=0;i<steps;i++)
            {
                float scale=1f-i*.24f;
                float y=top+i*3.1f;
                Box(new Vector3(0,y+1.5f,0),new Vector3(width*1.8f*scale,3.1f,depth*1.8f*scale),glass);
                Box(new Vector3(0,y+3f,0),new Vector3(width*1.89f*scale,.42f,depth*1.89f*scale),trim);
                Box(new Vector3(0,y+2.7f,0),new Vector3(width*1.86f*scale,.18f,depth*1.86f*scale),neon);
            }
            float roof=top+steps*3.1f;
            if(style==2 || style==5)
            {
                for(int side=-1;side<=1;side+=2)
                {
                    Box(new Vector3(side*width*.75f,roof+4f,0),new Vector3(.8f,8f,depth*1.6f),trim);
                    Box(new Vector3(side*width*.75f,roof+8f,0),new Vector3(.9f,.24f,depth*1.65f),neon);
                }
                Box(new Vector3(0,roof+7.5f,0),new Vector3(width*1.55f,.76f,1.4f),steel);
            }
            else if(style==4)
            {
                for(int i=0;i<6;i++)
                    Box(new Vector3(0,roof+i*.85f,0),new Vector3(width*1.75f,.36f,depth*(1.8f-i*.2f)),i==5?neon:trim);
            }
            else
            {
                float mast=style==3?15f:8f;
                Box(new Vector3(0,roof+mast*.5f,0),new Vector3(.54f,mast,.54f),steel);
                Box(new Vector3(0,roof+mast,0),new Vector3(.65f,.4f,.65f),new Color(1,.09f,.04f,1));
            }
        }

        void Sign(float front,int side,int seed)
        {
            float x=width*.51f;
            float y=height*.23f;
            float z=front+side*1.42f;
            Box(new Vector3(x,y,z),new Vector3(4.5f,10f,.5f),dark);
            Box(new Vector3(x,y+4.83f,z+side*.28f),new Vector3(4.4f,.12f,.12f),neon);
            Box(new Vector3(x,y-4.83f,z+side*.28f),new Vector3(4.4f,.12f,.12f),neon);
            // Two illuminated district digits on the vertical sign.
            int[] digits={63,6,91,79,102,109,125,7,127,111};
            for(int row=0;row<2;row++)
            {
                int mask=digits[Mathf.Abs(seed/(row==0?10:1))%10];
                float center=y+2.15f-row*4.3f;
                for(int bit=0;bit<7;bit++)
                {
                    if((mask & (1<<bit))==0) continue;
                    bool horizontal=bit==0 || bit==3 || bit==6;
                    float dx=horizontal?0:(bit==1 || bit==2?1.15f:-1.15f)*side;
                    float dy=horizontal?(bit==0?1.73f:bit==3?-1.73f:0):(bit==1 || bit==5?.86f:-.86f);
                    Box(new Vector3(x+dx,center+dy,z+side*.31f),
                        horizontal?new Vector3(2.3f,.28f,.12f):new Vector3(.28f,1.72f,.12f),neon);
                }
            }
        }

        void Box(Vector3 center,Vector3 size,Color color,float angle=0)
        {
            Quaternion rotation=Quaternion.Euler(0,0,angle);
            Vector3 x=rotation*Vector3.right*size.x*.5f;
            Vector3 y=rotation*Vector3.up*size.y*.5f;
            Vector3 z=Vector3.forward*size.z*.5f;
            Face(center+z,x,y,color);
            Face(center-z,-x,y,color);
            Face(center+x,-z,y,color);
            Face(center-x,z,y,color);
            Face(center+y,x,-z,color);
            Face(center-y,x,z,color);
        }

        void Face(Vector3 center,Vector3 u,Vector3 v,Color color)
        {
            int start=vertices.Count;
            vertices.Add(center-u-v);
            vertices.Add(center+u-v);
            vertices.Add(center+u+v);
            vertices.Add(center-u+v);
            for(int i=0;i<4;i++) colors.Add(color);
            float horizontal=u.magnitude*2/(style==0 || style==3?1.35f:2.55f);
            float vertical=v.magnitude*2/(style==1 || style==4?2.45f:3.75f);
            panels.Add(Vector2.zero);
            panels.Add(new Vector2(horizontal,0));
            panels.Add(new Vector2(horizontal,vertical));
            panels.Add(new Vector2(0,vertical));
            indices.Add(start);
            indices.Add(start+1);
            indices.Add(start+2);
            indices.Add(start);
            indices.Add(start+2);
            indices.Add(start+3);
        }
    }
}
