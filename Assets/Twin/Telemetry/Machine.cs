using System;
using System.Collections.Generic;
using System.Text.Json;

namespace Workshop
{
    [Serializable]
    public sealed class Machine
    {
        public string machine_id, model;
        public Axes axes;
        public Spindle spindle;
        public ToolChanger tool_changer;
        public WorkpieceZero workpiece_zero;
        public string timestamp, status;
        public bool Running => string.Equals(status, "running", StringComparison.OrdinalIgnoreCase);
    }

    [Serializable]
    public sealed class Axes
    {
        public Axis x, y, z, a, c;
    }

    [Serializable]
    public sealed class Axis
    {
        // Используем double, поскольку float не может точно представить заданный предел оси A.
        public double min_position, max_position, current_position;
        public string units;

        public bool OutOfRange => current_position < min_position || current_position > max_position;

        public float Normalized => max_position <= min_position ? 0f :
            (float)Math.Clamp((current_position - min_position) / (max_position - min_position), 0d, 1d);
        public float Angle => (float)(Math.Clamp(current_position, min_position, max_position) % 360);
    }

    [Serializable]
    public sealed class Spindle
    {
        public float position, speed;
        public string units;
    }

    [Serializable]
    public sealed class ToolChanger
    {
        public int current_tool;
        public string position;
    }

    [Serializable]
    public sealed class WorkpieceZero
    {
        public float x, y, z;
    }

    internal static class MachineJson
    {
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

        private static double Coordinate(JsonElement element, string name)
        {
            double value = element.GetProperty(name).GetDouble();
            if (double.IsNaN(value) || Math.Abs(value) > float.MaxValue) throw new JsonException();
            return value;
        }

        private static float Number(JsonElement element, string name)
        {
            float value = element.GetProperty(name).GetSingle();
            if (float.IsNaN(value) || float.IsInfinity(value)) throw new JsonException();
            return value;
        }

        private static string Text(JsonElement element, string name)
        {
            string value = element.GetProperty(name).GetString();
            if (string.IsNullOrWhiteSpace(value)) throw new JsonException();
            return value;
        }
    }
}
