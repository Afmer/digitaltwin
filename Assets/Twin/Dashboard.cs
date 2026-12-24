using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using UnityEngine.InputSystem;
using static Workshop.Observer;

namespace Workshop
{
    /// <summary>
    /// Отображает пульт оператора средствами IMGUI. Показывает телеметрию, принимает ручные
    /// параметры и передаёт команды управления циклом и камерой соответствующим компонентам.
    /// </summary>
    public sealed class Dashboard : MonoBehaviour
    {
        public Observer observer;
        public Font regular, medium;

        readonly List<GUIContent> labels = new(80);
        readonly Dictionary<(int, bool, TextAnchor, Color), GUIStyle> styles = new();
        readonly Color navy = Rgb(0x101D2B), deep = Rgb(0x0B1622), slate = Rgb(0x1C3043),
            border = Rgb(0x2A4053), white = Rgb(0xF0F6FC), grey = Rgb(0xBDCDDB),
            mint = Rgb(0x3DE2C1), gold = Rgb(0xFFBB55), green = Rgb(0x193F41);
        readonly string[] views = { "Обзор", "Станок", "Транспорт", "Обход", "Ручной режим" };
        readonly int[] speeds = { 1, 2, 4 };
        readonly string[] speedLabels = { "1×", "2×", "4×" };
        readonly string[] axisNames = { "X", "Y", "Z", "A", "C" };
        readonly string[] positions = new string[5], ranges = new string[5];
        int nextLabel;
        float width, height, edge;
        Machine displayed;
        string problem, status, rpm, tool, stamp, counter, period, clock, stock;
        int attempts = -1, successes = -1, tenth = -1, count = -1;
        float interval = -1;
        GUIStyle numeric, thumb;
        string editing, draft, rangeHint, tableReadout;
        Vector2Int lastOffset;
        bool invalid;

        Crew crew;
        Line line => observer.line;
        CncFeed feed => line.feed;

        /// <summary>Преобразует код цвета вида 0xRRGGBB в непрозрачный цвет Unity.</summary>
        static Color Rgb(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);

        /// <summary>Форматирует число с точкой и максимум двумя дробными знаками независимо от языка системы.</summary>
        static string Number(double n) => n.ToString("0.##",CultureInfo.InvariantCulture);

        /// <summary>При перерисовке заполняет прямоугольник заданным цветом и при необходимости скругляет углы.</summary>
        static void Fill(float x,float y,float w,float h,Color c,float radius=0)
        {
            if (Event.current.type == EventType.Repaint && w>0)
                GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,radius);
        }

        /// <summary>Отключает автоматическую компоновку: пульт сам рассчитывает размеры и положение элементов.</summary>
        void Awake() => useGUILayout = false;

        void Start() => crew=Crew.Create(line);

        void Update()
        {
            if(Application.isFocused && !observer.EditingNumber && Keyboard.current?.digit6Key.wasPressedThisFrame==true)
                crew.ShowNext(observer);
        }

        /// <summary>Обрабатывает события IMGUI в масштабе окна и выбирает панель телеметрии или ручного ввода.</summary>
        void OnGUI()
        {
            if(observer.Clean || observer.Scale<=0 || Event.current.type==EventType.Layout) return;
            nextLabel=0;
            float scale=observer.Scale;
            width=Screen.width/scale;
            height=Screen.height/scale;
            edge=width-Rail;
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            TopBar();
            RefreshText();
            if(line.Manual) ManualPanel();
            else
            {
                Telemetry();
                Transport();
            }
            GUI.matrix=matrix;
        }

        /// <summary>Рисует вкладки видов, переключает камеру и показывает источник показаний и время последнего опроса.</summary>
        void TopBar()
        {
            Fill(0,0,width,Header,deep);
            Fill(0,Header-1,width,1,border);
            // Три ребра станка разной высоты образуют эмблему цеха.
            for(int i=0;i<3;i++) Fill(23+10*i,29-5*i,7,17+5*i,mint,2);
            float x=edge-564;
            bool compact=x<369;
            if(observer.Worker) Write(65,compact?18:7,x-183,30,observer.Worker.name,compact?15:19,white,true);
            else Write(65,compact?18:7,135,30,"Участок 01",22,white,true);
            if(!compact) Write(66,34,242,22,"МЕХАНИЧЕСКАЯ ОБРАБОТКА",12,grey,true);
            if(crew && Button(x-115,15,101,37,"Персонал",crew.gameObject.activeSelf))
            {
                if(observer.Worker) observer.SetCloseUp(false);
                crew.gameObject.SetActive(!crew.gameObject.activeSelf);
            }
            for(int i=0;i<views.Length;i++)
            {
                float w=i==4?141:i==2?115:88;
                if(Button(x,15,w,37,views[i],!observer.Worker && observer.View==i)) observer.Select(i);
                x+=w+6;
            }
            Fill(edge,0,1,Header,border);
            Write(edge+22,10,265,23,"ИСТОЧНИК ДАННЫХ",12,grey,true);
            if(line.Manual)
            {
                Write(edge+22,30,276,24,"●  Ручной ввод",17,gold,true);
                return;
            }
            var live = feed.Online;
            string source = live ? "Сервер" : feed.Busy && feed.Attempts==1 ? "Запрос…" :
                feed.HasLiveData ? "Кэш" : feed.Data!=null ? "Снимок" : "Нет данных";
            Fill(edge+22,41,9,9,live?mint:gold,5);
            Write(edge+39,30,125,30,source,17,live?mint:gold,true);
            Right(edge+145,30,153,30,feed.LastPoll,16,white);
        }

        /// <summary>Готовит подписи осей, предупреждений и счётчиков только при изменении снимка или отображаемых значений.</summary>
        void RefreshText()
        {
            var m = line.Manual ? null : line.Source.Data;
            if(m != null && displayed != m)
            {
                displayed = m;
                var a=m.axes;
                var axes=new[] { a.x, a.y, a.z, a.a, a.c };
                problem="";
                for(int i=0;i<axes.Length;i++)
                {
                    var axis=axes[i];
                    positions[i]=Number(axis.current_position)+(axis.units=="degrees"?"°":" мм");
                    ranges[i]=Number(axis.min_position)+" … "+Number(axis.max_position);
                    if(axis.OutOfRange) problem+=(problem.Length>0?", ":"")+axisNames[i];
                }
                if(problem.Length>0) problem="Вне диапазона: "+problem;
                status=m.status.ToUpperInvariant();
                rpm=Number(m.spindle.speed)+" об/мин";
                tool=$"T{m.tool_changer.current_tool:00}  ·  {m.tool_changer.position}";
                stamp=DateTimeOffset.TryParse(m.timestamp,CultureInfo.InvariantCulture,DateTimeStyles.AssumeUniversal,out var time)
                    ? time.UtcDateTime.ToString("dd.MM.yyyy   HH:mm:ss") : m.timestamp;
            }
            if(attempts!=feed.Attempts || successes!=feed.Successes)
            {
                attempts=feed.Attempts;
                successes=feed.Successes;
                counter=$"Успешно {successes}/{attempts}";
            }
            if(interval!=feed.interval)
            {
                interval=feed.interval;
                period="Опрос: "+Number(interval)+" с";
            }
            int tick=Mathf.RoundToInt(line.Seconds*10);
            if(tick!=tenth)
            {
                tenth=tick;
                clock=$"{tenth*.1f:00.0} / {Line.Duration} с";
            }
            if(count!=line.Count)
            {
                count=line.Count;
                stock=count.ToString("D3");
            }
        }

        /// <summary>Рисует текст в границах поля, повторно используя подготовленные стили и объекты подписей.</summary>
        void Write(float x,float y,float w,float h,string s,int size,Color c,bool bold=false,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            if(Event.current.type != EventType.Repaint) return;
            // Для каждой видимой надписи повторно используем один объект, даже когда меняются показания часов или счётчика.
            if(nextLabel == labels.Count) labels.Add(new GUIContent());
            var label=labels[nextLabel++];
            if(label.text!=s) label.text=s;
            var key=(size,bold,anchor,c);
            if(!styles.TryGetValue(key,out var style))
            {
                style=new GUIStyle
                {
                    font=bold?medium:regular, fontSize=size, alignment=anchor,
                    clipping=TextClipping.Clip, richText=false, wordWrap=false
                };
                style.normal.textColor=c;
                styles.Add(key,style);
            }
            style.Draw(new Rect(x,y,w,h),label,false,false,false,false);
        }

        /// <summary>Выводит подпись по центру кнопки или индикатора.</summary>
        void Center(float x,float y,float w,float h,string s,int size,Color c)
            => Write(x,y,w,h,s,size,c,true,TextAnchor.MiddleCenter);

        /// <summary>Выравнивает значения по правому краю, чтобы разряды чисел оставались в одной колонке.</summary>
        void Right(float x,float y,float w,float h,string s,int size,Color c)
            => Write(x,y,w,h,s,size,c,true,TextAnchor.MiddleRight);

        /// <summary>Оформляет кнопку с учётом выбора и наведения. Возвращает true при нажатии, а не пока кнопка выделена.</summary>
        bool Button(float x,float y,float w,float h,string s,bool active=false,int size=15)
        {
            var r=new Rect(x,y,w,h);
            bool hover=r.Contains(Event.current.mousePosition);
            Fill(x,y,w,h,active?mint:hover?border:slate,6);
            Center(x,y,w,h,s,size,active?deep:white);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }

        /// <summary>Снимает фокус с числового поля и возвращает камере обработку горячих клавиш.</summary>
        void EndEdit()
        {
            GUI.FocusControl(null);
            editing=null;
            observer.EditingNumber=false;
        }

        /// <summary>
        /// Связывает поле ввода и ползунок одного параметра. Принимает точку или запятую,
        /// проверяет диапазон и при ошибке оставляет последнее допустимое значение.
        /// </summary>
        /// <param name="y">Высота верхней границы строки от края пульта в логических пикселях.</param>
        /// <param name="label">Подпись параметра и идентификатор редактируемого поля.</param>
        /// <param name="unit">Единица измерения для подписи и подсказки.</param>
        /// <param name="value">Текущее значение параметра.</param>
        /// <param name="min">Нижняя допустимая граница.</param>
        /// <param name="max">Верхняя допустимая граница.</param>
        /// <param name="integer">Требовать целое число для оборотов или номера инструмента.</param>
        float Setting(float y, string label, string unit, float value, float min, float max, bool integer=false)
        {
            float x=edge+22;
            var box=new Rect(x+145,y,88,31);
            var e=Event.current;
            if(e.type==EventType.MouseDown && box.Contains(e.mousePosition))
            {
                editing=label;
                draft=Number(value);
            }
            bool focused=editing==label;
            var track=new Rect(x,y+33,276,25);
            Write(x,y,142,31,label,16,white,true);
            Fill(box.x,y,box.width,31,focused?mint:box.Contains(e.mousePosition)?grey:border,5);
            Fill(box.x+1,y+1,box.width-2,29,deep,4);
            Write(x+239,y,42,31,unit,13,grey);
            string text=GUI.TextField(box,focused?draft:Number(value),9,numeric);
            if(focused)
            {
                draft=text;
                if(float.TryParse(text.Replace(',','.'),NumberStyles.AllowLeadingSign|NumberStyles.AllowDecimalPoint,
                    CultureInfo.InvariantCulture,out float parsed) && parsed>=min && parsed<=max &&
                    (!integer || parsed==Mathf.Round(parsed))) value=parsed;
                else
                {
                    invalid=true;
                    Fill(box.x+4,y+29,80,2,gold);
                }
            }
            if(focused || editing==null && (box.Contains(e.mousePosition) || track.Contains(e.mousePosition)))
                rangeHint=$"{(integer?"Целое число":"Диапазон")}: {min} … {max} {(unit=="№"?"":unit)}";
            float next=GUI.HorizontalSlider(track,value,min,max,GUIStyle.none,thumb);
            if(next!=value) value=integer?Mathf.Round(next):Mathf.Round(next*10)/10;
            float offset=7+262*Mathf.InverseLerp(min,max,value);
            Fill(x,y+44,276,4,border,2);
            Fill(x,y+44,offset,4,mint,2);
            Fill(x+137,y+42,2,8,grey);
            Fill(x+offset-7,y+39,14,14,track.Contains(e.mousePosition)?white:mint,7);
            return value;
        }

        /// <summary>Записывает ввод оператора в ручной источник и обрабатывает выбор режима, сброс и загрузку примера.</summary>
        void ManualPanel()
        {
            if(numeric==null)
            {
                numeric=new GUIStyle { font=medium,fontSize=16,alignment=TextAnchor.MiddleCenter,clipping=TextClipping.Clip };
                numeric.normal.textColor=numeric.focused.textColor=white;
                thumb=new GUIStyle { fixedWidth=14, fixedHeight=24 };
            }
            var e=Event.current;
            if(e.type==EventType.MouseDown || !observer.EditingNumber && editing!=null) EndEdit();
            if(e.type==EventType.KeyDown && editing!=null && e.keyCode is KeyCode.Return or KeyCode.KeypadEnter or KeyCode.Escape)
            {
                EndEdit();
                e.Use();
            }
            float x=edge+22, bottom=height-Bottom;
            Fill(edge,Header,Rail,height-Header,navy);
            Fill(edge,Header,1,height-Header,border);
            if(Button(x,76,134,32,"Симуляция",!line.Projection) && line.Projection)
            {
                line.SetProjection(false);
                observer.SetCloseUp(false);
            }
            if(Button(x+142,76,134,32,"Только ЧПУ",line.Projection) && !line.Projection)
            {
                line.SetProjection(true);
                observer.SetCloseUp(true);
            }
            rangeHint=null;
            invalid=false;
            var m=line.Controls.Data;
            var a=m.axes;
            // Берём пределы из описания оси и записываем результат ввода в ту же ось.
            void AxisSetting(float y,string label,Axis axis)
            {
                axis.current_position=Setting(y,label,axis.units=="mm"?"мм":"°",(float)axis.current_position,
                    (float)axis.min_position,(float)axis.max_position);
            }
            AxisSetting(145,"X   Поперёк",a.x);
            AxisSetting(215,"Y   Глубина",a.y);
            AxisSetting(285,"Z   Высота",a.z);
            AxisSetting(355,"A   Наклон",a.a);
            AxisSetting(425,"C   Поворот",a.c);
            m.spindle.speed=Setting(495,"Шпиндель","об/мин",m.spindle.speed,0,3000,true);
            m.tool_changer.current_tool=(int)Setting(565,"Инструмент","№",m.tool_changer.current_tool,1,99,true);
            Write(x,108,276,22,rangeHint??"Ползунок или ввод числа",14,invalid?gold:grey);
            observer.EditingNumber=editing!=null;
            Write(x,637,276,24,"Сигнал станка",15,grey,true);
            if(Button(x,666,134,35,"Работа",m.Running)) m.status="running";
            if(Button(x+142,666,134,35,"Стоп",!m.Running)) m.status="stopped";
            Fill(x,719,276,1,border);
            if(Button(x,738,134,40,"Сбросить")) line.Controls.Reset();
            if(Button(x+142,738,134,40,"Пример")) line.Controls.Example();

            if(Button(18,bottom-52,152,36,observer.CloseUp?"Весь участок":"Крупный план"))
                observer.SetCloseUp(!observer.CloseUp);
            if(Button(178,bottom-52,156,36,"Проекция ЧПУ"))
            {
                observer.Select(1);
                line.SetProjection(true);
            }
            Transport();
        }

        /// <summary>Показывает фактическое смещение стола от центра модели в миллиметрах по ширине и глубине.</summary>
        void TableReadout(float y)
        {
            var delta=line.TableOffset;
            var mm=Vector2Int.RoundToInt(new Vector2(delta.x,delta.z)*1000);
            if(tableReadout==null || mm!=lastOffset)
            {
                lastOffset=mm;
                tableReadout=$"Смещение стола от центра:   X  {mm.x:+0;-0;0} мм     Y  {mm.y:+0;-0;0} мм";
            }
            Write(24,y+48,490,28,tableReadout,16,white,true);
        }

        /// <summary>Выводит последний снимок, состояние связи и ошибки осей. Здесь оператор запрашивает обновление или включает проекцию.</summary>
        void Telemetry()
        {
            float x=edge+22;
            Fill(edge,Header,Rail,height-Header,navy);
            Fill(edge,Header,1,height-Header,border);
            var m=line.Source.Data;
            if(m!=null)
            {
                Write(x,86,172,33,m.machine_id,25,white,true);
                bool run=m.Running;
                Fill(x+176,90,100,26,run?green:slate,13);
                Center(x+176,90,100,26,status,13,run?mint:gold);
                Write(x,120,278,23,m.model,15,grey);
                Fill(x,161,276,1,border);
                Write(x,173,140,26,"Позиции осей",17,white,true);
                Right(x+138,173,138,26,"Диапазон",13,grey);
                var a=m.axes;
                AxisRow(x,207,0,a.x);
                AxisRow(x,250,1,a.y);
                AxisRow(x,293,2,a.z);
                AxisRow(x,336,3,a.a);
                AxisRow(x,379,4,a.c);
                bool warning=problem.Length>0;
                Color ink=warning?gold:mint;
                Fill(x,428,276,38,warning?Rgb(0x3C3126):green,6);
                Fill(x+11,438,18,18,ink,9);
                Center(x+11,438,18,18,warning?"!":"i",14,deep);
                Write(x+38,428,234,38,warning?problem:"Оси в пределах хода",14,ink,true);
                Write(x,482,150,22,"Шпиндель",14,grey);
                Write(x+158,482,118,22,"Инструмент",14,grey);
                Write(x,504,153,30,rpm,19,white,true);
                Write(x+158,504,118,30,tool,17,white,true);
                Fill(x,551,276,1,border);
                Write(x,564,275,22,"Метка станка  /  UTC",13,grey);
                Write(x,586,276,26,stamp,16,white,true);
            }
            float y=height-165;
            Fill(x,y,276,1,border);
            Write(x,y+11,162,28,period,15,grey);
            Right(x+141,y+11,135,28,counter,14,white);
            Write(x,y+40,276,24,feed.Error.Length>0?feed.Error:"karasevv.com / mt_data.json",14,feed.Error.Length>0?gold:grey);
            if(Button(x,y+75,276,34,feed.Busy?"Получение данных…":"Обновить данные   [R]")) feed.Refresh();
            if(Button(x,y+116,276,35,line.Projection?"Вернуться к циклу":"Проекция ЧПУ",line.Projection))
            {
                line.SetProjection(!line.Projection);
                observer.Select(line.Projection?1:0);
            }
        }

        /// <summary>Выводит исходную координату и пределы оси. Длину шкалы ограничивает ходом, а превышение выделяет цветом.</summary>
        void AxisRow(float x,float y,int index,Axis axis)
        {
            var ink=axis.OutOfRange?gold:mint;
            Write(x,y,22,23,axisNames[index],16,ink,true);
            Write(x+26,y,114,23,positions[index],15,white,true);
            string range=ranges[index];
            Right(x+132,y,144,23,range,range.Length>15?12:13,grey);
            Fill(x,y+29,276,4,border,2);
            Fill(x,y+29,276*axis.Normalized,4,ink,2);
        }

        /// <summary>Строит нижнюю панель: управление циклом и счётчик склада либо смещение стола и возврат из проекции.</summary>
        void Transport()
        {
            float y=height-Bottom;
            bool stopped=line.StoppedByCnc;
            Color stopColor=Rgb(0xFF8278);
            Fill(0,y,edge,Bottom,deep);
            Fill(0,y,edge,1,border);
            if(!line.Manual)
            {
                string help=observer.View==3?"WASD   Перемещение     ПКМ   Осмотр     Tab   Скрыть":"ПКМ   Поворот     Колесо   Масштаб     Tab   Скрыть";
                Fill(17,y-43,347,30,new Color(.034f,.09f,.14f,.84f),6);
                Center(17,y-43,347,30,help,13,white);
                if(crew && crew.gameObject.activeSelf &&
                    Button(372,y-43,155,30,observer.Worker?"Следующая   [6]":"Смена крупно   [6]",observer.Worker,13))
                    crew.ShowNext(observer);
            }
            if(line.Projection)
            {
                string title=stopped?"Проекция ЧПУ  /  Стоп по сигналу станка":
                    line.Manual?"Ручной режим  /  Только ЧПУ":"Проекция ЧПУ  /  Цикл приостановлен";
                Write(24,y+15,490,32,title,19,stopped?stopColor:mint,true);
                TableReadout(y);
                if(Button(edge-209,y+30,183,42,"К симуляции",true))
                {
                    line.SetProjection(false);
                    if(line.Manual) observer.SetCloseUp(false);
                    else observer.Select(0);
                }
                return;
            }
            if(Button(22,y+23,56,56,"",true)) line.Toggle();
            if(line.Paused)
            {
                for(int i=0;i<18;i++) Fill(43+i,y+39+i*.64f,1.1f,24-1.28f*i,deep);
            }
            else
            {
                Fill(41,y+40,6,22,deep,1);
                Fill(53,y+40,6,22,deep,1);
            }
            if(Button(89,y+23,148,30,"С начала",false,14)) line.ResetCycle();
            for(int i=0;i<3;i++)
                if(Button(89+i*51,y+58,46,23,speedLabels[i],line.Speed==speeds[i],13)) line.SetSpeed(speeds[i]);
            float x=266, space=edge-x-167;
            string cycle=stopped ? (line.Paused?"СТОП ЧПУ  /  ПАУЗА":"СТОП ПО СИГНАЛУ ЧПУ") :
                line.Paused?"ПАУЗА":line.Manual?"ЦИКЛ  /  РУЧНЫЕ ПАРАМЕТРЫ":"УЧЕБНЫЙ ЦИКЛ";
            Write(x,y+13,space-103,26,cycle,12,stopped?stopColor:grey,true);
            Right(x+space-103,y+13,103,26,clock,14,white);
            for(int i=0;i<Line.Stages.Length;i++)
            {
                float w=(space+4)/Line.Stages.Length;
                float p=x+i*w;
                Fill(p,y+47,w-4,5,border,2);
                Fill(p,y+47,(w-4)*(i<line.Stage?1:i==line.Stage?line.Progress:0),5,mint,2);
                Write(p,y+58,w,23,Line.Stages[i],w<86?12:14,i==line.Stage?mint:grey,i==line.Stage);
            }
            Fill(edge-142,y+19,1,64,border);
            Write(edge-117,y+14,108,24,"НА СКЛАДЕ",12,grey,true);
            Write(edge-117,y+39,109,42,stock,30,white,true);
        }
    }
}
