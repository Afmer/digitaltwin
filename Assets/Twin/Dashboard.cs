using System;
using System.Collections.Generic;
using System.Globalization;
using UnityEngine;
using static Workshop.Observer;

namespace Workshop
{
    // The operator display is drawn in logical desktop pixels, independently of simulation time.
    public sealed class Dashboard : MonoBehaviour
    {
        public Observer observer;
        public Font regular, medium;
        Line line => observer.line;
        CncFeed feed => line.feed;
        readonly List<GUIContent> labels = new(80);
        readonly Dictionary<(int, bool, TextAnchor, Color), GUIStyle> styles = new();
        int nextLabel;
        float width, height, edge;
        readonly Color navy = Rgb(0x101D2B), deep = Rgb(0x0B1622), slate = Rgb(0x1C3043),
            border = Rgb(0x2A4053), white = Rgb(0xF0F6FC), grey = Rgb(0xBDCDDB),
            mint = Rgb(0x3DE2C1), gold = Rgb(0xFFBB55), green = Rgb(0x193F41);
        readonly string[] views = { "Обзор", "Станок", "Транспорт", "Обход" };
        readonly int[] speeds = { 1, 2, 4 };
        readonly string[] speedLabels = { "1×", "2×", "4×" };
        readonly string[] axisNames = { "X", "Y", "Z", "A", "C" };
        readonly string[] positions = new string[5], ranges = new string[5];
        Machine displayed;
        string problem, status, rpm, tool, stamp, counter, period, clock, stock;
        int attempts = -1, successes = -1, tenth = -1, count = -1;
        float interval = -1;
        static Color Rgb(int rgb) => new Color32((byte)(rgb>>16),(byte)(rgb>>8),(byte)rgb,255);
        static string Number(double n) => n.ToString("0.##",CultureInfo.InvariantCulture);

        void Awake() => useGUILayout = false;

        // A successful poll replaces the entire snapshot. Format it once, not for every IMGUI event.
        void RefreshText()
        {
            var m = feed.Data;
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

        static void Fill(float x,float y,float w,float h,Color c,float radius=0)
        {
            if (Event.current.type == EventType.Repaint && w>0)
                GUI.DrawTexture(new Rect(x,y,w,h),Texture2D.whiteTexture,ScaleMode.StretchToFill,true,0,c,0,radius);
        }

        void Write(float x,float y,float w,float h,string s,int size,Color c,bool bold=false,TextAnchor anchor=TextAnchor.MiddleLeft)
        {
            if(Event.current.type != EventType.Repaint) return;
            // Reuse a slot per visible label, not a new entry for every clock or counter value.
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
        void Center(float x,float y,float w,float h,string s,int size,Color c)
            => Write(x,y,w,h,s,size,c,true,TextAnchor.MiddleCenter);
        void Right(float x,float y,float w,float h,string s,int size,Color c)
            => Write(x,y,w,h,s,size,c,true,TextAnchor.MiddleRight);
        bool Button(float x,float y,float w,float h,string s,bool active=false,int size=15)
        {
            var r=new Rect(x,y,w,h);
            bool hover=r.Contains(Event.current.mousePosition);
            Fill(x,y,w,h,active?mint:hover?border:slate,6);
            Center(x,y,w,h,s,size,active?deep:white);
            return GUI.Button(r,GUIContent.none,GUIStyle.none);
        }

        void OnGUI()
        {
            if(observer.Clean || observer.Scale<=0 || Event.current.type==EventType.Layout) return;
            RefreshText();
            nextLabel=0;
            float scale=observer.Scale;
            width=Screen.width/scale;
            height=Screen.height/scale;
            edge=width-Rail;
            var matrix=GUI.matrix;
            GUI.matrix=Matrix4x4.Scale(new Vector3(scale,scale,1));
            TopBar();
            Telemetry();
            Transport();
            GUI.matrix=matrix;
        }

        void TopBar()
        {
            Fill(0,0,width,Header,deep);
            Fill(0,Header-1,width,1,border);
            // Three ascending machine ribs form the workshop mark.
            for(int i=0;i<3;i++) Fill(23+10*i,29-5*i,7,17+5*i,mint,2);
            Write(65,7,306,30,"Участок 01",22,white,true);
            Write(66,34,308,22,"МЕХАНИЧЕСКАЯ ОБРАБОТКА",12,grey,true);
            float x=edge-417;
            for(int i=0;i<views.Length;i++)
            {
                float w=i==2?115:88;
                if(Button(x,15,w,37,views[i],observer.View==i)) observer.Select(i);
                x+=w+6;
            }
            Fill(edge,0,1,Header,border);
            Write(edge+22,10,265,23,"ИСТОЧНИК ДАННЫХ",12,grey,true);
            var live = feed.Online;
            string source = live ? "Сервер" : feed.Busy && feed.Attempts==1 ? "Запрос…" :
                feed.HasLiveData ? "Кэш" : feed.Data!=null ? "Снимок" : "Нет данных";
            Fill(edge+22,41,9,9,live?mint:gold,5);
            Write(edge+39,30,125,30,source,17,live?mint:gold,true);
            Right(edge+145,30,153,30,feed.LastPoll,16,white);
        }

        void Telemetry()
        {
            float x=edge+22;
            Fill(edge,Header,Rail,height-Header,navy);
            Fill(edge,Header,1,height-Header,border);
            var m=feed.Data;
            if(m!=null)
            {
                Write(x,86,172,33,m.machine_id,25,white,true);
                bool run=string.Equals(m.status,"running",StringComparison.OrdinalIgnoreCase);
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

        void Transport()
        {
            float y=height-Bottom;
            Fill(0,y,edge,Bottom,deep);
            Fill(0,y,edge,1,border);
            string help=observer.View==3?"WASD   Перемещение     ПКМ   Осмотр     Tab   Скрыть":"ПКМ   Поворот     Колесо   Масштаб     Tab   Скрыть";
            Fill(17,y-43,347,30,new Color(.034f,.09f,.14f,.84f),6);
            Center(17,y-43,347,30,help,13,white);
            if(line.Projection)
            {
                Write(24,y+12,480,34,"Проекция ЧПУ",21,mint,true);
                Write(24,y+46,edge-264,36,"Координаты из JSON. Ход ограничен габаритами модели. Цикл приостановлен.",15,grey);
                if(Button(edge-209,y+30,183,42,"К симуляции",true))
                {
                    line.SetProjection(false);
                    observer.Select(0);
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
            Write(x,y+13,space-84,26,line.Paused?"ПАУЗА":"УЧЕБНЫЙ ЦИКЛ",12,grey,true);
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
