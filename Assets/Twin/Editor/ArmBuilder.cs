using UnityEngine;
using static Workshop.Kit;

namespace Workshop
{
    /// <summary>Строит иерархию манипулятора так, чтобы поворот одного шарнира перемещал все последующие звенья.</summary>
    public static class ArmBuilder
    {
        /// <summary>Создаёт манипулятор и возвращает компонент управления со ссылками на шарниры и губки.</summary>
        /// <param name="parent">Общая группа манипуляторов в сцене.</param>
        /// <param name="side">Отрицательное значение размещает загрузчик слева, положительное — разгрузчик справа.</param>
        public static RobotArm Build(Transform parent, int side)
        {
            var root = Group(parent, side < 0 ? "Left robot" : "Right robot", new Vector3(side * 2.28f, 0, -.92f));
            var arm = root.gameObject.AddComponent<RobotArm>();
            arm.turret = Group(root, "A1 • Turntable", Vector3.zero);
            arm.shoulder = Group(arm.turret, "A2 • Shoulder", Vector3.up * 1.2f);
            arm.elbow = Group(arm.shoulder, "A3 • Elbow", Vector3.up * 1.74f);
            arm.wrist = Group(arm.elbow, "Wrist pitch", Vector3.up * 1.56f);
            arm.tool = Group(arm.wrist, "Tool centre", Vector3.down * .62f);

            Pedestal(root, arm.turret);
            UpperArm(arm.shoulder);
            Forearm(arm.elbow);
            Gripper(arm.wrist, arm.tool);
            arm.leftJaw = Jaw(arm.tool, -1);
            arm.rightJaw = Jaw(arm.tool, 1);
            arm.Pose(new Vector3(side * 3.82f, .84f, 0), 0);
            return arm;
        }

        /// <summary>Поворачивает цилиндр вдоль локальной оси X для построения поперечных осей и крышек шарнира.</summary>
        static void Axle(Transform parent, string name, Vector3 p, float diameter, float width, string material)
        {
            CylinderByDiameter(parent, name, p, diameter, width, material).localRotation = Quaternion.Euler(0, 0, 90);
        }

        /// <summary>Создаёт корпус шарнира, с обеих сторон ставит крышки редуктора и распределяет крепёж по окружности.</summary>
        static void Joint(Transform pivot, float diameter, float width, int boltCount)
        {
            Axle(pivot, "Casting", Vector3.zero, diameter, width, "Orange");
            for (int s = -1; s <= 1; s += 2)
            {
                var cap = Group(pivot, "Reducer", Vector3.right * (s * width * .5f));
                if (s < 0) cap.localRotation = Quaternion.Euler(0, 180, 0);
                float r = diameter * .5f;
                Axle(cap, "Seal", Vector3.right * .04f * r, 1.64f * r, .11f * r, "Coal");
                Axle(cap, "Housing", Vector3.right * .13f * r, 1.44f * r, .08f * r, "Iron");
                Axle(cap, "Hub", Vector3.right * .19f * r, 1.01f * r, .09f * r, "Coal");
                Axle(cap, "Boss", Vector3.right * .25f * r, .55f * r, .042f * r, "Steel");
                Axle(cap, "Dust cover", Vector3.right * .28f * r, .41f * r, .034f * r, "Coal");
                for (int i = 0; i < boltCount; i++)
                {
                    float angle = (i + .5f) * 2 * Mathf.PI / boltCount;
                    var p = new Vector3(.184f, .61f * Mathf.Cos(angle), .61f * Mathf.Sin(angle)) * r;
                    Axle(cap, "Bolt", p, .114f * r, .047f * r, "Steel");
                }
            }
        }

        /// <summary>Крепит фундамент к неподвижному основанию, а опоры плеча — к поворотной платформе.</summary>
        static void Pedestal(Transform root, Transform turret)
        {
            CylinderByDiameter(root, "Foundation", Vector3.up * .05f, 1.04f, .1f, "Coal");
            CylinderByDiameter(root, "Mounting flange", Vector3.up * .12f, 1f, .055f, "Iron");
            for (int i = 0; i < 8; i++)
            {
                var p = Quaternion.Euler(0, i * 45f, 0) * new Vector3(0, .166f, .446f);
                CylinderByDiameter(root, "Anchor", p, .056f, .04f, "Steel");
            }
            CylinderByDiameter(root, "Plinth", Vector3.up * .247f, .79f, .21f, "Orange");
            CylinderByDiameter(root, "Index band", Vector3.up * .326f, .796f, .051f, "White");
            CylinderByDiameter(root, "Ring gear", Vector3.up * .403f, .756f, .102f, "Coal");
            CylinderByDiameter(root, "Bearing race", Vector3.up * .413f, .766f, .021f, "Steel");
            CylinderByDiameter(turret, "Turntable", Vector3.up * .511f, .838f, .115f, "Orange");
            Box(turret, "Saddle", new(0, .713f, 0), new(.694f, .365f, .506f), "Orange", .075f);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(turret, "Trunnion", new(s * .282f, .978f, 0), new(.16f, .484f, .47f), "Orange", .066f);
                Box(turret, "Status bezel", new(0, .72f, s * .25f), new(.29f, .08f, .026f), "Coal", .012f);
                Box(turret, "Ready", new(0, .72f, s * .265f), new(.203f, .03f, .008f), "Mint", .003f);
            }
        }

        /// <summary>Собирает первое звено от плечевого шарнира до локтя вместе с корпусом привода.</summary>
        static void UpperArm(Transform upper)
        {
            Joint(upper, .622f, .73f, 8);
            Box(upper, "Lift casting", new(0, .792f, 0), new(.39f, 1.195f, .455f), "Orange", .085f);
            Box(upper, "Heel", new(0, .371f, 0), new(.4f, .337f, .5f), "Orange", .08f);
            Box(upper, "Safety band", new(0, .585f, 0), new(.395f, .106f, .459f), "White", .046f);
            Box(upper, "Joint seam", new(0, .664f, 0), new(.392f, .026f, .457f), "Coal", .012f);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(upper, "Elbow fork", new(s * .191f, 1.483f, 0), new(.109f, .557f, .392f), "Orange", .047f);
                Box(upper, "Access cover", new(s * .197f, .937f, 0), new(.023f, .413f, .225f), "Coal", .01f);
                for (int i = -1; i <= 1; i++)
                    Box(upper, "Index stripe", new(s * .21f, .937f + i * .087f, 0),
                        new(.007f, .045f, .147f), i == 1 ? "Yellow" : "White", .003f)
                        .localRotation = Quaternion.Euler(23, 0, 0);
            }

            // Наружный двигатель и приводной вал на тыльной стороне корпуса плеча.
            Box(upper, "Drive cradle", new(0, .766f, -.232f), new(.236f, .599f, .15f), "Orange", .055f);
            CylinderByDiameter(upper, "Motor", new(0, .736f, -.303f), .205f, .55f, "Coal");
            CylinderByDiameter(upper, "End bell", new(0, .476f, -.303f), .22f, .092f, "Iron");
            CylinderByDiameter(upper, "Gland", new(0, 1.013f, -.303f), .214f, .075f, "Iron");
            CylinderByDiameter(upper, "Drive shaft", new(0, 1.222f, -.303f), .102f, .346f, "Steel");
            Box(upper, "Transmission", new(0, 1.426f, -.217f), new(.258f, .206f, .316f), "Orange", .058f);
        }

        /// <summary>Собирает предплечье между локтем и запястьем, включая привод и кабельный жгут.</summary>
        static void Forearm(Transform forearm)
        {
            Joint(forearm, .518f, .508f, 6);
            Box(forearm, "Reach casting", new(0, .568f, 0), new(.264f, .867f, .331f), "Orange", .068f);
            Box(forearm, "Cable bed", new(0, .554f, -.161f), new(.178f, .619f, .069f), "Iron", .031f);
            CylinderByDiameter(forearm, "Roll motor", Vector3.up * .962f, .315f, .26f, "Orange");
            CylinderByDiameter(forearm, "Brake", Vector3.up * 1.116f, .296f, .072f, "Coal");
            CylinderByDiameter(forearm, "Coupling", Vector3.up * 1.158f, .274f, .038f, "Steel");
            CylinderByDiameter(forearm, "Wrist sleeve", Vector3.up * 1.284f, .264f, .223f, "White");
            CylinderByDiameter(forearm, "Wrist seam", Vector3.up * 1.356f, .268f, .021f, "Coal");
            Box(forearm, "Wrist fork", new(0, 1.461f, 0), new(.283f, .218f, .247f), "Orange", .047f);

            // Петлю кабельного жгута прокладываем снаружи сгиба, чтобы она не задевала вилку локтевого шарнира.
            var cable = Group(forearm, "Service loom", Vector3.zero);
            Vector3[] path =
            {
                new(0, .057f, -.206f), new(0, .113f, -.325f), new(0, .223f, -.381f),
                new(0, .369f, -.38f), new(0, .637f, -.292f), new(0, .904f, -.235f),
                new(0, 1.029f, -.211f), new(0, 1.116f, -.127f)
            };
            for (int i = 1; i < path.Length; i++)
            {
                Vector3 delta = path[i] - path[i - 1];
                bool end = i == 1 || i == path.Length - 1;
                CylinderByDiameter(cable, end ? "Ferrule" : "Hose", (path[i] + path[i - 1]) * .5f,
                    end ? .084f : .062f, delta.magnitude + .022f, end ? "Iron" : "Coal")
                    .localRotation = Quaternion.FromToRotation(Vector3.up, delta);
            }
            Box(cable, "Clamp", new(0, .904f, -.206f), new(.112f, .055f, .135f), "Orange", .019f);
        }

        /// <summary>Размещает шарнир на запястье, а механизм захвата и направляющую губок — на держателе инструмента.</summary>
        static void Gripper(Transform wrist, Transform tool)
        {
            Joint(wrist, .343f, .302f, 4);
            CylinderByDiameter(wrist, "Pitch knuckle", Vector3.down * .15f, .225f, .099f, "Orange");
            CylinderByDiameter(wrist, "Rotary union", Vector3.down * .209f, .247f, .059f, "Coal");
            CylinderByDiameter(tool, "Tool flange", Vector3.up * .369f, .267f, .039f, "Steel");
            CylinderByDiameter(tool, "Quick release", Vector3.up * .343f, .234f, .03f, "Teal");
            float span = 2 * (Line.BlankRadius + .16f);
            Box(tool, "Pneumatic slide", new(0, .269f, 0), new(span, .136f, .231f), "White", .034f);
            Box(tool, "Valve block", new(0, .283f, 0), new(.312f, .16f, .248f), "Coal", .024f);
            Box(tool, "Linear guide", new(0, .197f, 0), new(span-.02f, .038f, .158f), "Iron", .009f);
            for (int s = -1; s <= 1; s += 2)
            {
                Box(tool, "End stop", new(s * (span/2-.01f), .27f, 0), new(.051f, .136f, .23f), "Coal", .013f);
                Box(tool, "Sensor", new(0, .277f, s * .125f), new(.131f, .025f, .008f), "Mint", .003f);
            }
        }

        /// <summary>Создаёт левую или правую губку и возвращает её подвижную группу для управления раскрытием захвата.</summary>
        static Transform Jaw(Transform tool, int s)
        {
            var jaw = Group(tool, s < 0 ? "Left finger" : "Right finger", Vector3.zero);
            if (s < 0) jaw.localRotation = Quaternion.Euler(0, 180, 0);
            Box(jaw, "Carriage", new(.008f, .156f, 0), new(.144f, .054f, .171f), "Steel", .01f);
            Box(jaw, "Finger", new(.052f, .045f, 0), new(.052f, .208f, .133f), "Iron", .012f);
            Box(jaw, "Contact pad", new(.015f, 0, 0), new(.03f, .134f, .148f), "Coal", .007f);
            Box(jaw, "Guard", new(.08f, .083f, 0), new(.012f, .074f, .123f), "Yellow", .005f);
            Axle(jaw, "Pad screw", new(.08f, -.011f, 0), .039f, .011f, "Steel");
            return jaw;
        }
    }
}
