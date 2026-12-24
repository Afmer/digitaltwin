namespace Workshop
{
    /// <summary>Хранит параметры ручного пульта отдельно от серверного снимка и передаёт их в общий расчёт ЧПУ.</summary>
    public sealed class ManualCnc : ICncSource
    {
        /// <summary>При создании источника устанавливает те же значения, что и кнопка «Сбросить».</summary>
        public ManualCnc() => Reset();

        public Machine Data { get; } = new()
        {
            axes = new Axes
            {
                x = Travel(0, 1111, "mm"), y = Travel(0, 700, "mm"), z = Travel(0, 700, "mm"),
                a = Travel(-25, 25, "degrees"), c = Travel(-180, 180, "degrees")
            },
            spindle = new Spindle { units = "rpm" },
            tool_changer = new ToolChanger { position = "ready" }
        };

        /// <summary>Возвращает стол в центр, убирает наклон и поворот, останавливает шпиндель и выбирает T05.</summary>
        public void Reset()
        {
            var a = Data.axes;
            a.x.current_position = 555.5;
            a.y.current_position = 350;
            a.z.current_position = 500;
            a.a.current_position = a.c.current_position = 0;
            Data.spindle.speed = 0;
            Data.tool_changer.current_tool = 5;
            Data.status = "running";
        }

        /// <summary>Задаёт пример для демонстрации: смещённый стол, наклон 15°, поворот 60°, 45 об/мин и инструмент T07.</summary>
        public void Example()
        {
            var a = Data.axes;
            a.x.current_position = 960;
            a.y.current_position = 120;
            a.z.current_position = 630;
            a.a.current_position = 15;
            a.c.current_position = 60;
            Data.spindle.speed = 45;
            Data.tool_changer.current_tool = 7;
            Data.status = "running";
        }

        /// <summary>Создаёт ось с пределами хода и единицей измерения для поля ввода и ползунка.</summary>
        static Axis Travel(double min, double max, string unit) =>
            new() { min_position = min, max_position = max, units = unit };
    }
}
