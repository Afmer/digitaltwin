using System.Collections.Generic;
using System.Globalization;
using UnityEditor;
using UnityEngine;

namespace Workshop
{
    /// <summary>Предоставляет генераторам сцены общие материалы, сетки и средства построения деталей в редакторе.</summary>
    [Unity.Scripting.LifecycleManagement.NoAutoStaticsCleanup]
    public static class Kit
    {
        const string Art = "Assets/Twin/Art/";
        const string Library = Art + "Panels.asset";
        static readonly Dictionary<string, Material> palette = new();
        static readonly Dictionary<string, Mesh> panels = new();
        static Mesh cylinder, cube;

        /// <summary>Загружает шрифт, общий для надписей на оборудовании и выделенного текста пульта.</summary>
        public static Font Font => AssetDatabase.LoadAssetAtPath<Font>("Assets/Twin/Fonts/Roboto-Medium.ttf");

        /// <summary>Преобразует шестнадцатеричный код без знака решётки в цвет Unity. При ошибке возвращает белый.</summary>
        public static Color Hex(string code) => ColorUtility.TryParseHtmlString("#" + code, out var c) ? c : Color.white;

        /// <summary>Перед сборкой сцены загружает сохранённые сетки панелей, встроенные примитивы и палитру материалов.</summary>
        public static void Prepare()
        {
            palette.Clear();
            panels.Clear();
            if (AssetDatabase.LoadMainAssetAtPath(Library))
                foreach (var item in AssetDatabase.LoadAllAssetsAtPath(Library))
                    if (item is Mesh mesh) panels[mesh.name] = mesh;
            cube = Resources.GetBuiltinResource<Mesh>("Cube.fbx");
            cylinder = Resources.GetBuiltinResource<Mesh>("Cylinder.fbx");
            Paint("Iron", "415265", .35f);
            Paint("Coal", "182637", .28f);
            Paint("Steel", "A6B8C6", .58f, .52f);
            Paint("White", "E5EDF2", .1f);
            Paint("Blue", "254261", .25f);
            Paint("Teal", "008A91", .28f);
            Paint("Orange", "FF7016", .13f);
            Paint("Red", "ED4440", .1f);
            Paint("Yellow", "FFB517", .12f);
            Paint("Floor", "718293", .06f, .31f);
            Paint("Mat", "526779", .08f);
            Paint("Wall", "93A5B5", .12f);
            Paint("Crate", "A17850");
            Paint("Board", "D6AB73");
            Paint("Mint", "28F6CC", 0, .35f, 1.3f);
            Paint("Ice", "B4EBFF", 0, .35f, .85f);
            Paint("Alert", "FF9A1E", 0, .35f, 1.2f);
            Paint("Stop", "FF4236", 0, .35f, 1.2f);
            Paint("Lamp", "ECF9FF", 0, .35f, 2f);
            Paint("Glass", "76A7BE", .32f, .69f, .18f);
        }

        /// <summary>Возвращает общий материал по имени из подготовленной палитры.</summary>
        public static Material Finish(string key) => palette[key];

        /// <summary>Создаёт именованный объект в локальных координатах родителя и возвращает точку привязки дочерних деталей.</summary>
        public static Transform Group(Transform parent, string name, Vector3 localPosition)
        {
            var t = new GameObject(name).transform;
            t.SetParent(parent, false);
            t.localPosition = localPosition;
            return t;
        }

        /// <summary>Создаёт цилиндр вдоль локальной оси Y. Поперечный масштаб применяется к исходной сетке Unity.</summary>
        public static Transform Cyl(Transform parent, string name, Vector3 localPosition, float diameter, float height, string material)
            => Shape(Group(parent, name, localPosition), cylinder, new Vector3(diameter, height / 2, diameter), material);

        /// <summary>Создаёт цилиндр с точным диаметром в метрах для колёс и роликов, касающихся опорной поверхности.</summary>
        public static Transform CylinderByDiameter(Transform parent, string name, Vector3 position, float diameter, float height, string material)
            => Cyl(parent, name, position, diameter / cylinder.bounds.size.x, height, material);

        /// <summary>Строит прямоугольную деталь. Для одинаковых размеров и радиуса скругления повторно использует сетку из библиотеки.</summary>
        public static Transform Box(Transform parent, string name, Vector3 localPosition, Vector3 size, string material, float bevel = .02f)
        {
            float r = Mathf.Min(bevel, Mathf.Min(size.x, Mathf.Min(size.y, size.z)) * .45f);
            Mesh mesh = cube;
            if (r > .002f)
            {
                string key = size.ToString("F4", CultureInfo.InvariantCulture) + " R" + r.ToString("F4", CultureInfo.InvariantCulture);
                if (!panels.TryGetValue(key, out mesh))
                {
                    mesh = Panel(size, r);
                    mesh.name = key;
                    if (panels.Count == 0) AssetDatabase.CreateAsset(mesh, Library);
                    else AssetDatabase.AddObjectToAsset(mesh, Library);
                    panels.Add(key, mesh);
                }
            }
            return Shape(Group(parent, name, localPosition), mesh, size, material);
        }

        /// <summary>Размещает на оборудовании надпись TextMesh заданной высоты и цвета.</summary>
        public static void Label(Transform parent, string text, Vector3 localPosition, float height, string color)
        {
            var t = Group(parent, text, localPosition);
            var letters = t.gameObject.AddComponent<TextMesh>();
            letters.font = Font;
            letters.fontSize = 84;
            letters.anchor = TextAnchor.MiddleCenter;
            letters.alignment = TextAlignment.Center;
            letters.characterSize = height * 10 / 60;
            letters.color = Hex(color);
            letters.text = text;
            var renderer = t.GetComponent<MeshRenderer>();
            // Надписи на оборудовании должны перекрываться объектами перед ними.
            renderer.sharedMaterial = AssetDatabase.LoadAssetAtPath<Material>(Art + "WorldText.mat");
            renderer.shadowCastingMode = UnityEngine.Rendering.ShadowCastingMode.Off;
        }

        /// <summary>Добавляет в палитру существующий материал или создаёт новый с заданными цветом, металличностью, гладкостью и свечением.</summary>
        static void Paint(string name, string color, float metal = 0, float gloss = .36f, float glow = 0)
        {
            var path = Art + name + ".mat";
            var m = AssetDatabase.LoadAssetAtPath<Material>(path);
            if (!m)
            {
                m = new Material(Shader.Find("Universal Render Pipeline/Lit")) { name = name };
                m.SetColor("_BaseColor", Hex(color));
                m.SetFloat("_Metallic", metal);
                m.SetFloat("_Smoothness", gloss);
                m.enableInstancing = true;
                if (glow > 0)
                {
                    m.EnableKeyword("_EMISSION");
                    m.SetColor("_EmissionColor", Hex(color).linear * glow);
                }
                AssetDatabase.CreateAsset(m, path);
            }
            palette[name] = m;
        }

        /// <summary>Задаёт масштаб объекта, подключает сетку к MeshFilter и материал к MeshRenderer.</summary>
        static Transform Shape(Transform t, Mesh mesh, Vector3 size, string material)
        {
            t.localScale = size;
            t.gameObject.AddComponent<MeshFilter>().sharedMesh = mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial = Finish(material);
            return t;
        }

        /// <summary>
        /// Строит сетку 4 × 4 на каждой грани параллелепипеда, скругляет рёбра радиусом r
        /// и вычисляет нормали для плавного освещения переходов между гранями.
        /// </summary>
        static Mesh Panel(Vector3 size, float r)
        {
            var vertices = new List<Vector3>(96);
            var normals = new List<Vector3>(96);
            var indices = new List<int>(324);
            var h = size * .5f;
            var core = h - Vector3.one * r;
            for (int face = 0; face < 6; face++)
            {
                int n = face % 3, a = (n + 1) % 3, b = (n + 2) % 3;
                int sign = face < 3 ? 1 : -1;
                // Две крайние координаты задают габарит детали, две внутренние — начало скругления.
                float Grid(int axis, int k) => k == 0 ? -h[axis] : k == 1 ? -core[axis] : k == 2 ? core[axis] : h[axis];
                for (int j = 0; j < 4; j++)
                for (int i = 0; i < 4; i++)
                {
                    var p = Vector3.zero;
                    p[n] = sign * h[n];
                    p[a] = sign * Grid(a, i);
                    p[b] = Grid(b, j);
                    var q = Vector3.Max(-core, Vector3.Min(core, p));
                    var normal = (p - q).normalized;
                    p = q + normal * r;
                    int k = vertices.Count;
                    vertices.Add(new Vector3(p.x / size.x, p.y / size.y, p.z / size.z));
                    normals.Add(Vector3.Scale(normal, size).normalized);
                    if (i < 3 && j < 3) indices.AddRange(new[] { k, k+1, k+5, k, k+5, k+4 });
                }
            }
            var mesh = new Mesh();
            mesh.SetVertices(vertices);
            mesh.SetNormals(normals);
            mesh.SetTriangles(indices, 0);
            return mesh;
        }
    }
}
