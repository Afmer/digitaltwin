using UnityEngine;
using static Workshop.Kit;

namespace Workshop
{
    /// <summary>Создаёт в редакторе станок ЧПУ, очередь заготовок и две стадии обработки одной детали.</summary>
    public static class Mill
    {
        /// <summary>
        /// Собирает корпус и пульт, выделяет стол, каретку и шпиндель в подвижные группы.
        /// Сохраняет в line ссылки на эти группы, индикаторы и надпись с номером инструмента.
        /// </summary>
        public static void Build(Transform parent, Line line)
        {
            var m = Group(parent,"02 · CNC-001",Vector3.zero);
            Box(m,"Плита",new(0,.12f,.62f),new(2.94f,.22f,2.88f),"Coal",.065f);
            Box(m,"Станина",new(0,.47f,.62f),new(3.08f,.59f,2.93f),"White",.077f);
            Box(m,"Пояс",new(0,.33f,-.848f),new(2.98f,.078f,.025f),"Teal");
            Box(m,"Стол",new(0,.784f,.62f),new(3,.095f,2.84f),"Iron");
            for(int i=-6;i<=6;i++)
                Box(m,"Т-паз",new(i*.213f,.84f,.23f),new(.181f,.034f,1.96f),"Steel",.009f);
            Box(m,"Задняя стенка",new(0,1.99f,1.825f),new(3.05f,2.58f,.52f),"Iron",.058f);
            for(int i=0;i<10;i++)
                Box(m,"Защита направляющих",new(0,1.05f+i*.21f,1.56f),new(2.22f,.196f,.085f),"Coal");
            for(int s=-1;s<=1;s+=2)
            {
                var p = Group(m,"Стойка",new(s*1.33f,0,1.4f));
                Box(p,"Корпус",new(0,1.94f,0),new(.51f,2.44f,1.47f),"White",.061f);
                Box(p,"Экран",new(0,1.94f,-.739f),new(.38f,1.99f,.046f),"Blue");
                Box(p,"Светильник",new(-s*.193f,1.98f,-.757f),new(.027f,1.85f,.027f),"Ice");
                for(int i=0;i<6;i++) Box(p,"Вентиляция",new(s*.254f,2.37f+i*.071f,0),new(.02f,.031f,.78f),"Iron");
                for(int i=0;i<6;i++) Box(m,"Решётка",new(s*.995f,.45f+i*.041f,-.85f),new(.63f,.018f,.02f),"Iron");
            }
            Box(m,"Траверса",new(0,3.225f,1.42f),new(3.21f,.54f,1.53f),"White",.075f);
            Box(m,"Фасад",new(0,3.2f,.643f),new(3.1f,.421f,.072f),"Blue",.037f);
            Box(m,"Линия",new(0,3.013f,.598f),new(3.02f,.042f,.021f),"Mint");
            Label(m,"CNC–001",new(0,3.23f,.596f),.202f,"F5FBFF");
            for(int i=0;i<3;i++)
                Box(m,"Знак",new(-1.28f+i*.111f,3.225f,.6f),new(.076f,.204f,.021f),"Teal")
                    .localRotation=Quaternion.Euler(0,0,-22);
            var stack=Group(m,"Световая колонна",new(1.29f,3.48f,1.1f));
            Cyl(stack,"Опора",new(0,.084f,0),.078f,.2f,"Iron");
            Cyl(stack,"Корпус",new(0,.33f,0),.161f,.372f,"Coal");
            line.signal=Cyl(stack,"Состояние",new(0,.263f,0),.167f,.135f,"Mint").GetComponent<Renderer>();
            line.limit=Cyl(stack,"Предел осей",new(0,.418f,0),.167f,.135f,"Alert").GetComponent<Renderer>();
            line.green=Finish("Mint"); line.amber=Finish("Alert"); line.red=Finish("Stop"); line.off=Finish("Iron");

            var panel=Group(m,"Пульт",new(1.52f,1.73f,.52f));
            panel.localRotation=Quaternion.Euler(0,-12,0);
            Box(panel,"Корпус",Vector3.zero,new(.52f,.96f,.225f),"Coal",.04f);
            Box(panel,"Дисплей",new(0,.178f,-.119f),new(.441f,.489f,.021f),"Blue");
            Label(panel,"T05",new(0,.235f,-.134f),.112f,"78FEDA");
            line.toolNumber=panel.GetComponentInChildren<TextMesh>();
            for(int i=0;i<4;i++) for(int j=0;j<3;j++)
                Box(panel,"Клавиша",new(-.165f+i*.109f,-.15f-.083f*j,-.124f),new(.078f,.057f,.032f),
                    i==3 ? j==2?"Red":"Teal":"Steel",.007f);

            line.table = Group(m,"Стол XY • A/C",new(0,1.02f,-.12f));
            Cyl(line.table,"Основание",new(0,-.099f,0),.8f,.135f,"Coal");
            Cyl(line.table,"Диск",new(0,-.036f,0),.77f,.059f,"Teal");
            Cyl(line.table,"Патрон",new(0,-.013f,0),.66f,.026f,"Steel");
            for(int i=0;i<4;i++)
            {
                var jaw=Group(line.table,"Упор",Vector3.zero);
                jaw.localRotation=Quaternion.Euler(0,90*i,0);
                Box(jaw,"Кулачок",new(0,.006f,.70f),new(.129f,.023f,.132f),"Coal");
            }
            // Асимметричная риска показывает поворот круглого стола даже при установленной детали.
            Box(line.table,"Индекс C",new(0,.009f,-.707f),new(.117f,.029f,.162f),"Yellow",0);
            Box(line.table,"Индекс C • торец",new(0,-.067f,-.8f),new(.117f,.131f,.012f),"Yellow",0);
            line.carriage = Group(m,"Каретка XYZ",new(0,2,.8f));
            var head = line.carriage;
            line.ram=Box(m,"Ползун",new(0,2,.33f),new(.48f,.53f,.93f),"Iron",.046f);
            Box(head,"Шпиндельная бабка",new(0,.592f,0),new(.61f,.56f,.59f),"White",.058f);
            Box(head,"Облицовка",new(0,.58f,-.293f),new(.457f,.36f,.044f),"Teal");
            for(int i=0;i<3;i++) Box(head,"Ребро",new(0,.49f+.07f*i,-.32f),new(.24f,.027f,.01f),"Coal");
            line.spindle = Group(head,"Шпиндель",Vector3.zero);
            Cyl(line.spindle,"Фланец",new(0,.289f,0),.425f,.093f,"Coal");
            Cyl(line.spindle,"Цанга",new(0,.193f,0),.249f,.103f,"Steel");
            Cyl(line.spindle,"Патрон",new(0,.128f,0),.193f,.083f,"Iron");
            Cyl(line.spindle,"Инструмент",new(0,.045f,0),.094f,.09f,"Steel");
            Box(line.spindle,"Метка",new(0,.289f,-.425f),new(.068f,.093f,.012f),"Yellow",0);
        }

        /// <summary>Заполняет входную очередь и создаёт заготовку и фланец под общим родителем для смены вида в ходе обработки.</summary>
        public static void Parts(Transform root, Line line)
        {
            var parts=Group(root,"06 · Детали",Vector3.zero);
            line.queue = new Transform[2];
            for(int i=0;i<line.queue.Length;i++)
            {
                line.queue[i]=Group(parts,"Очередь",Vector3.zero);
                Blank(line.queue[i]);
            }
            line.part=Group(parts,"Деталь",Vector3.zero);
            line.billet=Group(line.part,"Прокат",Vector3.zero).gameObject;
            Blank(line.billet.transform);
            var f=Group(line.part,"Фланец",Vector3.zero);
            line.flange=f.gameObject;
            Cyl(f,"Обод",new(0,.068f,0),.62f,.136f,"Steel");
            Cyl(f,"Метка контроля",new(0,.074f,0),.623f,.056f,"Teal");
            Cyl(f,"Ступица",new(0,.17f,0),.37f,.08f,"White");
            Cyl(f,"Расточка",new(0,.211f,0),.212f,.003f,"Coal");
            for(int i=0;i<8;i++)
                Cyl(f,"Сверление", Quaternion.Euler(0,i*45,0)*new Vector3(.242f,.137f,0),.064f,.004f,"Coal");
        }

        /// <summary>Собирает цилиндрическую заготовку с припуском и торцом относительно основания детали.</summary>
        static void Blank(Transform parent)
        {
            Cyl(parent,"Заготовка",new(0,.105f,0),.62f,.21f,"Steel");
            CylinderByDiameter(parent,"Припуск",new(0,.108f,0),2*Line.BlankRadius,.098f,"Blue");
            Cyl(parent,"Торец",new(0,.211f,0),.565f,.003f,"Iron");
        }
    }
}
