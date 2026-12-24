using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Workshop
{
    /// <summary>Объединяет показания одного станка в снимок, который используют расчёт ЧПУ и пульт оператора.</summary>
    [Serializable]
    public sealed class Machine
    {
        public string machine_id, model;
        public Axes axes;
        public Spindle spindle;
        public ToolChanger tool_changer;
        public WorkpieceZero workpiece_zero;
        public string timestamp, status;
        /// <summary>Определяет зелёный сигнал по статусу станка независимо от скорости шпинделя.</summary>
        public bool Running => string.Equals(status, "running", StringComparison.OrdinalIgnoreCase);
    }

    /// <summary>Группирует три линейные оси X, Y, Z и две угловые оси стола: наклон A и поворот C.</summary>
    [Serializable]
    public sealed class Axes
    {
        public Axis x, y, z, a, c;
    }

    /// <summary>Хранит исходную координату, пределы и единицы одной оси. Для движения вычисляет ограниченные значения.</summary>
    [Serializable]
    public sealed class Axis
    {
        // Используем double, поскольку float не может точно представить заданный предел оси A.
        public double min_position, max_position, current_position;
        public string units;

        /// <summary>Показывает, выходит ли исходная координата за допустимые пределы станка.</summary>
        public bool OutOfRange => current_position < min_position || current_position > max_position;

        /// <summary>Переводит координату в долю хода от 0 до 1, сохраняя исходное число для диагностики.</summary>
        public float Normalized => max_position <= min_position ? 0f :
            (float)Math.Clamp((current_position - min_position) / (max_position - min_position), 0d, 1d);

        /// <summary>Ограничивает угловую координату пределами оси и отбрасывает полные обороты, сохраняя знак.</summary>
        public float Angle => (float)(Math.Clamp(current_position, min_position, max_position) % 360);
    }

    /// <summary>Описывает положение и скорость шпинделя. Для приращения угла модель использует обороты в минуту.</summary>
    [Serializable]
    public sealed class Spindle
    {
        public float position, speed;
        public string units;
    }

    /// <summary>Хранит номер установленного инструмента и состояние механизма смены для отображения на пульте.</summary>
    [Serializable]
    public sealed class ToolChanger
    {
        public int current_tool;
        public string position;
    }

    /// <summary>Сохраняет координаты нулевой точки детали из JSON. Учебная траектория задаётся в координатах сцены.</summary>
    [Serializable]
    public sealed class WorkpieceZero
    {
        public float x, y, z;
    }

    /// <summary>Проверяет структуру и значения входного JSON перед передачей снимка в модель.</summary>
    internal static class MachineJson
    {
        /// <summary>Разбирает обязательные поля станка. При ошибке возвращает false и оставляет machine равным null.</summary>
        public static bool TryParse(string json, out Machine machine)
        {
            machine = null;
            if (string.IsNullOrWhiteSpace(json)) return false;

            try
            {
                using var document = JsonDocument.Parse(json);
                var cnc = document.RootElement.GetProperty("cnc_machine");
                var axes = cnc.GetProperty("axes");
                var spindle = cnc.GetProperty("spindle");
                var changer = cnc.GetProperty("tool_changer");
                var zero = cnc.GetProperty("workpiece_zero");
                var timestamp = cnc.GetProperty("timestamp");
                if (!timestamp.TryGetDateTimeOffset(out _)) return false;

                machine = new Machine
                {
                    machine_id = Text(cnc, "machine_id"),
                    model = Text(cnc, "model"),
                    axes = new Axes
                    {
                        x = ReadAxis(axes, "x"),
                        y = ReadAxis(axes, "y"),
                        z = ReadAxis(axes, "z"),
                        a = ReadAxis(axes, "a"),
                        c = ReadAxis(axes, "c")
                    },
                    spindle = new Spindle
                    {
                        position = Number(spindle, "position"),
                        speed = Number(spindle, "speed"),
                        units = Text(spindle, "units")
                    },
                    tool_changer = new ToolChanger
                    {
                        current_tool = changer.GetProperty("current_tool").GetInt32(),
                        position = Text(changer, "position")
                    },
                    workpiece_zero = new WorkpieceZero
                    {
                        x = Number(zero, "x"),
                        y = Number(zero, "y"),
                        z = Number(zero, "z")
                    },
                    timestamp = timestamp.GetString(),
                    status = Text(cnc, "status")
                };
                return true;
            }
            catch (Exception e) when (e is JsonException or KeyNotFoundException or
                                      InvalidOperationException or FormatException or ArgumentException)
            {
                return false;
            }
        }

        /// <summary>Проверяет порядок пределов и единицы оси. Выход текущего значения за пределы сохраняет для индикации.</summary>
        private static Axis ReadAxis(JsonElement axes, string name)
        {
            var element = axes.GetProperty(name);
            var axis = new Axis
            {
                min_position = Coordinate(element, "min_position"),
                max_position = Coordinate(element, "max_position"),
                current_position = Coordinate(element, "current_position"),
                units = Text(element, "units")
            };
            string expected = name == "a" || name == "c" ? "degrees" : "mm";
            if (axis.max_position <= axis.min_position || axis.units != expected) throw new JsonException();
            return axis;
        }

        /// <summary>Читает координату с двойной точностью и отклоняет числа, выходящие за диапазон float в Unity.</summary>
        private static double Coordinate(JsonElement element, string name)
        {
            double value = element.GetProperty(name).GetDouble();
            if (double.IsNaN(value) || Math.Abs(value) > float.MaxValue) throw new JsonException();
            return value;
        }

        /// <summary>Читает конечное число для параметров шпинделя или нулевой точки детали.</summary>
        private static float Number(JsonElement element, string name)
        {
            float value = element.GetProperty(name).GetSingle();
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new JsonException();
            return value;
        }

        /// <summary>Извлекает обязательную строку и отклоняет пустые значения и строки из одних пробелов.</summary>
        private static string Text(JsonElement element, string name)
        {
            string value = element.GetProperty(name).GetString();
            if (string.IsNullOrWhiteSpace(value)) throw new JsonException();
            return value;
        }
    }
}
