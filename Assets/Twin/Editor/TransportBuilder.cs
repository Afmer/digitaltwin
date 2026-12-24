using UnityEngine;
using static Workshop.Kit;

namespace Workshop
{
    /// <summary>Создаёт транспорт участка: автоматическую тележку AGV и два рольганга с вращающимися роликами.</summary>
    public static class TransportBuilder
    {
        /// <summary>Собирает корпус, колёса и грузовую площадку AGV. Возвращает корневой объект для перемещения всей тележки.</summary>
        public static Transform Cart(Transform parent, Line line)
        {
            var cart = Group(parent, "AGV", Vector3.zero);
            cart.position = Vector3.zero;

            Box(cart, "Underframe", new Vector3(0, .185f, 0), new Vector3(1.34f, .19f, .86f), "Iron", .045f);
            Box(cart, "Impact belt", new Vector3(0, .315f, 0), new Vector3(1.45f, .14f, 1.2f), "Coal", .05f);
            Box(cart, "Body", new Vector3(0, .505f, 0), new Vector3(1.414f, .28f, 1.174f), "Yellow", .055f);
            Box(cart, "Shadow line", new Vector3(0, .644f, 0), new Vector3(1.37f, .035f, 1.13f), "Coal", .014f);
            Box(cart, "Transfer deck", new Vector3(0, .701f, 0), new Vector3(1.4f, .095f, 1.18f), "Iron", .027f);

            for (int s = -1; s <= 1; s += 2)
            {
                var flank = Group(cart, "Service side", Vector3.zero);
                if (s > 0) flank.localRotation = Quaternion.Euler(0, 180, 0);
                Box(flank, "Stripe", new Vector3(0, .426f, -.588f), new Vector3(1.28f, .028f, .008f), "Coal", .003f);
                if (s < 0) Label(flank, "AGV-01", new Vector3(-.25f, .527f, -.591f), .091f, "20262B");
                for (int i = 0; i < 6; i++)
                    Box(flank, "Vent", new Vector3(.195f + i * .048f, .525f, -.589f),
                        new Vector3(.019f, .092f, .01f), "Iron", .004f).localRotation = Quaternion.Euler(0, 0, -22);

                for (int t = -1; t <= 1; t += 2)
                {
                    Wheel(flank, t * .46f);
                    Box(cart, "Lamp bezel", new Vector3(s * .708f, .504f, t * .398f),
                        new Vector3(.026f, .104f, .204f), "Coal", .012f);
                    Box(cart, "Headlight", new Vector3(s * .722f, .504f, t * .398f),
                        new Vector3(.006f, .042f, .146f), "Mint", .003f);
                }

                Box(cart, "Scanner housing", new Vector3(s * .712f, .484f, 0), new Vector3(.022f, .146f, .276f), "Coal", .01f);
                Box(cart, "Scanner glass", new Vector3(s * .724f, .484f, 0), new Vector3(.002f, .057f, .216f), "Blue", .001f);
                Box(cart, "Status", new Vector3(s * .724f, .54f, 0), new Vector3(.002f, .009f, .12f), "Mint", .001f);
                Box(cart, "Deck cheek", new Vector3(s * .589f, .772f, 0), new Vector3(.191f, .068f, 1.142f), "Yellow", .016f);
                Box(cart, "Wear strip", new Vector3(s * .589f, .808f, 0), new Vector3(.092f, .008f, 1.08f), "Steel", .004f);
            }

            for (int i = -6; i <= 6; i++)
                CylinderByDiameter(cart, "Transfer roller", new Vector3(0, .8f, i * .09f), .08f, .984f, "Steel")
                    .localRotation = Quaternion.Euler(0, 0, -90);
            line.pusher = Pusher(cart);
            return cart;
        }

        /// <summary>Строит рольганг и группирует ролики отдельно от рамы, чтобы линия могла вращать их при подаче детали.</summary>
        /// <param name="parent">Группа транспортного оборудования.</param>
        /// <param name="side">Отрицательное значение выбирает входной рольганг, положительное — выходной.</param>
        public static Transform Conveyor(Transform parent, int side)
        {
            float start = side < 0 ? -.42f : -2.45f;
            // При старте на входе лежат рабочая заготовка и две следующие за ней.
            float end = side < 0 ? 3*Line.FeedPitch + Line.BlankRadius + .065f : .42f;
            float length = end - start;
            var frame = Group(parent, side < 0 ? "Left conveyor" : "Right conveyor",
                new Vector3(side * 3.82f, 0, (start + end) * .5f));
            var rollers = Group(frame, "Rollers", Vector3.zero);
            int count = Mathf.RoundToInt(length / .13f);
            float pitch = length / count;
            for (int i = 0; i < count; i++)
            {
                float z = (i + .5f) * pitch - length * .5f;
                var roller = CylinderByDiameter(rollers, $"Roller {i:00}", new Vector3(0, .786f, z), .108f, .906f, "Steel");
                roller.localRotation = Quaternion.Euler(0, 0, -90);
                // Компенсируем масштаб цилиндра, чтобы размеры меток задавались в метрах.
                var marks = Group(roller, "Index marks", Vector3.zero);
                Vector3 scale = roller.localScale;
                marks.localScale = new Vector3(1f / scale.x, 1f / scale.y, 1f / scale.z);
                for (int s = -1; s <= 1; s += 2)
                {
                    Box(marks, "Rotation stripe", new Vector3(-.052f, s * .421f, 0),
                        new Vector3(.004f, .052f, .017f), "Coal", .001f);
                    Box(marks, "End index", new Vector3(-.029f, s * .454f, 0),
                        new Vector3(.043f, .002f, .012f), "Teal", .001f);
                }
            }

            for (int s = -1; s <= 1; s += 2)
            {
                float x = s * .495f;
                Box(frame, "Bearing rail", new Vector3(x, .737f, 0), new Vector3(.068f, .154f, length - .18f), "White", .012f);
                Box(frame, "Trim", new Vector3(x, .694f, 0), new Vector3(.07f, .032f, length - .18f), "Teal", .004f);
                Box(frame, "Sill", new Vector3(x, .633f, 0), new Vector3(.068f, .056f, length), "Iron", .008f);
                Box(frame, "Stringer", new Vector3(s * .432f, .228f, 0),
                    new Vector3(.046f, .068f, length - .46f), "Iron", .007f);
                for (int t = -1; t <= 1; t += 2)
                {
                    float z = t * (length * .5f - .045f);
                    Box(frame, "End shoe", new Vector3(x, .741f, z), new Vector3(.07f, .156f, .09f), "Coal", .009f);
                    Box(frame, "Ready", new Vector3(x, .821f, z), new Vector3(.036f, .008f, .055f), "Mint", .004f);
                }
            }

            int stations = side < 0 ? 4 : 3;
            for (int i = 0; i < stations; i++)
            {
                float z = Mathf.Lerp(.23f - length * .5f, length * .5f - .23f, (float)i / (stations - 1));
                Box(frame, "Crossbeam", new Vector3(0, .6f, z), new Vector3(1.016f, .09f, .104f), "Iron", .01f);
                for (int s = -1; s <= 1; s += 2)
                {
                    float x = s * .432f;
                    Box(frame, "Post", new Vector3(x, .332f, z), new Vector3(.094f, .488f, .104f), "White", .009f);
                    Box(frame, "Socket", new Vector3(x, .112f, z), new Vector3(.112f, .086f, .12f), "Iron", .009f);
                    Cyl(frame, "Leveller", new Vector3(x, .054f, z), .052f, .064f, "Steel");
                    Cyl(frame, "Foot", new Vector3(x, .015f, z), .146f, .03f, "Coal");
                }
            }

            var drive = Group(frame, "Drive", new Vector3(side * .32f, .493f, side < 0 ? -.32f : -.67f));
            Box(drive, "Gearbox", Vector3.zero, new Vector3(.242f, .23f, .226f), "Iron");
            Cyl(drive, "Motor", new Vector3(0, 0, .264f), .19f, .31f, "Teal")
                .localRotation = Quaternion.Euler(90, 0, 0);
            for (int i = 0; i < 6; i++)
                Cyl(drive, "Cooling fin", new Vector3(0, 0, .15f + i * .042f), .208f, .014f, "Iron")
                    .localRotation = Quaternion.Euler(90, 0, 0);
            Box(drive, "Belt guard", new Vector3(side * .159f, .046f, 0), new Vector3(.091f, .294f, .226f), "Orange");
            return frame;
        }

        /// <summary>Собирает боковые направляющие AGV и подвижную траверсу с упором на уровне обода фланца.</summary>
        static Transform Pusher(Transform cart)
        {
            var slide = Group(cart, "Толкатель", Vector3.zero);
            for (int s = -1; s <= 1; s += 2)
            {
                float z = s * .61f;
                Box(cart, "Направляющая", new(0,.72f,z), new(1.42f,.11f,.07f), "Iron", .009f);
                Box(cart, "Рельс", new(0,.783f,z), new(1.4f,.016f,.042f), "Steel", 0);
                Box(slide, "Ползун", new(.669f,.85f,z), new(.08f,.118f,.082f), "Teal", .009f);
            }
            Box(slide, "Траверса", new(.666f,.925f,0), new(.068f,.114f,1.33f), "Orange", .012f);
            Box(slide, "Упор", new(.6275f,.91f,0), new(.009f,.102f,.388f), "Coal", 0);
            for (int i = -2; i <= 2; i++)
                Box(slide, "Метка", new(.666f,.983f,i*.21f), new(.065f,.002f,.071f), "Coal", 0);
            return slide;
        }

        /// <summary>Размещает колесо на борту тележки так, чтобы нижняя точка шины касалась поверхности стыковочной площадки.</summary>
        static void Wheel(Transform flank, float x)
        {
            const float tyreRadius = .137f;
            float axleY = Hall.DockSurface + tyreRadius;

            // Размещает соосную часть колеса на высоте оси.
            void Disc(string name, float z, float diameter, float width, string material)
                => CylinderByDiameter(flank, name, new Vector3(x, axleY, z), diameter, width, material)
                    .localRotation = Quaternion.Euler(90, 0, 0);

            Disc("Tyre", -.49f, 2 * tyreRadius, .152f, "Coal");
            Disc("Rim", -.568f, .174f, .016f, "Steel");
            Disc("Hub", -.58f, .108f, .014f, "Iron");
            Disc("Axle cap", -.59f, .049f, .008f, "Yellow");
        }
    }
}
