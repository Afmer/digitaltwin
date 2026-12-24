using System.Collections.Generic;
using UnityEngine;
using static UnityEngine.Mathf;

namespace Workshop
{
    /// <summary>Собирает подвижные узлы с общей палитрой и отдельной текстурой для каждого лица.</summary>
    internal sealed class CrewMesh
    {
        readonly List<Vector3> vertices = new();
        readonly List<Vector2> uv = new();
        readonly List<int> triangles = new();
        readonly Dictionary<int,Vector2> colors = new();
        readonly List<Mesh> meshes = new();
        readonly List<Material> faces = new();
        readonly Texture2D palette = new(64,1,TextureFormat.RGBA32,false) { filterMode=FilterMode.Point };
        readonly Material material;

        public CrewMesh(Shader shader)
        {
            material = new Material(shader) { name="Форма и экипировка" };
            material.SetTexture("_BaseMap",palette);
            material.SetFloat("_Smoothness",.23f);
            // Лицо должно читаться и в тени козырька.
            material.EnableKeyword("_EMISSION");
            material.SetTexture("_EmissionMap",palette);
            material.SetColor("_EmissionColor",Color.white*.22f);
        }

        public void Finish() => palette.Apply(false,true);

        public void Release()
        {
            foreach(var mesh in meshes) Object.Destroy(mesh);
            foreach(var face in faces)
            {
                Object.Destroy(face.GetTexture("_BaseMap"));
                Object.Destroy(face);
            }
            Object.Destroy(material);
            Object.Destroy(palette);
        }

        public static Transform Joint(Transform parent,string name,Vector3 position)
        {
            var t=new GameObject(name).transform;
            t.SetParent(parent,false);
            t.localPosition=position;
            return t;
        }

        public Transform Part(Transform parent,string name,Vector3 position=default,Material paint=null)
        {
            var t=Joint(parent,name,position);
            var mesh=new Mesh { name=name };
            meshes.Add(mesh);
            mesh.SetVertices(vertices);
            mesh.SetUVs(0,uv);
            mesh.SetTriangles(triangles,0);
            mesh.RecalculateNormals();
            mesh.UploadMeshData(true);
            t.gameObject.AddComponent<MeshFilter>().sharedMesh=mesh;
            t.gameObject.AddComponent<MeshRenderer>().sharedMaterial=paint ?? material;
            vertices.Clear();
            uv.Clear();
            triangles.Clear();
            return t;
        }

        // Проецируем рисунок прямо на переднюю половину головы. Затылок берёт цвет с поля текстуры.
        public Material Face(Transform head,Texture2D texture,int skin,int frames)
        {
            var face=new Material(material) { name="Мимика" };
            faces.Add(face);
            face.SetTexture("_BaseMap",texture);
            face.SetTexture("_EmissionMap",texture);
            face.SetTextureScale("_BaseMap",new(1,1f/frames));
            const float x=.378f,y=.325f;
            Oval(skin,Vector3.zero,x,y,.346f);
            for(int i=0;i<vertices.Count;i++)
            {
                var v=vertices[i];
                uv[i]=new(.5f+v.x/(2*x),v.z>.001f ? .99f : .5f+v.y/(2*y));
            }
            Part(head,"Лицо",paint:face);
            return face;
        }

        // Радиусы эллипсоида. Поворот относительно его центра удобен для прядей и деталей лица.
        public void Oval(int color,Vector3 p,float x,float y,float z,float roll=0,float yaw=0)
        {
            var rotation=Quaternion.Euler(0,yaw,roll);
            const int rings=12;
            for(int i=0;i<=rings;i++)
            {
                float a=PI*(i/(float)rings-.5f);
                Ring(color,p,rotation,new(x*Cos(a),y*Sin(a),z*Cos(a)),20,i>0);
            }
        }

        public void Dome(int color,Vector3 p,float x,float y,float z)
        {
            for(int i=0;i<=10;i++)
            {
                float a=PI*i/20;
                Ring(color,p,Quaternion.identity,new(x*Cos(a),y*Sin(a),z*Cos(a)),32,i>0);
            }
        }

        public void Band(int color,Vector3 p,float x,float h,float z,float taper=1,float roll=0,float pitch=0)
            => Solid(color,p,x,h,z,taper,roll,pitch,24);

        public void Box(int color,Vector3 p,float w,float h,float d,float roll=0,float pitch=0)
            => Solid(color,p,w*.707107f,h,d*.707107f,1,roll,pitch,4);

        void Solid(int color,Vector3 p,float x,float h,float z,float taper,float roll,float pitch,int sides)
        {
            var rotation=Quaternion.Euler(pitch,0,roll);
            // Сдвоенные кольца разделяют нормали торцов и боковины.
            Ring(color,p,rotation,new(0,-h/2,0),sides,false);
            Ring(color,p,rotation,new(x,-h/2,z),sides,true);
            Ring(color,p,rotation,new(x,-h/2,z),sides,false);
            Ring(color,p,rotation,new(x*taper,h/2,z*taper),sides,true);
            Ring(color,p,rotation,new(x*taper,h/2,z*taper),sides,false);
            Ring(color,p,rotation,new(0,h/2,0),sides,true);
        }

        void Ring(int color,Vector3 p,Quaternion rotation,Vector3 r,int sides,bool connect)
        {
            if(!colors.TryGetValue(color,out var sample))
            {
                sample=new((colors.Count+.5f)/palette.width,.5f);
                palette.SetPixel(colors.Count,0,new Color32((byte)(color>>16),(byte)(color>>8),(byte)color,255));
                colors.Add(color,sample);
            }
            int start=vertices.Count;
            for(int i=0;i<sides;i++)
            {
                float a=2*PI*(i+.5f)/sides;
                vertices.Add(p+rotation*new Vector3(r.x*Sin(a),r.y,-r.z*Cos(a)));
                uv.Add(sample);
                if(!connect) continue;
                int j=start+i,k=start+(i+1)%sides;
                triangles.Add(j-sides); triangles.Add(j); triangles.Add(k);
                triangles.Add(j-sides); triangles.Add(k); triangles.Add(k-sides);
            }
        }
    }
}
