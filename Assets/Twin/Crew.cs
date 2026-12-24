using UnityEngine;
using static UnityEngine.Mathf;

namespace Workshop
{
    /// <summary>Смена участка. Положение и жесты вычисляются из времени линии, без отдельных таймеров.</summary>
    public sealed class Crew : MonoBehaviour
    {
        const int Dark=0x20344E, Steel=0x557489, Mint=0x40FADB, Yellow=0xFFC43D;
        Line line;
        CrewMesh mesh;
        CrewMember machinist,inspector,clerk;
        Transform tablet,scan,button;

        public static Crew Create(Line line)
        {
            var crew=CrewMesh.Joint(line.transform,"05 · Персонал",Vector3.zero).gameObject.AddComponent<Crew>();
            crew.line=line;
            crew.Build();
            return crew;
        }

        public void ShowNext(Observer observer)
        {
            gameObject.SetActive(true);
            if(observer.Worker==machinist.root) observer.FollowWorker(inspector.root,43,16);
            else if(observer.Worker==inspector.root) observer.FollowWorker(clerk.root,-43,23);
            else observer.FollowWorker(machinist.root,-40,14);
        }

        void Build()
        {
            mesh=new CrewMesh(line.off.shader);
            machinist=new(mesh,transform,"Оператор ЧПУ",0x593449,0x04ADAA,Yellow,0);
            inspector=new(mesh,transform,"Контролёр ОТК",0x535087,0xF06145,0xFFFAE6,1);
            clerk=new(mesh,transform,"Кладовщица",0xD36839,0x4786EC,0x43DCCE,2);

            // Выносной пост управления вне траектории захвата.
            machinist.root.SetLocalPositionAndRotation(new(-1.09f,0,-1.69f),Quaternion.Euler(0,-78,0));
            mesh.Band(Dark,new(0,.036f,0),.202f,.065f,.18f);
            mesh.Band(Steel,new(0,.328f,0),.054f,.574f,.054f);
            mesh.Box(Dark,new(0,.605f,0),.52f,.107f,.286f);
            mesh.Box(Steel,new(0,.663f,0),.494f,.019f,.264f);
            mesh.Box(Dark,new(.085f,.683f,0),.252f,.018f,.212f);
            for(int i=0;i<4;i++) mesh.Box(Mint,new(.085f,.694f,.076f-.047f*i),.19f-.031f*i,.006f,.02f);
            mesh.Band(Dark,new(-.131f,.686f,.033f),.074f,.029f,.074f);
            var panel=mesh.Part(machinist.root,"Пост управления",new(0,0,-.485f));
            mesh.Band(Yellow,Vector3.zero,.056f,.048f,.056f);
            button=mesh.Part(panel,"Пуск",new(-.131f,.718f,.033f));

            mesh.Box(Dark,Vector3.zero,.34f,.038f,.239f);
            mesh.Box(0xB4F7FF,new(0,.021f,0),.296f,.009f,.201f);
            for(int i=0;i<3;i++)
            {
                mesh.Box(Steel,new(.028f,.027f,.059f-.056f*i),.178f,.005f,.017f);
                mesh.Box(0x009486,new(-.103f,.027f,.059f-.056f*i),.03f,.005f,.029f);
            }
            tablet=mesh.Part(inspector.root,"Лист контроля",new(.051f,.567f,-.339f));
            tablet.localRotation=Quaternion.Euler(19,0,0);

            mesh.Box(Dark,new(0,.052f,0),.067f,.163f,.067f);
            mesh.Box(Yellow,new(0,.14f,-.036f),.125f,.099f,.191f);
            mesh.Box(Dark,new(0,.14f,-.135f),.108f,.078f,.02f);
            mesh.Box(Mint,new(0,.14f,-.147f),.086f,.032f,.009f);
            var scanner=mesh.Part(clerk.RightHand,"Сканер");
            mesh.Box(0xFF4944,new(0,0,-.256f),.01f,.009f,.51f);
            mesh.Box(0xFF4944,new(0,0,-.51f),.25f,.008f,.009f);
            scan=mesh.Part(scanner,"Считывание",new(0,.14f,-.15f));
            mesh.Finish();
        }

        static float Ramp(float t,float a,float b) => SmoothStep(0,1,InverseLerp(a,b,t));

        void LateUpdate()
        {
            float t=line.Projection ? 0 : line.Seconds;
            bool warning=line.signal.sharedMaterial==line.red || line.limit.sharedMaterial==line.amber;
            Operate(t,warning);
            Inspect(t);
            Receive(t);
        }

        void Operate(float t,bool warning)
        {
            float press=Ramp(t,6.6f,7.36f)-Ramp(t,7.65f,8.1f);
            float watch=Ramp(t,7.6f,8.5f)-Ramp(t,12.4f,13.3f);
            machinist.Pose(t,-66*watch, -22+43*watch,0,warning);
            machinist.Reach(0,Vector3.Lerp(new(-.239f,.552f,-.268f),new(-.131f,.793f,-.424f),press));
            machinist.Reach(1,new(.207f,.597f,-.291f));
            button.localPosition=new(-.131f,.718f-.022f*press,.033f);
        }

        void Inspect(float t)
        {
            // От выхода рольганга к месту остановки тележки, мимо торца ограждения.
            Vector3 post=new(5.75f,0,-2.61f),dock=new(5.19f,0,-3.15f);
            float stride=t<22
                ? inspector.Walk(post,53,dock,89,InverseLerp(16,19,t))
                : inspector.Walk(dock,89,post,53,InverseLerp(22,25,t));
            float check=Ramp(t,18.3f,19)-Ramp(t,21.2f,22);
            float note=Ramp(t,21,21.6f)-Ramp(t,23.2f,24);
            inspector.Pose(t+1,19*check,-18+12*check,stride);
            tablet.localPosition=new(.051f,.567f+.068f*check,-.339f);
            inspector.Reach(1,tablet.localPosition+new Vector3(.136f,-.029f,.041f));
            inspector.Reach(0,Vector3.Lerp(new(-.139f,.585f+.065f*check,-.303f),
                new(-.04f+.064f*Sin(t*15),.682f,-.337f),note));
        }

        void Receive(float t)
        {
            Vector3 dock=new(-4.45f,0,-2.1f),post=new(-3.73f,0,-1.38f);
            float stride=t<20.7f
                ? clerk.Walk(dock,-14,post,-49,InverseLerp(2,5.2f,t))
                : clerk.Walk(post,-49,dock,-14,InverseLerp(20.7f,23.9f,t));
            float read=Ramp(t,23.9f,24.8f)-Ramp(t,26.35f,27);
            clerk.Pose(t+2,-17+17*read,-10+12*read,stride);
            clerk.Reach(0,Vector3.Lerp(new(-.29f,.338f,-.094f),new(-.174f,.97f,-.337f),read));
            clerk.Reach(1,new(.267f,.312f,-.118f));
            clerk.RightHand.localRotation=Quaternion.Euler(-9*read,-14*read,0);
            bool scanning=t>=24.8f && t<25.72f;
            if(scan.gameObject.activeSelf!=scanning) scan.gameObject.SetActive(scanning);
        }

        void OnDestroy() => mesh?.Release();
    }
}
