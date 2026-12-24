using UnityEngine;
using static Workshop.Kit;

namespace Workshop
{
    /// <summary>Создаёт неподвижное окружение производственного участка: помещение, разметку, ограждения и склад.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Hall
    {
        public const float DockSurface = .003f;
        static Transform room;

        /// <summary>Размещает элементы здания, обозначает рабочую зону и маршрут тележки, расставляет мебель и складские объекты.</summary>
        public static void Build(Transform parent)
        {
            room = Group(parent, "01 · Цех", Vector3.zero);
            Panel("Промышленный пол", 0,-.1f,0, 40,.2f,36, "Floor");
            for (int i = -8; i <= 8; i++)
            {
                Panel("Шов",i*2,.001f,0, .013f,.002f,34,"Mat");
                Panel("Шов",0,.001f,i*2, 36,.002f,.013f,"Mat");
            }
            Panel("Участок 01",0,.004f,.8f,9.44f,.008f,5.6f,"Mat");
            for (int s = -1; s <= 1; s += 2)
            {
                Panel("Контур",s*4.68f,.009f,.8f,.055f,.002f,5.6f,"Yellow");
                Panel("Контур",0,.009f,.8f+2.76f*s,9.4f,.002f,.055f,"Yellow");
                Panel("Маршрут",-.58f,.005f,-3.1f+s*.83f,10.3f,.003f,.044f,"White");
                for (int i=0; i<6; i++)
                    Panel("Контрастная разметка",s*(4.56f-.16f*i),.012f,3.37f,.071f,.004f,.31f,"Yellow")
                        .localRotation = Quaternion.Euler(0,35,0);
                for (int i = -2; i < 3; i++)
                    Panel("Направление",i*1.35f,.006f,-3.1f+s*.09f,.067f,.002f,.28f,"Yellow")
                        .localRotation = Quaternion.Euler(0,s*41,0);
                Panel("Стыковка",s*3.82f,DockSurface / 2,-3.1f,1.52f,DockSurface,1.56f,"Mat");
                for (int j=-1;j<=1;j+=2)
                    Panel("Метка",s*3.82f+.72f*j,DockSurface + .0005f,-3.1f,.075f,.001f,1.56f,"Yellow");
            }
            for(int j=0;j<20;j++)
                Panel("Разделитель",j*.52f-5.31f,.004f,-3.1f,.25f,.003f,.028f,"White");

            Panel("Стена",0,3.65f,5.6f,36,7.3f,.24f,"Wall");
            Panel("Цоколь",0,.72f,5.43f,36,1.44f,.14f,"Blue");
            Panel("Кант",0,1.46f,5.34f,36,.12f,.09f,"Teal");
            for(int i=-4;i<=4;i++)
            {
                float x=i*3.2f;
                Panel("Окно",x,4.35f,5.4f,3.14f,2.4f,.12f,"Glass");
                for (int j=-1;j<=1;j++)
                    Panel("Импост",x+.78f*j,4.35f,5.3f,.049f,2.4f,.09f,"Iron");
                Panel("Колонна",x+1.6f,3.6f,5.22f,.19f,7.2f,.45f,"Iron");
                Panel("Накладка",x+1.6f,3.6f,4.98f,.26f,7.2f,.06f,"Blue");
                Panel("Защита",x+1.6f,.51f,5,.31f,1.02f,.35f,"Yellow");
                for(int j=0;j<3;j++)
                    Panel("Полоса",x+1.6f,.25f+j*.29f,4.819f,.314f,.086f,.02f,"Coal");
                Panel("Линейный светильник",x,2.84f,5.18f,2.4f,.14f,.22f,"Iron");
                Panel("Рассеиватель",x,2.811f,5.063f,2.28f,.07f,.02f,"Lamp");
            }
            for(int j=0;j<4;j++) Panel("Ригель",0,3.15f+.8f*j,5.29f,36,.065f,.12f,"Iron");
            for(int i=0;i<2;i++)
                Cyl(room,"Магистраль",new Vector3(0,2.38f+i*.21f,5.03f),.116f,32,i==0?"Steel":"Teal")
                    .localRotation = Quaternion.Euler(0,0,90);
            for(int i=-1;i<=1;i+=2)
            {
                var wall = Group(room,"Боковая стена",new Vector3(10*i,0,2.75f));
                Box(wall,"Панель",new Vector3(0,3.2f,0),new Vector3(.35f,6.4f,5.5f),"Wall");
                Box(wall,"Панель",new Vector3(0,.68f,0),new Vector3(.4f,1.36f,5.5f),"Blue");
                for(int j=-1;j<=1;j++)
                    Box(wall,"Стойка",new Vector3(0,3.2f,2.6f*j), new Vector3(.59f,6.4f,.23f),"Iron");
            }

            Rack(-6.48f,2.96f);
            Rack(6.34f,3.23f);
            for(int i=0;i<2;i++) Cabinet(2.62f+i*.92f,3.46f);
            for(int i=0;i<2;i++) Cabinet(-2.87f+i*.88f,3.92f);
            Rail(-5.1f,.94f,3.2f);
            Rail(5.1f,-.2f,3.82f);
            Crate(-6.27f,.01f,-.03f);
            Crate(6.46f,.01f,-.9f);
            Crate(6.46f,.01f,.51f);
            Crate(6.46f,1.05f,.51f);
            Dock();
        }

        /// <summary>Добавляет в группу цеха прямоугольную деталь без скругления по координатам центра и трём размерам.</summary>
        static Transform Panel(string name, float x, float y, float z, float w, float h, float d, string color)
            => Box(room, name, new Vector3(x,y,z), new Vector3(w,h,d), color, 0);

        /// <summary>Собирает секцию ограждения заданной длины из стоек, опор и двух поручней.</summary>
        static void Rail(float x, float z, float length)
        {
            for(int i=-1;i<=1;i++)
            {
                float p=z+length*i/2;
                Panel("Отбойник",x,.5f,p,.09f,1,.09f,"Yellow");
                Panel("Пята",x,.06f,p,.24f,.12f,.22f,"Coal");
                Panel("Отражатель",x,.67f,p,.094f,.12f,.094f,"Coal");
            }
            foreach(float y in new[]{.38f,.97f})
                Panel("Поручень",x,y,z,.082f,.082f,length,"Yellow");
        }

        /// <summary>Размещает шкаф с дверцей, индикацией и вентиляционными решётками.</summary>
        static void Cabinet(float x, float z)
        {
            Panel("Шкаф",x,1.05f,z,.85f,1.94f,.7f,"White");
            Panel("Плинтус",x,.09f,z,.82f,.18f,.61f,"Coal");
            Panel("Ручка",x+.29f,1.07f,z-.375f,.045f,.32f,.048f,"Coal");
            Panel("Индикация",x-.22f,1.71f,z-.36f,.25f,.07f,.03f,"Mint");
            for(int j=0;j<5;j++) Panel("Решётка",x,.32f+.05f*j,z-.36f,.54f,.024f,.024f,"Iron");
        }

        /// <summary>Собирает стеллаж и размещает на его полках грузовые ящики.</summary>
        static void Rack(float x, float z)
        {
            for(int s=-1;s<=1;s+=2)
            for(int t=-1;t<=1;t+=2)
                Panel("Стеллаж",x+s*1.27f,1.57f,z+t*.61f,.105f,3.14f,.102f,"Blue");
            for(int j=0;j<3;j++)
            {
                float y=.18f+j*1.1f;
                Panel("Полка",x,y,z,2.54f,.095f,1.2f,"Iron");
                Panel("Траверса",x,y,z-.62f,2.58f,.12f,.082f,"Orange");
                for(int i=-1;i<2;i++)
                {
                    if(i==1 && j==2) continue;
                    string paint=(j+i)%2==0?"Blue":"Teal";
                    Panel("Тара",x+i*.78f,y+.39f,z,.71f,.64f,1.04f,paint);
                    Panel("Крышка",x+i*.78f,y+.72f,z,.75f,.08f,1.08f,"Iron");
                    Panel("Этикетка",x+i*.78f,y+.51f,z-.526f,.27f,.123f,.02f,"White");
                }
            }
        }

        /// <summary>Строит один ящик с обвязкой и маркировкой в заданной точке цеха.</summary>
        static void Crate(float x, float y, float z)
        {
            Panel("Ящик",x,y+.56f,z,1.3f,.89f,1.15f,"Board");
            for(int i=-1;i<=1;i++)
                Panel("Поддон",x+.51f*i,y+.06f,z,.2f,.12f,1.18f,"Crate");
            for(int s=-1;s<=1;s+=2)
                Panel("Лента",x+.42f*s,y+.56f,z,.047f,.92f,1.16f,"Iron");
            Panel("Маркировка",x+.07f,y+.69f,z-.58f,.38f,.23f,.016f,"White");
        }

        /// <summary>Создаёт приёмный стол и кожух склада в конце маршрута тележки с готовыми фланцами.</summary>
        static void Dock()
        {
            var dock=Group(room,"Склад готовых деталей",new Vector3(-5.64f,0,-3.1f));
            Box(dock,"Корпус",new Vector3(0,.41f,0),new Vector3(1.95f,.8f,1.24f),"Blue",.07f);
            Box(dock,"Приёмный стол",new Vector3(0,.81f,0),new Vector3(1.99f,.06f,1.29f),"Steel");
            Box(dock,"Кожух",new Vector3(-.43f,1.29f,0),new Vector3(1.17f,.99f,1.33f),"White",.065f);
            Box(dock,"Вход",new Vector3(.161f,1.1f,0),new Vector3(.023f,.52f,1.06f),"Coal");
            Box(dock,"Статус",new Vector3(-.43f,1.57f,-.67f),new Vector3(.83f,.045f,.02f),"Mint");
            Label(dock,"СКЛАД",new Vector3(-.43f,1.28f,-.672f),.153f,"20374B");
        }
    }
}
