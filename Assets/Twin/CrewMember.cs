using UnityEngine;
using static UnityEngine.Mathf;
using static Workshop.CrewMesh;

namespace Workshop
{
    /// <summary>Фигурка в рабочей форме. Локальное направление взгляда — вдоль отрицательной Z.</summary>
    internal sealed class CrewMember
    {
        const int Ink=0x291E35, Skin=0xFFE0C5, Pink=0xFF8A97, White=0xFFF9EF,
            Navy=0x20344E, Denim=0x355374, Gold=0xFFBB32, Mint=0x49FAD1;
        readonly Transform torso,head,tail,alert;
        readonly Transform[] ears=new Transform[2],legs=new Transform[2],boots=new Transform[2],
            sleeves=new Transform[2],cuffs=new Transform[2],hands=new Transform[2];
        readonly CrewMesh m;
        readonly int hair,trim,hat;
        const int BlinkFrames=5;
        readonly Material face;
        int blinkFrame;
        public readonly Transform root;
        public Transform RightHand => hands[0];

        public CrewMember(CrewMesh mesh,Transform parent,string name,int hair,int trim,int hat,int style)
        {
            m=mesh;
            this.hair=hair;
            this.trim=trim;
            this.hat=hat;
            root=Joint(parent,name,Vector3.zero);
            torso=Joint(root,"Корпус",Vector3.zero);
            head=Joint(torso,"Голова",new(0,1.16f,0));
            face=m.Face(head,PaintFace(),Skin,BlinkFrames);
            HairAndHat(style);
            Suit();
            for(int i=0;i<2;i++)
            {
                int s=i*2-1;
                Ear(i,s);
                Limbs(i,s);
            }
            // Загнутый кончик хвоста с двумя контрастными полосками.
            m.Oval(hair,new(0,-.045f,.09f),.056f,.063f,.15f);
            m.Oval(hair,new(0,0,.24f),.059f,.068f,.152f);
            m.Oval(hair,new(0,.122f,.354f),.061f,.17f,.067f);
            m.Band(White,new(0,.21f,.354f),.059f,.044f,.064f);
            m.Band(hair,new(0,.249f,.354f),.06f,.038f,.064f);
            m.Oval(White,new(0,.284f,.354f),.059f,.079f,.064f);
            tail=m.Part(torso,"Хвост",new(0,.443f,.11f));
            m.Oval(0xE94A2E,Vector3.zero,.131f,.131f,.04f);
            m.Band(White,new(0,.035f,-.04f),.019f,.094f,.011f,1.55f);
            m.Oval(White,new(0,-.055f,-.04f),.023f,.023f,.012f);
            alert=m.Part(root,"Сигнал станка",new(0,1.94f,0));
            alert.gameObject.SetActive(false);
        }

        void HairAndHat(int style)
        {
            m.Oval(hair,new(0,-.013f,.085f),.426f,.352f,.343f);
            for(int s=-1;s<=1;s+=2)
            {
                m.Oval(hair,new(s*.345f,.018f,-.103f),.093f,.264f,.167f,s*8);
                m.Band(hair,new(s*.304f,-.085f,-.205f),.011f,.308f,.012f,8,-s*10);
                m.Oval(hair,new(s*.254f,.092f,-.217f),.085f,.117f,.084f,s*32);
                if(style==1)
                {
                    m.Oval(trim,new(s*.383f,-.09f,.135f),.089f,.066f,.094f);
                    m.Oval(hair,new(s*.428f,-.247f,.161f),.117f,.214f,.132f,s*15);
                }
                if(style==2) m.Oval(hair,new(s*.29f,-.108f,.215f),.14f,.29f,.165f,s*14);
            }
            for(int i=-2;i<=2;i++)
            {
                float x=.103f*i;
                float length=.103f+.019f*Cos(i*3+style);
                m.Oval(hair,new(x,.134f,-.319f+x*x*1.25f),.082f,length,.056f,18-i*10);
            }
            // Каска с ободом, козырьком и эмблемой-лапкой.
            m.Dome(hat,new(0,.209f,.012f),.469f,.231f,.454f);
            m.Band(hat,new(0,.188f,.012f),.473f,.064f,.457f,.995f);
            m.Band(Navy,new(0,.174f,.012f),.476f,.021f,.461f);
            m.Oval(hat,new(0,.165f,-.232f),.429f,.03f,.274f);
            m.Oval(Navy,new(0,.279f,-.427f),.078f,.072f,.031f);
            m.Oval(White,new(0,.263f,-.457f),.036f,.024f,.008f);
            for(int i=-1;i<=1;i++)
                m.Oval(White,new(.034f*i,.31f-.011f*Abs(i),-.454f),.012f,.016f,.007f);
            m.Part(head,"Причёска и каска");
        }

        // Кадры моргания рисуются один раз. В движении меняется только смещение текстуры.
        Texture2D PaintFace()
        {
            const int w=384,h=320;
            var pixels=new Color32[w*h*BlinkFrames];
            static Color32 ColorOf(int rgb) => new((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
            System.Array.Fill(pixels,ColorOf(Skin));
            void Spot(int rgb,int x,int y,int rx,int ry)
            {
                var color=ColorOf(rgb);
                for(int j=-ry;j<=ry;j++)
                {
                    int r=RoundToInt(rx*Sqrt(1f-j*j/(float)(ry*ry)));
                    System.Array.Fill(pixels,color,(y+j)*w+x-r,2*r+1);
                }
            }
            for(int frame=0;frame<BlinkFrames;frame++)
            {
                int y=frame*h+h/2;
                float open=1-frame/(BlinkFrames-1f);
                int Scale(int value) => RoundToInt(value*open);
                for(int s=-1;s<=1;s+=2)
                {
                    int x=w/2+s*74,cy=y-22;
                    Spot(Pink,w/2+s*109,y-63,22,10);
                    for(int j=0;j<=32;j++)
                        Spot(Ink,w/2+s*j,y-68-RoundToInt(8*Sin(PI*j/32)),4,4);
                    if(open>0)
                    {
                        Spot(White,x,cy,40,Scale(49));
                        Spot(Ink,x,cy+Scale(2),34,Scale(48));
                        Spot(trim,x,cy-Scale(10),28,Scale(33));
                        Spot(Ink,x,cy+Scale(7),19,Scale(32));
                        Spot(White,x-11,cy+Scale(22),11,Scale(12));
                        Spot(White,x+14,cy-Scale(19),6,Scale(6));
                    }
                    for(int j=-33;j<=47;j++)
                    {
                        int curve=RoundToInt((1-2*open)*j*j*.006f);
                        Spot(Ink,x+s*j,cy+Scale(45)+curve+Max(0,j-28)/2,5,5);
                    }
                }
            }
            var texture=new Texture2D(w,h*BlinkFrames,TextureFormat.RGBA32,true)
                { name="Лицо · "+root.name,wrapMode=TextureWrapMode.Clamp };
            texture.SetPixels32(pixels);
            texture.Apply(true,true);
            return texture;
        }

        void Ear(int i,int s)
        {
            m.Band(hair,new(0,.129f,0),.147f,.313f,.094f,.1f);
            m.Oval(hair,new(0,.283f,0),.017f,.022f,.014f);
            m.Band(Pink,new(0,.127f,-.039f),.092f,.221f,.048f,.07f);
            m.Oval(hat,new(0,-.006f,0),.165f,.04f,.116f);
            ears[i]=m.Part(head,"Ухо",new(s*.27f,.321f,-.039f));
        }

        void Suit()
        {
            m.Oval(Navy,new(0,.413f,0),.206f,.129f,.155f);
            m.Band(trim,new(0,.603f,0),.214f,.301f,.17f,.89f);
            m.Oval(trim,new(0,.74f,0),.193f,.082f,.147f);
            m.Band(Navy,new(0,.464f,0),.222f,.069f,.178f);
            m.Box(Gold,new(0,.464f,-.18f),.095f,.054f,.016f);
            m.Band(White,new(0,.565f,0),.211f,.047f,.168f,.98f);
            m.Box(Navy,new(0,.632f,-.165f),.02f,.268f,.016f);
            m.Band(Skin,new(0,.825f,0),.107f,.176f,.104f);
            m.Band(Navy,new(0,.785f,0),.157f,.101f,.148f);
            m.Box(White,new(.103f,.671f,-.142f),.106f,.066f,.029f);
            m.Box(Denim,new(.105f,.673f,-.159f),.074f,.017f,.009f);
            m.Part(torso,"Комбинезон");
        }

        void Limbs(int i,int s)
        {
            var hip=new Vector3(s*.114f,.4f,0);
            m.Band(Denim,new(0,-.128f,0),.089f,.284f,.095f,1.1f);
            m.Band(White,new(0,-.185f,0),.096f,.038f,.1f);
            legs[i]=m.Part(root,"Штанина",hip);
            m.Band(Navy,new(0,-.278f,0),.105f,.122f,.113f);
            m.Oval(Navy,new(0,-.312f,-.04f),.109f,.08f,.153f);
            m.Band(Ink,new(0,-.37f,-.038f),.111f,.041f,.154f);
            m.Box(Gold,new(0,-.289f,-.182f),.108f,.026f,.018f);
            boots[i]=m.Part(root,"Ботинок",hip);
            m.Oval(trim,Vector3.zero,.099f,.096f,.1f);
            m.Band(trim,new(0,-.109f,0),.084f,.218f,.085f,1.11f);
            m.Band(White,new(0,-.119f,0),.091f,.041f,.092f);
            sleeves[i]=m.Part(torso,"Плечо",new(s*.212f,.701f,0));
            m.Oval(trim,Vector3.zero,.085f,.085f,.085f);
            m.Band(trim,new(0,-.086f,0),.075f,.172f,.075f,1.11f);
            m.Band(Navy,new(0,-.163f,0),.082f,.065f,.082f);
            cuffs[i]=m.Part(torso,"Рукав");
            m.Oval(White,Vector3.zero,.071f,.081f,.073f);
            m.Oval(White,new(-s*.055f,.027f,-.014f),.036f,.047f,.035f);
            hands[i]=m.Part(torso,"Перчатка");
        }

        /// <summary>Разворот, проход и поворот к рабочему месту. Возвращает фазу покачивания корпуса.</summary>
        public float Walk(Vector3 from,float startYaw,Vector3 to,float endYaw,float progress)
        {
            const float turn=.2f;
            Vector3 route=to-from;
            // Лицо и носки ботинок направлены вдоль локальной -Z.
            float heading=Atan2(-route.x,-route.z)*Rad2Deg;
            float yaw=progress<turn
                ? LerpAngle(startYaw,heading,SmoothStep(0,1,progress/turn))
                : LerpAngle(heading,endYaw,SmoothStep(0,1,(progress-1+turn)/turn));

            int steps=CeilToInt(route.magnitude/.22f)+1;
            float length=route.magnitude/(steps-1);
            float phase=InverseLerp(turn,1-turn,progress)*steps;
            int step=Min(FloorToInt(phase),steps-1);
            float u=phase-step;
            // Первый и последний шаг укорочены: в начале и конце обе стопы стоят рядом.
            float body=step==0 ? .5f*u*u : step==steps-1 ? step-.5f*(1-u)*(1-u) : phase-.5f;
            root.SetLocalPositionAndRotation(Vector3.Lerp(from,to,body/(steps-1)),Quaternion.Euler(0,yaw,0));

            float lift=Sin(PI*u);
            for(int i=0;i<2;i++)
            {
                bool moving=i==step%2;
                float foot=moving ? SmoothStep(Max(0,step-1),Min(steps-1,step+1),u) : step;
                // Компенсируем движение корпуса, чтобы опорная стопа не скользила по полу.
                Vector3 shift=new(0,moving ? .067f*lift*lift : 0,(body-foot)*length);
                boots[i].localPosition=legs[i].localPosition+shift;
                var shin=Vector3.down*.24f+shift;
                legs[i].localRotation=Quaternion.FromToRotation(Vector3.down,shin);
                legs[i].localScale=new(1,shin.magnitude/.24f,1);
            }
            return step%2==0 ? lift : -lift;
        }

        // Локти направлены наружу и вниз; обе секции руки равной длины.
        public void Reach(int i,Vector3 target)
        {
            var shoulder=sleeves[i].localPosition;
            var d=Vector3.ClampMagnitude(target-shoulder,.439f);
            var bend=Vector3.ProjectOnPlane(new(i==0?-.6f:.6f,-1,.3f),d).normalized;
            var elbow=d*.5f+bend*Sqrt(.22f*.22f-d.sqrMagnitude*.25f);
            sleeves[i].localRotation=Quaternion.FromToRotation(Vector3.down,elbow);
            cuffs[i].localPosition=shoulder+elbow;
            cuffs[i].localRotation=Quaternion.FromToRotation(Vector3.down,d-elbow);
            hands[i].localPosition=shoulder+d;
        }

        public void Pose(float time,float look,float pitch,float stride=0,bool warning=false)
        {
            float phase=time*2*PI/Line.Duration;
            float breath=Sin(phase*8);
            torso.localPosition=Vector3.up*(.008f*breath+.022f*Abs(stride));
            head.localRotation=Quaternion.Euler(pitch+breath*2,look+3*Sin(phase*4),3*Sin(phase*5));
            tail.localRotation=Quaternion.Euler(0,52*Sin(phase*10),0);
            float blink=Clamp01((Abs(Repeat(time,Line.Duration/7)-.93f)-.025f)*13);
            int frame=RoundToInt((1-blink)*(BlinkFrames-1));
            if(frame!=blinkFrame)
            {
                blinkFrame=frame;
                face.SetTextureOffset("_BaseMap",new(0,frame/(float)BlinkFrames));
            }
            for(int i=0;i<2;i++)
            {
                int s=i*2-1;
                ears[i].localRotation=Quaternion.Euler(4*breath,0,-s*(warning?43:16+4*Sin(phase*17+i)));
            }
            if(alert.gameObject.activeSelf!=warning) alert.gameObject.SetActive(warning);
            if(warning && Camera.main is Camera camera) alert.rotation=camera.transform.rotation;
        }
    }
}
